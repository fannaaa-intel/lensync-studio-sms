Option Strict On
Option Explicit On
Option Infer On

Imports System.Drawing.Drawing2D
Imports System.Globalization
Imports System.Threading.Tasks
Imports LenSync.App.Kit
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Shell

    Public Enum LoginExit
        SignedIn
        OpenConnectionSettings
        Quit
    End Enum

    ''' <summary>
    ''' Sign-in screen (PLAN.md §6.1), full window. It matches the sign-in screen of the studio's LenSync billing app
    ''' (same company, one front door, PLAN.md §14): an ink brand panel with lens rings that settle into focus, a
    ''' viewfinder frame, the LENSYNC mark and wordmark and the studio's name; on the right a centred
    ''' "Welcome back" form. Rebuilt with this app's own kit (no code or assets copied). No public sign-up:
    ''' accounts come from the setup wizard or the Owner. Five wrong passwords lock the account for five minutes.
    ''' </summary>
    Public NotInheritable Class LoginForm
        Inherits Form

        Private Const FormWidth96 As Integer = 360

        Private ReadOnly _services As AppServices
        Private ReadOnly _brand As LoginBrandPanel
        Private ReadOnly pnlPane As New Panel With {.BackColor = Theme.White}
        Private ReadOnly pnlForm As New Panel With {.BackColor = Theme.White}
        Private ReadOnly lblUser As New LsText With {.Text = "Username", .Font = Theme.Label, .ForeColor = Theme.Charcoal, .TextAlign = ContentAlignment.BottomLeft}
        Private ReadOnly lblPass As New LsText With {.Text = "Password", .Font = Theme.Label, .ForeColor = Theme.Charcoal, .TextAlign = ContentAlignment.BottomLeft}
        Private ReadOnly lblCaps As New LsText With {.Text = "Caps Lock is on", .Font = Theme.Label, .ForeColor = Theme.Ink, .TextAlign = ContentAlignment.BottomRight, .Visible = False}
        Private ReadOnly txtUsername As New LsInput With {.Glyph = Glyphs.Contact, .MaxLength = 40, .Placeholder = "Your username"}
        Private ReadOnly txtPassword As New LsInput With {.Glyph = Glyphs.Lock, .IsPassword = True, .MaxLength = 72, .Placeholder = "Your password"}
        Private ReadOnly ntcMessage As New LsNotice()
        Private ReadOnly btnLogIn As New LsButton With {.Text = "Log in", .Kind = LsButtonKind.Primary}
        Private ReadOnly btnForgot As New LsButton With {.Text = "Forgot password?", .Kind = LsButtonKind.Ghost}
        Private ReadOnly lnkConnection As New LsLink With {.Text = "Connection settings", .Glyph = Glyphs.Settings}
        Private ReadOnly tmrShake As New Timer With {.Interval = Theme.FrameMs}
        Private _shakeStart As DateTime
        Private _headingTop As Integer
        Private _subtitleTop As Integer

        Public Property ExitReason As LoginExit = LoginExit.Quit
        Public Property SignedInUser As SessionUser

        Public Sub New(services As AppServices, studioName As String)
            _services = services
            _brand = New LoginBrandPanel(studioName)
            Text = "LenSync · Log in"
            Icon = Gfx.AppIcon()
            AutoScaleMode = AutoScaleMode.None
            Font = Theme.Body
            BackColor = Theme.White
            StartPosition = FormStartPosition.CenterScreen
            MinimumSize = Theme.Dpi(900, 620)
            Size = Theme.Dpi(1100, 700)
            WindowState = FormWindowState.Maximized
            KeyPreview = True
            DoubleBuffered = True

            btnLogIn.Height = Theme.Dpi(44)
            btnForgot.Height = Theme.Dpi(38)
            ntcMessage.HideMessage()
            pnlForm.Controls.AddRange(New Control() {lblUser, lblCaps, txtUsername, lblPass, txtPassword, ntcMessage, btnLogIn, btnForgot})
            pnlPane.Controls.AddRange(New Control() {pnlForm, lnkConnection})
            Controls.Add(pnlPane)
            Controls.Add(_brand)
            AddHandler pnlForm.Paint, AddressOf PaintFormHeader
            AddHandler pnlPane.Paint, AddressOf PaintFooter
            AddHandler pnlPane.Resize, Sub(s, e) pnlPane.Invalidate()
            AddHandler ntcMessage.SizeChanged, Sub(s, e) PerformLayout()

            AddHandler btnLogIn.Click, AddressOf LogInClicked
            AddHandler btnForgot.Click, Sub(s, e) ForgotClicked()
            AddHandler lnkConnection.Click, Sub(s, e)
                                                ExitReason = LoginExit.OpenConnectionSettings
                                                Close()
                                            End Sub
            AddHandler txtUsername.ValueChanged, Sub(s, e) HideStaleError()
            AddHandler txtPassword.ValueChanged, Sub(s, e) HideStaleError()
            AddHandler txtPassword.InnerBox.KeyUp, Sub(s, e) UpdateCaps()
            AddHandler txtPassword.InnerBox.Enter, Sub(s, e) UpdateCaps()
            AddHandler txtPassword.InnerBox.Leave, Sub(s, e) lblCaps.Visible = False
            AddHandler tmrShake.Tick, AddressOf ShakeTick
            AcceptButton = btnLogIn
            txtUsername.TabIndex = 0
            txtPassword.TabIndex = 1
            btnLogIn.TabIndex = 2
            btnForgot.TabIndex = 3
            ActiveControl = txtUsername
        End Sub

        ' ---------------------------------------------------------------- layout
        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            If _brand Is Nothing Then Return
            Dim w = ClientSize.Width, h = ClientSize.Height
            Dim brandW = Math.Max(Theme.Dpi(340), CInt(w * 0.44))
            _brand.Bounds = New Rectangle(0, 0, brandW, h)
            pnlPane.Bounds = New Rectangle(brandW, 0, w - brandW, h)

            Dim fw = Theme.Dpi(FormWidth96)
            _headingTop = Theme.Caption.Height + Theme.Dpi(10)
            _subtitleTop = _headingTop + Theme.TitleLarge.Height + Theme.Dpi(2)
            Dim y = _subtitleTop + Theme.Body.Height * 2 + Theme.Dpi(22)
            Dim labelH = Theme.Label.Height + Theme.Dpi(4)
            Dim fieldH = txtUsername.PreferredFieldHeight()
            lblUser.Bounds = New Rectangle(0, y, fw, labelH)
            txtUsername.Bounds = New Rectangle(0, y + labelH + Theme.Dpi(4), fw, fieldH)
            y = txtUsername.Bottom + Theme.Dpi(6)
            lblPass.Bounds = New Rectangle(0, y, fw \ 2, labelH)
            lblCaps.Bounds = New Rectangle(fw \ 2, y, fw - fw \ 2, labelH)
            txtPassword.Bounds = New Rectangle(0, y + labelH + Theme.Dpi(4), fw, fieldH)
            y = txtPassword.Bottom + Theme.Dpi(6)
            If ntcMessage.Visible Then
                ntcMessage.Width = fw
                ntcMessage.Location = New Point(0, y)
                y += ntcMessage.Height + Theme.Dpi(14)
            End If
            btnLogIn.Bounds = New Rectangle(0, y, fw, btnLogIn.Height)
            y = btnLogIn.Bottom + Theme.Dpi(8)
            btnForgot.Bounds = New Rectangle(0, y, fw, btnForgot.Height)
            y = btnForgot.Bottom

            ' Centre on the height without the notice, so the fields don't jump when a message appears.
            Dim resting = y - If(ntcMessage.Visible, ntcMessage.Height + Theme.Dpi(14), 0)
            Dim footerH = Theme.Hint.Height + Theme.Dpi(8)
            Dim usable = pnlPane.Height - footerH - Theme.Dpi(16)
            Dim top = Math.Max(Theme.Dpi(16), (usable - resting) \ 2)
            If Not tmrShake.Enabled Then pnlForm.Bounds = New Rectangle((pnlPane.Width - fw) \ 2, top, fw, y) Else pnlForm.Size = New Size(fw, y)
            lnkConnection.Location = New Point(pnlPane.Width - lnkConnection.Width - Theme.Dpi(24), Theme.Dpi(20))
        End Sub

        Private Sub PaintFormHeader(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            BrandPanel.DrawSpaced(g, "LOG IN", Theme.Caption, Theme.Slate, 0, 0, Theme.DpiF(2.6F))
            Gfx.Text(g, "Welcome back", Theme.TitleLarge, Theme.Ink, New Rectangle(0, _headingTop, pnlForm.Width, Theme.TitleLarge.Height + Theme.Dpi(4)), TextFormatFlags.Left Or TextFormatFlags.Top)
            Gfx.Paragraph(g, "Log in with your LENSYNC account to continue.", Theme.Body, Theme.Slate,
                          New Rectangle(0, _subtitleTop, pnlForm.Width, Theme.Body.Height * 2 + Theme.Dpi(4)))
        End Sub

        Private Sub PaintFooter(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Dim footerH = Theme.Hint.Height + Theme.Dpi(8)
            Dim r As New Rectangle(Theme.Dpi(16), pnlPane.Height - footerH - Theme.Dpi(14), pnlPane.Width - Theme.Dpi(32), footerH)
            Gfx.Text(g, "LENSYNC  ·  Studio Scheduling and Service Management  ·  " & _services.Settings.Describe(), Theme.Hint, Theme.Silver, r,
                     TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
        End Sub

        ' ---------------------------------------------------------------- start-up
        Protected Overrides Async Sub OnShown(e As EventArgs)
            MyBase.OnShown(e)
            _brand.Animate()
            txtUsername.Focus()
            ' The studio's address for the brand panel, and an early warning if the database is down.
            Dim profile As StudioProfile = Nothing
            Dim failed = False
            Try
                profile = Await Task.Run(Function() _services.Studio.GetProfile())
            Catch ex As Exception
                AppLog.Error("The studio profile couldn't be read at sign-in.", ex)
                failed = True
            End Try
            If IsDisposed Then Return
            If failed Then
                ShowNotice(LsNoticeKind.Error, "LenSync can't reach the database.", "Check that MySQL is running in XAMPP. Use Connection settings if the server moved.")
            ElseIf profile IsNot Nothing Then
                _brand.SetStudio(profile.StudioName, profile.Address)
            End If
        End Sub

        Protected Overrides Function ProcessCmdKey(ByRef msg As Message, keyData As Keys) As Boolean
            ' Enter in the username box moves on to the password instead of signing in without one.
            If keyData = Keys.Enter AndAlso txtUsername.InnerBox.Focused AndAlso txtPassword.Text.Length = 0 AndAlso txtUsername.Text.Trim().Length > 0 Then
                txtPassword.Focus()
                Return True
            End If
            Return MyBase.ProcessCmdKey(msg, keyData)
        End Function

        Protected Overrides Sub OnActivated(e As EventArgs)
            MyBase.OnActivated(e)
            UpdateCaps()
        End Sub

        Private Sub UpdateCaps()
            lblCaps.Visible = txtPassword.InnerBox.Focused AndAlso IsKeyLocked(Keys.CapsLock)
        End Sub

        ' ---------------------------------------------------------------- sign in
        Private Sub ShowNotice(kind As LsNoticeKind, title As String, detail As String)
            ntcMessage.ShowMessage(kind, title, detail)
            PerformLayout()
        End Sub

        Private Sub HideStaleError()
            If ntcMessage.Visible AndAlso ntcMessage.Kind <> LsNoticeKind.Error Then
                ntcMessage.HideMessage()
                PerformLayout()
            End If
        End Sub

        Private Async Sub LogInClicked(sender As Object, e As EventArgs)
            If btnLogIn.IsBusy Then Return
            Dim user = txtUsername.Text
            Dim pass = txtPassword.Text
            If user.Trim().Length = 0 Then
                txtUsername.SetError("Enter your username.")
                txtUsername.Focus()
                Return
            End If
            If pass.Length = 0 Then
                txtPassword.SetError("Enter your password.")
                txtPassword.Focus()
                Return
            End If

            SetBusy(True)
            Dim result As LoginResult = Nothing
            Dim failure As Exception = Nothing
            Try
                result = Await Task.Run(Function() _services.Auth.Login(user, pass))
            Catch ex As Exception
                failure = ex
            End Try
            If IsDisposed Then Return
            SetBusy(False)

            If failure IsNot Nothing Then
                AppLog.Error("Sign-in failed with an error.", failure)
                ShowNotice(LsNoticeKind.Error, "LenSync couldn't reach the database.", "Check that MySQL is running in XAMPP, then try again. Use Connection settings if the server moved.")
                Shake()
                Return
            End If

            Select Case result.Outcome
                Case LoginOutcome.Success
                    SignedInUser = result.User
                    ExitReason = LoginExit.SignedIn
                    Close()
                    Return
                Case LoginOutcome.LockedOut
                    ShowNotice(LsNoticeKind.Error, "Too many failed attempts.", result.Message)
                Case LoginOutcome.Inactive
                    ShowNotice(LsNoticeKind.Warning, "This account is turned off.", result.Message)
                Case Else
                    Dim left = result.AttemptsLeft.GetValueOrDefault(AuthService.MaxFailedAttempts)
                    If left <= 2 Then
                        ShowNotice(LsNoticeKind.Warning, $"{left} {If(left = 1, "try", "tries")} left",
                                   $"After {AuthService.MaxFailedAttempts} wrong passwords the account locks for {AuthService.LockDuration.TotalMinutes:0} minutes.")
                    ElseIf ntcMessage.Visible Then
                        ntcMessage.HideMessage()
                        PerformLayout()
                    End If
                    txtPassword.SetError("That username and password don't match.")
            End Select
            txtPassword.Text = String.Empty
            txtPassword.Focus()
            Shake()
        End Sub

        Private Sub SetBusy(busy As Boolean)
            btnLogIn.SetBusy(busy, "Logging in…")
            btnForgot.Enabled = Not busy
            txtUsername.Enabled = Not busy
            txtPassword.Enabled = Not busy
            UseWaitCursor = busy
        End Sub

        Private Sub ForgotClicked()
            LsDialog.Info(Me, "Ask the Owner to reset it.",
                          "In Settings → Staff, the Owner can give you a temporary password; you choose a new one when you log in. " &
                          "If the Owner account itself is locked, wait five minutes and try again.")
            txtPassword.Focus()
        End Sub

        ' ---------------------------------------------------------------- shake
        Private Sub Shake()
            _shakeStart = DateTime.Now
            tmrShake.Start()
        End Sub

        Private Sub ShakeTick(sender As Object, e As EventArgs)
            Dim restX = (pnlPane.Width - pnlForm.Width) \ 2
            Dim t = (DateTime.Now - _shakeStart).TotalMilliseconds / Theme.ShakeMs
            If t >= 1 Then
                tmrShake.Stop()
                pnlForm.Left = restX
                Return
            End If
            pnlForm.Left = restX + CInt(Math.Sin(t * Math.PI * 6) * Theme.Dpi(8) * (1 - t))
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then tmrShake.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

    ''' <summary>
    ''' The sign-in brand panel shared in look with the studio's billing app: concentric lens rings that settle
    ''' inward as the screen opens (a focus pull), a viewfinder frame whose corners grow in, captions in the top
    ''' corners, the LENSYNC lens mark and wordmark, and the studio's name and address at the bottom.
    ''' </summary>
    Public NotInheritable Class LoginBrandPanel
        Inherits Control

        Private Const Motto As String = "SCHEDULING · APPOINTMENTS · REPORTS"
        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly _anim As New Timer With {.Interval = Theme.FrameMs}
        Private _start As DateTime
        Private _t As Double
        Private _studio As String
        Private _address As String = String.Empty

        Public Sub New(studioName As String)
            SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            SetStyle(ControlStyles.Selectable, False)
            BackColor = Theme.Ink
            _studio = If(String.IsNullOrWhiteSpace(studioName), "LENSYNC Photo Studio", studioName)
            AddHandler _anim.Tick, Sub(s, e)
                                       _t = Math.Min(1.0, (DateTime.Now - _start).TotalMilliseconds / (Theme.OpenMs + 120))
                                       If _t >= 1 Then _anim.Stop()
                                       Invalidate()
                                   End Sub
        End Sub

        Public Sub Animate()
            _start = DateTime.Now
            _t = 0
            _anim.Start()
        End Sub

        Public Sub SetStudio(name As String, address As String)
            If Not String.IsNullOrWhiteSpace(name) Then _studio = name
            _address = If(address, String.Empty)
            Invalidate()
        End Sub

        ''' <summary>The lens mark: a lens (outer and inner ring) inside viewfinder brackets (brackets may take the accent).</summary>
        Public Shared Sub DrawLensMark(g As Graphics, r As RectangleF, color As Color, stroke As Single, Optional bracketColor As Color = Nothing)
            Gfx.Viewfinder(g, r, If(bracketColor.IsEmpty, color, bracketColor), r.Width * 0.28F, stroke)
            Using pen As New Pen(color, stroke)
                Dim cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2
                Dim d1 = r.Width * 0.52F, d2 = r.Width * 0.24F
                g.DrawEllipse(pen, cx - d1 / 2, cy - d1 / 2, d1, d1)
                g.DrawEllipse(pen, cx - d2 / 2, cy - d2 / 2, d2, d2)
            End Using
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            g.Clear(Theme.Ink)
            Gfx.HighQuality(g)
            Dim w = Width, h = Height
            Dim k = Theme.EaseOut(_t)
            Dim c As New PointF(w / 2.0F, h * 0.4F)

            ' Lens rings settle inward as the screen opens.
            Dim baseR = Math.Min(w, h) * 0.36F
            For i = 0 To 4
                Dim r = baseR * (1 - i * 0.16F) + CSng(Theme.DpiF(30) * (1 - k))
                Using p As New Pen(Color.FromArgb(CInt(255 * k), Theme.Charcoal), If(i = 0, Theme.DpiF(1.5F), 1.0F))
                    g.DrawEllipse(p, c.X - r, c.Y - r, r * 2, r * 2)
                End Using
            Next

            ' Viewfinder frame; its corners grow in.
            Dim inset = Theme.DpiF(32)
            Dim arm = CSng(Theme.DpiF(30) * k)
            If arm > 0.5F Then Gfx.Viewfinder(g, New RectangleF(inset, inset, w - inset * 2, h - inset * 2), Theme.Gold, arm, Theme.DpiF(2))

            ' Captions in the top corners; the motto gives way on a narrow panel.
            Dim capTop = CInt(inset + Theme.Dpi(18))
            Dim tracking = Theme.DpiF(2)
            Dim today = LenSync.Core.Common.Clock.Now.ToString("ddd · dd MMM yyyy", _en).ToUpperInvariant()
            Dim todayW = BrandPanel.SpacedWidth(today, Theme.Caption, tracking)
            Dim mottoW = BrandPanel.SpacedWidth(Motto, Theme.Caption, tracking)
            If mottoW + todayW + Theme.Dpi(24) <= w - inset * 2 - Theme.Dpi(36) Then
                BrandPanel.DrawSpaced(g, Motto, Theme.Caption, Theme.Silver, inset + Theme.Dpi(18), capTop, tracking)
            End If
            BrandPanel.DrawSpaced(g, today, Theme.Caption, Theme.Gold, w - inset - Theme.Dpi(18) - todayW, capTop, tracking)

            ' Mark centred on the rings; wordmark and tagline under it.
            Dim markS = Theme.DpiF(58)
            DrawLensMark(g, New RectangleF(c.X - markS / 2, c.Y - markS / 2, markS, markS), Color.White, Theme.DpiF(2), Theme.Gold)
            Dim wordTop = CInt(c.Y + markS / 2 + Theme.Dpi(30))
            Dim wordTracking = Theme.DpiF(9)
            Dim wordW = BrandPanel.SpacedWidth("LENSYNC", Theme.TitleLarge, wordTracking)
            BrandPanel.DrawSpaced(g, "LENSYNC", Theme.TitleLarge, Color.White, c.X - wordW / 2.0F, wordTop, wordTracking)
            Dim tagRect As New Rectangle(CInt(inset * 2), wordTop + Theme.TitleLarge.Height + Theme.Dpi(10), CInt(w - inset * 4), Theme.Body.Height * 2 + 4)
            TextRenderer.DrawText(g, "Studio scheduling and service management for photography studios", Theme.Body, tagRect, Theme.Silver,
                                  TextFormatFlags.HorizontalCenter Or TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix)

            ' Studio details, bottom-left inside the frame.
            Dim left = CInt(inset + Theme.Dpi(18))
            Dim bottom = CInt(h - inset - Theme.Dpi(18))
            Dim addrH = If(_address.Length > 0, Theme.Label.Height, 0)
            Dim nameTop = bottom - addrH - Theme.BodyBold.Height
            Dim textW = CInt(w - inset * 2 - Theme.Dpi(36))
            Gfx.Text(g, _studio, Theme.BodyBold, Color.White, New Rectangle(left, nameTop, textW, Theme.BodyBold.Height))
            If addrH > 0 Then Gfx.Text(g, _address, Theme.Label, Theme.Silver, New Rectangle(left, nameTop + Theme.BodyBold.Height, textW, addrH))
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _anim.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
