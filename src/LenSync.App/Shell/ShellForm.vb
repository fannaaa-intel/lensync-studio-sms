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
    ''' The single main window (PLAN.md §5): dark top strip with text tabs, view host in the middle, an inspector
    ''' panel on the right and a status bar. Opens maximized. Views swap inside; drawers slide over the host.
    ''' Locks itself after the studio's idle time (PLAN.md §6.1) and reminds the Owner to back up (§6.7).
    ''' </summary>
    Public NotInheritable Class ShellForm
        Inherits Form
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

        Private ReadOnly pnlTop As New Panel()
        Private ReadOnly navMain As New LsNavStrip()
        Private ReadOnly chpUser As UserChip
        Private ReadOnly pnlStatus As New Panel()
        Private ReadOnly pnlInspector As New Panel()
        Private ReadOnly pnlHost As New Panel()
        Private ReadOnly drwAccount As New LsDrawer()
        Private ReadOnly tmrClock As New Timer With {.Interval = 15000}
        Private ReadOnly _views As New Dictionary(Of String, Control)
        Private ReadOnly _infos As New List(Of ViewInfo)
        Private _current As Control

        Public Property ExitReason As ShellExit = ShellExit.Quit

        Public Sub New(services As AppServices, user As SessionUser, studioName As String)
            _services = services
            _user = user
            chpUser = New UserChip(user)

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
            BuildTopStrip()
            BuildStatusBar()
            BuildInspector()
            BuildAccountDrawer()

            pnlHost.Dock = DockStyle.Fill
            pnlHost.BackColor = Theme.Snow
            Controls.Add(pnlHost)
            Controls.Add(pnlInspector)
            Controls.Add(pnlStatus)
            Controls.Add(pnlTop)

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
                .Points = {"Studio profile, business hours and closed dates.", "Photographers and staff accounts (Owner).", "Backup and restore (Owner). Change your password from your name at the top right."}})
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

        ''' <summary>Docks the current module's inspector into the right panel, or shows the default hint.</summary>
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
            pnlInspector.ResumeLayout()
            pnlInspector.Invalidate()
        End Sub

        ' ---------------------------------------------------------------- top strip
        Private Sub BuildTopStrip()
            pnlTop.Dock = DockStyle.Top
            pnlTop.Height = Theme.Dpi(Theme.TopStripHeight)
            pnlTop.BackColor = Theme.InkDeep   ' deepest navy, so the page's navy title band reads as its own layer
            EnableDoubleBuffer(pnlTop)
            AddHandler pnlTop.Paint, AddressOf PaintTop
            navMain.Height = pnlTop.Height
            navMain.BackColor = Color.Transparent
            For Each info In _infos
                navMain.AddItem(info.Key, info.Title, info.Glyph)
            Next
            AddHandler navMain.SelectedChanged, Sub(s, e) ShowView(navMain.SelectedKey)
            AddHandler chpUser.Click, Sub(s, e) ToggleAccountDrawer()
            pnlTop.Controls.Add(navMain)
            pnlTop.Controls.Add(chpUser)
            AddHandler pnlTop.Resize, Sub(s, e) LayoutTop()
        End Sub

        Private Shared Sub EnableDoubleBuffer(c As Control)
            GetType(Control).GetProperty("DoubleBuffered", Reflection.BindingFlags.Instance Or Reflection.BindingFlags.NonPublic).SetValue(c, True, Nothing)
        End Sub

        Private Const LogoSize96 As Integer = 36

        Private ReadOnly Property BrandWidth As Integer
            Get
                Return Theme.Dpi(20 + LogoSize96 + 12) + BrandPanel.SpacedWidth("LENSYNC", Theme.Wordmark, Theme.DpiF(3)) + Theme.Dpi(28)
            End Get
        End Property

        Private Sub LayoutTop()
            Dim h = pnlTop.Height
            chpUser.Location = New Point(pnlTop.Width - chpUser.Width - Theme.Dpi(20), (h - chpUser.Height) \ 2)
            Dim navX = BrandWidth + Theme.Dpi(8)
            Dim room = chpUser.Left - navX - Theme.Dpi(16)
            ' Glyphs beside the tab names only when they all fit (1280 px windows drop them).
            navMain.ShowGlyphs = navMain.PreferredStripWidth(True) <= room
            navMain.Bounds = New Rectangle(navX, 0, Math.Max(0, Math.Min(navMain.PreferredStripWidth(), room)), h)
            pnlTop.Invalidate()
        End Sub

        Private Sub PaintTop(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim w = pnlTop.Width, h = pnlTop.Height
            Using b As New Drawing2D.LinearGradientBrush(New Rectangle(0, 0, Math.Max(1, w), h), Theme.InkDeep, Theme.Ink, Drawing2D.LinearGradientMode.Horizontal)
                g.FillRectangle(b, 0, 0, w, h)
            End Using
            Gfx.Glow(g, New PointF(Theme.Dpi(20 + LogoSize96 \ 2), h / 2.0F), Theme.DpiF(90), Theme.Gold, 26)
            Dim mark = Theme.Dpi(LogoSize96)
            Gfx.LogoBadge(g, New RectangleF(Theme.Dpi(20), (h - mark) / 2.0F, mark, mark))
            Dim tx = Theme.Dpi(20) + mark + Theme.Dpi(12)
            Dim th = Gfx.MeasureLine("L", Theme.Wordmark).Height
            BrandPanel.DrawSpaced(g, "LENSYNC", Theme.Wordmark, Color.White, tx, (h - th) / 2.0F - Theme.Dpi(6), Theme.DpiF(3))
            BrandPanel.DrawSpaced(g, "STUDIO", Theme.Caption, Theme.Gold, tx + Theme.Dpi(1), (h - th) / 2.0F + th - Theme.Dpi(4), Theme.DpiF(2.4F))
            Using p As New Pen(Theme.InkLine, 1)
                Dim sx = BrandWidth - Theme.Dpi(8)
                g.DrawLine(p, sx, Theme.Dpi(18), sx, h - Theme.Dpi(18))
            End Using
            ' Hairline along the bottom so the strip separates from the navy title band below it.
            Using p As New Pen(Color.FromArgb(40, Color.White), 1)
                g.DrawLine(p, 0, h - 1, w, h - 1)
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
            AddHandler pnlInspector.Paint, AddressOf PaintInspector
        End Sub

        Private Sub PaintInspector(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, 0, 0, 0, pnlInspector.Height)
            End Using
            Dim x = Theme.Dpi(24), w = pnlInspector.Width - Theme.Dpi(48)
            Dim y = Theme.Dpi(28)
            Gfx.Text(g, "Details", Theme.TitleSmall, Theme.Ink, New Rectangle(x, y, w, Theme.Dpi(26)))
            y += Theme.Dpi(36)
            Dim hint = "Select an appointment, client or service to see its details here."
            Dim hh = Gfx.MeasureParagraph(hint, Theme.Small, w).Height
            Gfx.Paragraph(g, hint, Theme.Small, Theme.Slate, New Rectangle(x, y, w, hh))
            y += hh + Theme.Dpi(28)
            Dim box As New RectangleF(x, y, w, Theme.Dpi(170))
            Gfx.FillRounded(g, Theme.Snow, box, Theme.DpiF(Theme.Radius))
            Gfx.Viewfinder(g, New RectangleF(box.X + Theme.DpiF(10), box.Y + Theme.DpiF(10), box.Width - Theme.DpiF(20), box.Height - Theme.DpiF(20)), Theme.Silver, Theme.DpiF(14), Theme.DpiF(1.5F))
            Dim ls = Theme.DpiF(52)
            Dim lr As New RectangleF(box.X + (box.Width - ls) / 2, box.Y + Theme.DpiF(36), ls, ls)
            Using b As New SolidBrush(Color.White)
                g.FillEllipse(b, lr.X - Theme.DpiF(8), lr.Y - Theme.DpiF(8), ls + Theme.DpiF(16), ls + Theme.DpiF(16))
            End Using
            Gfx.LogoPlain(g, lr)
            Gfx.Text(g, "Nothing selected yet", Theme.Label, Theme.Slate, New Rectangle(CInt(box.X), CInt(lr.Bottom + Theme.DpiF(18)), CInt(box.Width), Theme.Dpi(20)), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            y += Theme.Dpi(170) + Theme.Dpi(32)
            Gfx.Text(g, "SIGNED IN", Theme.Caption, Theme.Slate, New Rectangle(x, y, w, Theme.Dpi(18)))
            y += Theme.Dpi(22)
            Gfx.Text(g, $"{_user.FullName} · {_user.RoleName}", Theme.Body, Theme.Ink, New Rectangle(x, y, w, Theme.Dpi(22)))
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
            LayoutTop()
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
                    navMain.SelectIndex(CInt(k) - CInt(Keys.D1))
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
