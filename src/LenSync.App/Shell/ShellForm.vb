Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.App.Views
Imports LenSync.Core.Common
Imports LenSync.Core.Models

Namespace Shell

    Public Enum ShellExit
        Quit
        SignedOut
    End Enum

    ''' <summary>
    ''' The single main window (PLAN.md §5): navy sidebar on the left with the module menu (v1.5), view host in the
    ''' middle, an inspector panel on the right and a status bar. Opens maximized. Views swap inside; drawers slide over the host.
    ''' Locks itself after the studio's idle time (PLAN.md §6.1) and reminds the Owner to back up (§6.7).
    ''' v1.6: no Windows frame; the window buttons sit at the far right of the current title band (the module's, or
    ''' the details panel's when it is open) and closing asks before LenSync exits.
    ''' </summary>
    Public NotInheritable Class ShellForm
        Inherits BorderlessWindow
        Implements IMessageFilter

        Private Const WM_KEYDOWN As Integer = &H100, WM_SYSKEYDOWN As Integer = &H104, WM_MOUSEMOVE As Integer = &H200
        Private Const WM_LBUTTONDOWN As Integer = &H201, WM_RBUTTONDOWN As Integer = &H204, WM_MOUSEWHEEL As Integer = &H20A

        Private ReadOnly tmrIdle As New Timer With {.Interval = 10000}
        Private _lastInput As Integer = Environment.TickCount
        Private _lastMouse As Point
        Private _idleMinutes As Integer
        Private _locked As Boolean

        Private ReadOnly _services As AppServices
        Private ReadOnly _user As SessionUser

        Private ReadOnly pnlSide As New Panel()
        Private ReadOnly navMain As New LsSideNav()
        Private _sideChosenByUser As Boolean
        Private ReadOnly chpUser As UserChip
        Private ReadOnly pnlStatus As New Panel()
        Private ReadOnly pnlInspector As New Panel()
        Private ReadOnly pnlHost As New Panel()
        Private ReadOnly drwAccount As New LsDrawer()
        Private ReadOnly cbWindow As LsWindowButtons
        Private ReadOnly tmrClock As New Timer With {.Interval = 15000}
        Private ReadOnly _views As New Dictionary(Of String, Control)
        Private ReadOnly _infos As New List(Of ViewInfo)
        Private _current As Control

        Public Property ExitReason As ShellExit = ShellExit.Quit

        Public Sub New(services As AppServices, user As SessionUser, studioName As String)
            _services = services
            _user = user
            chpUser = New UserChip(user)
            cbWindow = New LsWindowButtons(Me)
            CaptionButtons = cbWindow

            Text = "LenSync — " & studioName
            Icon = Gfx.AppIcon()
            AutoScaleMode = AutoScaleMode.None
            Font = Theme.Body
            BackColor = Theme.Snow
            StartPosition = FormStartPosition.CenterScreen
            MinimumSize = Theme.Dpi(1180, 680)
            Size = Theme.Dpi(1366, 768)
            WindowState = FormWindowState.Maximized
            KeyPreview = True
            DoubleBuffered = True

            BuildInfos()
            BuildSidebar()
            BuildStatusBar()
            BuildInspector()
            BuildAccountDrawer()

            pnlHost.Dock = DockStyle.Fill
            pnlHost.BackColor = Theme.Snow
            Controls.Add(pnlHost)
            Controls.Add(pnlInspector)
            Controls.Add(pnlStatus)
            Controls.Add(pnlSide)   ' added last, so it docks first and runs the full height
            AddHandler Resize, Sub(s, e) AutoCollapseSidebar()

            AddHandler tmrClock.Tick, Sub(s, e) pnlStatus.Invalidate()
            tmrClock.Start()
            AddHandler tmrIdle.Tick, Sub(s, e) CheckIdle()
            AddHandler _services.ScheduleChanged, AddressOf OnScheduleChanged
            LoadIdleMinutes()
            navMain.SelectKey("today")
        End Sub

        ' ---------------------------------------------------------------- idle lock
        ''' <summary>The studio profile's idle-lock minutes (Settings → Studio profile).</summary>
        Private Sub LoadIdleMinutes()
            Try
                Dim p = _services.StudioSettings.GetProfile()
                _idleMinutes = If(p Is Nothing, 15, p.IdleLockMin)
            Catch ex As Exception
                AppLog.Error("Idle-lock minutes couldn't be read.", ex)
                _idleMinutes = 15
            End Try
        End Sub

        Private Sub OnScheduleChanged(source As Object)
            ' A saved studio profile may change the idle-lock minutes.
            If TypeOf source Is StudioProfilePage Then LoadIdleMinutes()
        End Sub

        ''' <summary>Notes keyboard and mouse activity anywhere in LenSync (an idle window locks; a busy one doesn't).</summary>
        Public Function PreFilterMessage(ByRef m As Message) As Boolean Implements IMessageFilter.PreFilterMessage
            Select Case m.Msg
                Case WM_KEYDOWN, WM_SYSKEYDOWN, WM_LBUTTONDOWN, WM_RBUTTONDOWN, WM_MOUSEWHEEL
                    _lastInput = Environment.TickCount
                Case WM_MOUSEMOVE
                    ' Ignore synthetic moves with no real change of position.
                    Dim p = Cursor.Position
                    If p <> _lastMouse Then
                        _lastMouse = p
                        _lastInput = Environment.TickCount
                    End If
            End Select
            Return False
        End Function

        Private Sub CheckIdle()
            If _locked OrElse _idleMinutes <= 0 Then Return
            If CLng(Environment.TickCount - _lastInput) < CLng(_idleMinutes) * 60000L Then Return
            ' Don't pop the lock over another dialog (print, save, a confirmation); it locks once that closes.
            If Application.OpenForms.Cast(Of Form)().Any(Function(f) f IsNot Me AndAlso f.Modal) Then Return
            Lock($"after {_idleMinutes} minutes without activity", _idleMinutes)
        End Sub

        ''' <summary>Locks now (Ctrl+L, My account, the account drawer).</summary>
        Public Sub LockNow()
            If drwAccount.IsOpen Then drwAccount.CloseDrawer()
            Lock("by you at " & Clock.Now.ToString(Theme.TimeFormat, Globalization.CultureInfo.GetCultureInfo("en-US")), 0)
        End Sub

        Private Sub Lock(reason As String, idleMinutes As Integer)
            If _locked OrElse IsDisposed Then Return
            _locked = True
            Try
                _services.Auth.RecordLock(_user, idleMinutes)
                If Not LockScreenForm.Run(Me, _services, _user, reason) Then
                    SignOutQuietly()
                    Return
                End If
            Finally
                _locked = False
                _lastInput = Environment.TickCount
            End Try
            Activate()
        End Sub

        ''' <summary>Ends the session without asking (after a restore, or from the lock screen).</summary>
        Public Sub SignOutQuietly()
            _services.Auth.Logout(_user)
            ExitReason = ShellExit.SignedOut
            Close()
        End Sub

        ' ---------------------------------------------------------------- backup reminder
        Private Sub RemindAboutBackup()
            Dim due As Boolean
            Dim last As DateTime? = Nothing
            Try
                due = _services.Backup.ReminderDue(_user)
                If due Then last = _services.StudioSettings.GetProfile().LastBackupAt
            Catch ex As Exception
                AppLog.Error("The backup reminder couldn't check the last backup.", ex)
                Return
            End Try
            If Not due Then Return
            Dim title = If(last.HasValue, $"It's been {CInt(Math.Floor((Clock.Now - last.Value).TotalDays))} days since the last backup.", "The studio's data hasn't been backed up yet.")
            If LsDialog.Confirm(Me, title, "A backup takes a few seconds and protects every appointment, client and setting. Make one now?", "Open Backup", "Later") Then
                navMain.SelectKey("settings")
                Dim sv = TryCast(_current, SettingsView)
                If sv IsNot Nothing Then sv.ShowSection("backup")
            End If
        End Sub

        ' ---------------------------------------------------------------- views
        Private Sub BuildInfos()
            _infos.Add(New ViewInfo With {.Key = "today", .Title = "Today", .Subtitle = "The day at a glance", .Glyph = Glyphs.CalendarDay, .Sprint = "Sprint 4 · Front desk",
                .Points = {"Today's sessions on one timeline with a line for the current time.", "Sessions waiting for confirmation, with a ready-to-paste message.", "Counts for today, this week and cancellations."}})
            _infos.Add(New ViewInfo With {.Key = "availability", .Title = "Availability", .Subtitle = "Answer ""are you free on…?"" in two clicks", .Glyph = Glyphs.Calendar, .Sprint = "Sprints 3–4 · Scheduling",
                .Points = {"Step 1: pick a day. Each day says how many times are left for the chosen package.", "Step 2: pick a time. Only times that can really be booked are offered.", "Copy free times for Messenger, or jump to the next available day."}})
            _infos.Add(New ViewInfo With {.Key = "calendar", .Title = "Calendar", .Subtitle = "Bookings by month and week", .Glyph = Glyphs.CalendarWeek, .Sprint = "Sprint 4 · Front desk",
                .Points = {"Month view with the number of sessions on each day.", "Week view with every session in its time slot.", "Click an empty time to start a booking there."}})
            _infos.Add(New ViewInfo With {.Key = "appointments", .Title = "Appointments", .Subtitle = "Every booking, searchable", .Glyph = Glyphs.List, .Sprint = "Sprint 3 · Scheduling core",
                .Points = {"Book with the availability calendar; overlapping times are blocked.", "Confirm, check in, complete, cancel with a reason, or reschedule.", "Reference codes like LS-" & Clock.Now.ToString("yyMM") & "-0042 for the printed slip."}})
            _infos.Add(New ViewInfo With {.Key = "clients", .Title = "Clients", .Subtitle = "Who the studio photographs", .Glyph = Glyphs.People, .Sprint = "Sprint 2 · Master data",
                .Points = {"Name, mobile (09XXXXXXXXX), email and Messenger name.", "A warning when a mobile number is already on file.", "History, cancellations and last visit for each client."}})
            _infos.Add(New ViewInfo With {.Key = "services", .Title = "Services", .Subtitle = "Packages and add-ons", .Glyph = Glyphs.Camera, .Sprint = "Sprint 2 · Master data",
                .Points = {"Packages with price, minutes, pax, backdrops and prints.", "Add-ons that can add minutes to a session.", "The starting price list is already in the database."}})
            _infos.Add(New ViewInfo With {.Key = "reports", .Title = "Reports", .Subtitle = "Print or export", .Glyph = Glyphs.Report, .Sprint = "Sprint 5 · Reports & admin",
                .Points = {"Daily schedule sheet, appointment summary and service demand.", "Cancellations with reasons, client directory and history.", "Activity log for the Owner. Export to PDF, Excel or Word."}})
            _infos.Add(New ViewInfo With {.Key = "settings", .Title = "Settings", .Subtitle = "Studio, hours, people and backups", .Glyph = Glyphs.Settings, .Sprint = "Sprints 2 and 5",
                .Points = {"Studio profile, business hours and closed dates.", "Staff accounts (Owner).", "Backup and restore (Owner). Change your password from your name at the foot of the menu."}})
        End Sub

        ''' <summary>Real modules from Sprint 2 on; the rest stay placeholders until their sprint.</summary>
        Private Function CreateView(key As String, info As ViewInfo) As Control
            Select Case key
                Case "today" : Return New TodayView(_services, _user)
                Case "availability" : Return New AvailabilityView(_services, _user)
                Case "calendar" : Return New CalendarView(_services, _user)
                Case "appointments" : Return New AppointmentsView(_services, _user)
                Case "clients" : Return New ClientsView(_services, _user)
                Case "services" : Return New ServicesView(_services, _user)
                Case "settings" : Return New SettingsView(_services, _user)
                Case "reports" : Return New ReportsView(_services, _user)
                Case Else : Return New PlaceholderView(info)
            End Select
        End Function

        Private Sub ShowView(key As String)
            Dim info = _infos.FirstOrDefault(Function(i) i.Key = key)
            If info Is Nothing Then Return
            Dim view As Control = Nothing
            If Not _views.TryGetValue(key, view) Then
                view = CreateView(key, info)
                _views(key) = view
                Dim mv = TryCast(view, ModuleView)
                If mv IsNot Nothing Then AddHandler mv.InspectorChanged, Sub(s, e) If _current Is s Then ShowInspector()
            End If
            If _current Is view Then Return
            pnlHost.SuspendLayout()
            If _current IsNot Nothing Then pnlHost.Controls.Remove(_current)
            pnlHost.Controls.Add(view)
            If drwAccount.IsOpen Then drwAccount.BringToFront()
            pnlHost.ResumeLayout()
            _current = view
            ShowInspector()
        End Sub

        ''' <summary>
        ''' Puts the window buttons at the top-right corner of whatever is there: the details panel when it is open,
        ''' else the current module's title band (which keeps its header actions clear of them).
        ''' </summary>
        Private Sub PlaceCaptionButtons(detailsShown As Boolean)
            ' (Control.Visible reads False while the form itself is still hidden, so the caller says.)
            Dim host As Control = If(detailsShown, pnlInspector, If(_current, CType(pnlHost, Control)))
            For Each v In _views.Values.OfType(Of ModuleView)()
                v.CaptionInset = If(v Is host, cbWindow.Width + Theme.Dpi(12), 0)
            Next
            If cbWindow.Parent IsNot host Then
                cbWindow.Parent?.Controls.Remove(cbWindow)
                host.Controls.Add(cbWindow)
            End If
            cbWindow.Location = New Point(host.ClientSize.Width - cbWindow.Width, 0)
            cbWindow.Anchor = AnchorStyles.Top Or AnchorStyles.Right
            cbWindow.BringToFront()
        End Sub

        ''' <summary>Docks the current module's details into the right panel; with none, the panel is hidden.</summary>
        Private Sub ShowInspector()
            Dim mv = TryCast(_current, ModuleView)
            Dim wanted = If(mv Is Nothing, Nothing, mv.Inspector)
            pnlInspector.SuspendLayout()
            For Each c In pnlInspector.Controls.Cast(Of Control)().ToList()
                If c IsNot wanted Then pnlInspector.Controls.Remove(c)
            Next
            If wanted IsNot Nothing AndAlso wanted.Parent IsNot pnlInspector Then
                wanted.Dock = DockStyle.Fill
                pnlInspector.Controls.Add(wanted)
            End If
            pnlInspector.Visible = wanted IsNot Nothing
            pnlInspector.ResumeLayout()
            pnlInspector.Invalidate()
            PlaceCaptionButtons(wanted IsNot Nothing)
        End Sub

        ' ---------------------------------------------------------------- sidebar
        ''' <summary>
        ''' Left sidebar (v1.5, replaces the top strip): brand at the top, the module menu, the signed-in user at the
        ''' foot. Docked left across the full height; the status bar, view host and inspector share the rest.
        ''' </summary>
        Private Sub BuildSidebar()
            pnlSide.Dock = DockStyle.Left
            pnlSide.BackColor = Theme.InkDeep
            EnableDoubleBuffer(pnlSide)
            AddHandler pnlSide.Paint, AddressOf PaintSide
            navMain.BackColor = Color.Transparent
            For Each info In _infos
                navMain.AddItem(info.Key, info.Title, info.Glyph)
            Next
            ' Every module is open to both roles today (each checks its own permissions in the services); a module
            ' meant for one role only would be hidden here with navMain.SetItemVisible(key, False).
            AddHandler navMain.SelectedChanged, Sub(s, e) ShowView(navMain.SelectedKey)
            AddHandler navMain.CollapseToggled, Sub(s, e)
                                                    _sideChosenByUser = True
                                                    SetSidebarCollapsed(Not navMain.Collapsed)
                                                End Sub
            AddHandler chpUser.Click, Sub(s, e) ToggleAccountDrawer()
            pnlSide.Controls.Add(navMain)
            pnlSide.Controls.Add(chpUser)
            AddHandler pnlSide.Resize, Sub(s, e) LayoutSide()
            ' The logo row moves the window like a title bar (v1.6).
            AddHandler pnlSide.MouseDown, Sub(s, e) If e.Y < Theme.Dpi(BrandHeight96) Then BorderlessWindow.CaptionMouseDown(pnlSide, e)
            SetSidebarCollapsed(False)
        End Sub

        Private Shared Sub EnableDoubleBuffer(c As Control)
            GetType(Control).GetProperty("DoubleBuffered", Reflection.BindingFlags.Instance Or Reflection.BindingFlags.NonPublic).SetValue(c, True, Nothing)
        End Sub

        Private Const LogoSize96 As Integer = 36
        Private Const BrandHeight96 As Integer = 76

        Private Sub SetSidebarCollapsed(collapsed As Boolean)
            navMain.Collapsed = collapsed
            chpUser.Compact = collapsed
            Dim w = Theme.Dpi(If(collapsed, Theme.SideNavCollapsedWidth, Theme.SideNavWidth))
            If pnlSide.Width <> w Then pnlSide.Width = w Else LayoutSide()
        End Sub

        ''' <summary>Narrow windows start with a collapsed sidebar until the user picks a side.</summary>
        Private Sub AutoCollapseSidebar()
            If _sideChosenByUser OrElse WindowState = FormWindowState.Minimized Then Return
            Dim wanted = ClientSize.Width < Theme.Dpi(Theme.SideNavAutoCollapseBelow)
            If wanted <> navMain.Collapsed Then SetSidebarCollapsed(wanted)
        End Sub

        Private Sub LayoutSide()
            Dim w = pnlSide.Width, h = pnlSide.Height
            Dim brandH = Theme.Dpi(BrandHeight96)
            Dim chipH = Theme.Dpi(52)
            Dim inset = Theme.Dpi(12)
            chpUser.Bounds = New Rectangle(inset, h - chipH - Theme.Dpi(14), w - inset * 2, chipH)
            navMain.Bounds = New Rectangle(0, brandH, w, Math.Max(0, chpUser.Top - Theme.Dpi(10) - brandH))
            pnlSide.Invalidate()
        End Sub

        Private Sub PaintSide(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim w = pnlSide.Width, h = pnlSide.Height
            Using b As New Drawing2D.LinearGradientBrush(New Rectangle(0, 0, Math.Max(1, w), Math.Max(1, h)), Theme.InkDeep, Theme.Ink, Drawing2D.LinearGradientMode.Vertical)
                g.FillRectangle(b, 0, 0, w, h)
            End Using
            Dim brandH = Theme.Dpi(BrandHeight96)
            Dim mark = Theme.Dpi(LogoSize96)
            Dim mx = If(navMain.Collapsed, (w - mark) \ 2, Theme.Dpi(24))
            Dim my = (brandH - mark) \ 2
            Gfx.Glow(g, New PointF(mx + mark / 2.0F, my + mark / 2.0F), Theme.DpiF(80), Theme.Gold, 26)
            Gfx.LogoBadge(g, New RectangleF(mx, my, mark, mark))
            If Not navMain.Collapsed Then
                ' The wordmark keeps clear of the sidebar's right edge: tracking tightens to fit the space left.
                Dim tx = mx + mark + Theme.Dpi(12)
                Dim room = w - tx - Theme.Dpi(18)
                Dim th = Gfx.MeasureLine("L", Theme.Wordmark).Height
                Dim word = BrandPanel.FitSpacing("LENSYNC", Theme.Wordmark, Theme.DpiF(3), room)
                Dim wordW = Math.Min(room, BrandPanel.SpacedWidth("LENSYNC", Theme.Wordmark, word))
                ' STUDIO spans the same width as LENSYNC so the two lines read as one block.
                Dim studioGlyphs = BrandPanel.SpacedWidth("STUDIO", Theme.Caption, 0)
                Dim studio = Math.Max(0.0F, Math.Min(Theme.DpiF(6), (wordW - studioGlyphs - Theme.Dpi(1)) / 5.0F))
                Dim state = g.Save()
                g.SetClip(New Rectangle(tx, 0, Math.Max(0, room), brandH))
                BrandPanel.DrawSpaced(g, "LENSYNC", Theme.Wordmark, Color.White, tx, (brandH - th) / 2.0F - Theme.Dpi(6), word)
                BrandPanel.DrawSpaced(g, "STUDIO", Theme.Caption, Theme.Gold, tx + Theme.Dpi(1), (brandH - th) / 2.0F + th - Theme.Dpi(4), studio)
                g.Restore(state)
            End If
            Using p As New Pen(Theme.InkLine, 1)
                g.DrawLine(p, Theme.Dpi(16), brandH - 1, w - Theme.Dpi(16), brandH - 1)
            End Using
            ' Hairline along the right edge so the sidebar separates from the navy title band beside it.
            Using p As New Pen(Color.FromArgb(40, Color.White), 1)
                g.DrawLine(p, w - 1, 0, w - 1, h)
            End Using
        End Sub

        ' ---------------------------------------------------------------- status bar
        Private Sub BuildStatusBar()
            pnlStatus.Dock = DockStyle.Bottom
            pnlStatus.Height = Theme.Dpi(Theme.StatusBarHeight)
            pnlStatus.BackColor = Theme.InkDeep
            EnableDoubleBuffer(pnlStatus)
            AddHandler pnlStatus.Paint, AddressOf PaintStatus
        End Sub

        Private Sub PaintStatus(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim w = pnlStatus.Width, h = pnlStatus.Height
            Using b As New Drawing2D.LinearGradientBrush(New Rectangle(0, 0, Math.Max(1, w), h), Theme.InkDeep, Theme.Ink, Drawing2D.LinearGradientMode.Horizontal)
                g.FillRectangle(b, 0, 0, w, h)
            End Using
            Dim rightText = $"Ctrl+N New appointment · Ctrl+F Search · F5 Refresh · Ctrl+L Lock · Esc Close      {Clock.Now.ToString(Theme.DateFormat)} · {Clock.Now.ToString(Theme.TimeFormat)}"
            Gfx.Text(g, rightText, Theme.Hint, Theme.OnInkMuted, New Rectangle(Theme.Dpi(20), 0, w - Theme.Dpi(40), h), TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)
        End Sub

        ' ---------------------------------------------------------------- inspector
        Private Sub BuildInspector()
            pnlInspector.Dock = DockStyle.Right
            pnlInspector.Width = Theme.Dpi(Theme.InspectorWidth)
            pnlInspector.BackColor = Theme.White
            ' v1.6: the module's title band runs on across the details panel, so the window buttons always sit on navy.
            pnlInspector.Padding = New Padding(0, Theme.Dpi(ModuleView.HeaderHeight96), 0, 0)
            EnableDoubleBuffer(pnlInspector)
            AddHandler pnlInspector.Paint, AddressOf PaintInspectorBand
            AddHandler pnlInspector.MouseDown, Sub(s, e) If e.Y < pnlInspector.Padding.Top Then BorderlessWindow.CaptionMouseDown(pnlInspector, e)
        End Sub

        Private Sub PaintInspectorBand(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim w = pnlInspector.Width, h = pnlInspector.Padding.Top
            Dim rule = Theme.Dpi(Theme.AccentRule)
            Gfx.FillInk(g, New RectangleF(0, 0, w, h - rule))
            Using b As New SolidBrush(Theme.Gold)
                g.FillRectangle(b, 0, h - rule, w, rule)
            End Using
            Using p As New Pen(Theme.GlassLineOnInk, 1)
                g.DrawLine(p, 0, 0, 0, h - rule)
            End Using
        End Sub

        ' ---------------------------------------------------------------- account drawer
        Private Sub BuildAccountDrawer()
            drwAccount.Title = _user.FullName
            drwAccount.Subtitle = $"{_user.RoleName} · signed in as {_user.Username}"
            drwAccount.Width = Theme.Dpi(380)
            Dim body = drwAccount.Body
            Dim y = Theme.Dpi(8)
            Dim w = drwAccount.Width - Theme.Dpi(Theme.Pad * 2) - Theme.Dpi(2)
            Dim lblRole = LsText.Para(If(_user.IsOwner,
                "As the Owner you manage staff accounts, prices, hours and backups.",
                "As Staff you run the front desk: appointments, clients and the daily schedule."))
            lblRole.Width = w
            lblRole.Location = New Point(Theme.Dpi(Theme.Pad), y)
            body.Controls.Add(lblRole)
            y += lblRole.Height + Theme.Dpi(20)
            Dim pill As New LsPill With {.PillStyle = If(_user.IsOwner, LsPillStyle.Filled, LsPillStyle.Outline), .Glyph = If(_user.IsOwner, Glyphs.Key, Glyphs.Contact)}
            pill.Text = _user.RoleName
            pill.Location = New Point(Theme.Dpi(Theme.Pad), y)
            body.Controls.Add(pill)
            y += pill.Height + Theme.Dpi(24)
            Dim btnPassword As New LsButton With {.Text = "Change password", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Key}
            btnPassword.Bounds = New Rectangle(Theme.Dpi(Theme.Pad), y, w, Theme.Dpi(Theme.ButtonHeight))
            AddHandler btnPassword.Click, Sub(s, e)
                                              drwAccount.CloseDrawer()
                                              If ChangePasswordForm.Run(Me, _services, _user, forced:=False) Then
                                                  LsToast.Pop(Me, "Password changed. Use it the next time you sign in.", LsToastKind.Success)
                                              End If
                                          End Sub
            body.Controls.Add(btnPassword)
            Dim btnLock As New LsButton With {.Text = "Lock screen (Ctrl+L)", .Kind = LsButtonKind.Ghost, .Glyph = Glyphs.Lock}
            btnLock.Bounds = New Rectangle(Theme.Dpi(Theme.Pad), btnPassword.Bottom + Theme.Dpi(8), w, Theme.Dpi(Theme.ButtonHeight))
            AddHandler btnLock.Click, Sub(s, e) LockNow()
            body.Controls.Add(btnLock)

            Dim btnSignOut As New LsButton With {.Text = "Sign out", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.SignOut}
            btnSignOut.Dock = DockStyle.Fill
            AddHandler btnSignOut.Click, Sub(s, e) SignOut()
            drwAccount.Footer.Controls.Add(btnSignOut)
        End Sub

        Private Sub ToggleAccountDrawer()
            If drwAccount.IsOpen Then
                drwAccount.CloseDrawer()
            Else
                drwAccount.OpenIn(pnlHost)
            End If
        End Sub

        Private Sub SignOut()
            If Not LsDialog.Confirm(Me, "Sign out of LenSync?", "Anything you've saved stays saved. The next person signs in with their own account.", "Sign out", "Stay signed in") Then Return
            _services.Auth.Logout(_user)
            ExitReason = ShellExit.SignedOut
            Close()
        End Sub

        ' ---------------------------------------------------------------- lifecycle and keys
        Protected Overrides Sub OnShown(e As EventArgs)
            MyBase.OnShown(e)
            AutoCollapseSidebar()
            LayoutSide()
            If _user.MustChangePassword Then
                ' Forced change over the dimmed shell; leaving it signs the user out (PLAN.md §6.1).
                If Not ChangePasswordForm.Run(Me, _services, _user, forced:=True) Then
                    _services.Auth.Logout(_user)
                    ExitReason = ShellExit.SignedOut
                    Close()
                    Return
                End If
                LsToast.Pop(Me, "Password changed. Welcome to LenSync.", LsToastKind.Success)
            Else
                LsToast.Pop(Me, $"Welcome, {_user.FirstName}. Signed in as {_user.RoleName}.", LsToastKind.Info)
            End If
            _lastInput = Environment.TickCount
            Application.AddMessageFilter(Me)
            tmrIdle.Start()
            BeginInvoke(New Action(AddressOf RemindAboutBackup))
        End Sub

        Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
            If (keyData And Keys.Control) = Keys.Control Then
                Dim k = keyData And Keys.KeyCode
                If k >= Keys.D1 AndAlso k <= Keys.D8 Then
                    navMain.SelectVisibleIndex(CInt(k) - CInt(Keys.D1))
                    Return True
                End If
                If k = Keys.N Then
                    ' New appointment: Today, Calendar and Availability book over themselves (Availability with the
                    ' picked time); other modules switch to Appointments first.
                    Dim mv = TryCast(_current, ModuleView)
                    If mv Is Nothing OrElse Not mv.TryNewAppointment() Then
                        navMain.SelectKey("appointments")
                        Dim av = TryCast(_current, ModuleView)
                        If av IsNot Nothing Then av.TryNewAppointment()
                    End If
                    Return True
                End If
                If k = Keys.L Then
                    LockNow()
                    Return True
                End If
                If k = Keys.F Then
                    ' Search where there is a search box; elsewhere, Appointments' search.
                    Dim mv = TryCast(_current, ModuleView)
                    If mv Is Nothing OrElse Not mv.HasSearch Then navMain.SelectKey("appointments")
                    mv = TryCast(_current, ModuleView)
                    If mv IsNot Nothing Then mv.FocusSearch()
                    Return True
                End If
            End If
            If keyData = Keys.F5 Then
                If TypeOf _current Is ModuleView Then DirectCast(_current, ModuleView).RefreshView()
                If TypeOf _current Is PlaceholderView Then DirectCast(_current, PlaceholderView).RefreshView()
                pnlStatus.Invalidate()
                LsToast.Pop(Me, "Refreshed.")
                Return True
            End If
            If keyData = Keys.Escape Then
                ' Esc closes the top drawer wherever the focus is (drawers also close on Esc from inside).
                If drwAccount.IsOpen Then
                    drwAccount.CloseDrawer()
                    Return True
                End If
                Dim open = OpenDrawers(pnlHost).FirstOrDefault()
                If open IsNot Nothing Then
                    open.CloseDrawer()
                    Return True
                End If
                Dim cur = TryCast(_current, ModuleView)
                If cur IsNot Nothing AndAlso cur.TryCloseInspector() Then Return True
            End If
            Return MyBase.ProcessCmdKey(msg, keyData)
        End Function

        ''' <summary>Open drawers under <paramref name="root"/>, topmost first (z-order: index 0 is in front).</summary>
        Private Shared Iterator Function OpenDrawers(root As Control) As IEnumerable(Of LsDrawer)
            For Each c As Control In root.Controls
                Dim d = TryCast(c, LsDrawer)
                If d IsNot Nothing AndAlso d.IsOpen AndAlso d.Visible Then Yield d
            Next
            For Each c As Control In root.Controls
                If TypeOf c Is LsDrawer Then Continue For
                For Each d In OpenDrawers(c)
                    Yield d
                Next
            Next
        End Function

        ' ---------------------------------------------------------------- closing (v1.6)
        ''' <summary>The shell is LenSync's main window: closing it asks first.</summary>
        Protected Overrides ReadOnly Property ConfirmsExit As Boolean
            Get
                Return True
            End Get
        End Property

        ''' <summary>
        ''' Sign out, the lock screen's sign-out and a refused password change set ExitReason before they close, so they
        ''' never ask. A confirmed exit keeps ExitReason = Quit: OnFormClosed records the logout and Program's flow
        ''' returns, which ends the process (no hidden window is left behind).
        ''' </summary>
        Protected Overrides Function IsSigningOut() As Boolean
            Return ExitReason = ShellExit.SignedOut
        End Function

        Protected Overrides Sub OnFormClosed(e As FormClosedEventArgs)
            tmrClock.Stop()
            tmrIdle.Stop()
            Application.RemoveMessageFilter(Me)
            RemoveHandler _services.ScheduleChanged, AddressOf OnScheduleChanged
            If ExitReason = ShellExit.Quit Then _services.Auth.Logout(_user)
            MyBase.OnFormClosed(e)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                tmrClock.Dispose()
                tmrIdle.Dispose()
                For Each v In _views.Values
                    v.Dispose()
                Next
                drwAccount.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
