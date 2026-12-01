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
    ''' Sprint 1: every module is a <see cref="PlaceholderView"/>.
    ''' </summary>
    Public NotInheritable Class ShellForm
        Inherits Form

        Private ReadOnly _services As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _studioName As String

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
            _studioName = studioName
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
            navMain.SelectKey("today")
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
                Case "clients" : Return New ClientsView(_services, _user)
                Case "services" : Return New ServicesView(_services, _user)
                Case "settings" : Return New SettingsView(_services, _user)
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
            pnlTop.BackColor = Theme.Ink
            AddHandler pnlTop.Paint, AddressOf PaintTop
            navMain.Height = pnlTop.Height
            For Each info In _infos
                navMain.AddItem(info.Key, info.Title)
            Next
            AddHandler navMain.SelectedChanged, Sub(s, e) ShowView(navMain.SelectedKey)
            AddHandler chpUser.Click, Sub(s, e) ToggleAccountDrawer()
            pnlTop.Controls.Add(navMain)
            pnlTop.Controls.Add(chpUser)
            AddHandler pnlTop.Resize, Sub(s, e) LayoutTop()
        End Sub

        Private ReadOnly Property BrandWidth As Integer
            Get
                Return Theme.Dpi(24 + 28 + 12) + BrandPanel.SpacedWidth("LENSYNC", Theme.Wordmark, Theme.DpiF(3)) + Theme.Dpi(28)
            End Get
        End Property

        Private Sub LayoutTop()
            Dim h = pnlTop.Height
            chpUser.Location = New Point(pnlTop.Width - chpUser.Width - Theme.Dpi(20), (h - chpUser.Height) \ 2)
            Dim navX = BrandWidth + Theme.Dpi(8)
            navMain.Bounds = New Rectangle(navX, 0, Math.Max(0, Math.Min(navMain.PreferredStripWidth(), chpUser.Left - navX - Theme.Dpi(16))), h)
        End Sub

        Private Sub PaintTop(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim h = pnlTop.Height
            Dim mark = Theme.Dpi(28)
            Gfx.ApertureMark(g, New RectangleF(Theme.Dpi(24), (h - mark) / 2.0F, mark, mark), Color.White, Theme.DpiF(1.75F))
            Dim tx = Theme.Dpi(24) + mark + Theme.Dpi(12)
            Dim th = Gfx.MeasureLine("L", Theme.Wordmark).Height
            BrandPanel.DrawSpaced(g, "LENSYNC", Theme.Wordmark, Color.White, tx, (h - th) / 2.0F, Theme.DpiF(3))
            Using p As New Pen(Theme.InkLine, 1)
                Dim sx = BrandWidth - Theme.Dpi(8)
                g.DrawLine(p, sx, Theme.Dpi(16), sx, h - Theme.Dpi(16))
            End Using
        End Sub

        ' ---------------------------------------------------------------- status bar
        Private Sub BuildStatusBar()
            pnlStatus.Dock = DockStyle.Bottom
            pnlStatus.Height = Theme.Dpi(Theme.StatusBarHeight)
            pnlStatus.BackColor = Theme.White
            AddHandler pnlStatus.Paint, AddressOf PaintStatus
        End Sub

        Private Sub PaintStatus(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim w = pnlStatus.Width, h = pnlStatus.Height
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, 0, 0, w, 0)
            End Using
            Dim x = Theme.Dpi(20)
            Dim d = Theme.Dpi(8)
            Using b As New SolidBrush(Theme.Ink)
                g.FillEllipse(b, x, (h - d) \ 2, d, d)
            End Using
            Dim leftText = $"Connected · {_services.Settings.Describe()}      {_studioName}"
            Gfx.Text(g, leftText, Theme.Hint, Theme.Charcoal, New Rectangle(x + d + Theme.Dpi(8), 0, w \ 2, h))
            Dim rightText = $"F5 Refresh · Ctrl+1–8 Switch tab · Esc Close      {Clock.Now.ToString(Theme.DateFormat)} · {Clock.Now.ToString(Theme.TimeFormat)}"
            Gfx.Text(g, rightText, Theme.Hint, Theme.Slate, New Rectangle(w \ 2, 0, w \ 2 - Theme.Dpi(20), h), TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)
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
            Dim box As New RectangleF(x, y, w, Theme.Dpi(150))
            Gfx.Viewfinder(g, box, Theme.Mist, Theme.DpiF(16), Theme.DpiF(1.5F))
            Gfx.Text(g, "Nothing selected", Theme.Small, Theme.Silver, Rectangle.Round(box), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            y += Theme.Dpi(150) + Theme.Dpi(32)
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
        End Sub

        Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
            If (keyData And Keys.Control) = Keys.Control Then
                Dim k = keyData And Keys.KeyCode
                If k >= Keys.D1 AndAlso k <= Keys.D8 Then
                    navMain.SelectIndex(CInt(k) - CInt(Keys.D1))
                    Return True
                End If
                If k = Keys.N Then
                    LsToast.Pop(Me, "New appointments arrive in Sprint 3.")
                    Return True
                End If
                If k = Keys.F Then
                    If TypeOf _current Is ModuleView Then
                        DirectCast(_current, ModuleView).FocusSearch()
                    Else
                        LsToast.Pop(Me, "Search works in Clients now, and in Appointments from Sprint 3.")
                    End If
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
            If keyData = Keys.Escape AndAlso drwAccount.IsOpen Then
                drwAccount.CloseDrawer()
                Return True
            End If
            Return MyBase.ProcessCmdKey(msg, keyData)
        End Function

        Protected Overrides Sub OnFormClosed(e As FormClosedEventArgs)
            tmrClock.Stop()
            If ExitReason = ShellExit.Quit Then _services.Auth.Logout(_user)
            MyBase.OnFormClosed(e)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                tmrClock.Dispose()
                For Each v In _views.Values
                    v.Dispose()
                Next
                drwAccount.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
