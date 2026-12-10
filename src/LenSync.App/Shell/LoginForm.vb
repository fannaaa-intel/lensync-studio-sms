Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports System.IO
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
    ''' Sign-in screen (PLAN.md §6.1), full window. It mirrors the sign-in screen of the studio's LenSync
    ''' accounting app (same company, one front door, PLAN.md §14) in this app's navy, white and gold:
    ''' on the left a navy brand panel (gradient with soft glows, lens rings and a dot grid; the logo and date,
    ''' a headline, what LenSync does and the studio's name in a frosted card, all fading in one after another);
    ''' on the right a clean white pane with "Welcome back", soft inputs with a gold focus halo, Remember me,
    ''' Forgot password and a large Log in button. Rebuilt with this app's own kit (no code or assets copied).
    ''' No public sign-up: accounts come from the setup wizard or the Owner. Five wrong passwords lock the
    ''' account for five minutes.
    ''' </summary>
    Public NotInheritable Class LoginForm
        Inherits BorderlessWindow

        Private Const FormWidth96 As Integer = 380
        Private Const Subtitle As String = "Log in to your LenSync account to continue."
        Private Const NoAccount As String = "Need an account? Ask the studio Owner."

        Private ReadOnly _services As AppServices
        Private ReadOnly _brand As LoginBrandPanel
        Private ReadOnly pnlPane As New Panel With {.BackColor = Theme.White}
        Private ReadOnly pnlForm As New Panel With {.BackColor = Theme.White}
        Private ReadOnly lblUser As New LsText With {.Text = "Username", .Font = Theme.Label, .ForeColor = Theme.Ink, .TextAlign = ContentAlignment.BottomLeft}
        Private ReadOnly lblPass As New LsText With {.Text = "Password", .Font = Theme.Label, .ForeColor = Theme.Ink, .TextAlign = ContentAlignment.BottomLeft}
        Private ReadOnly lblCaps As New LsText With {.Text = "Caps Lock is on", .Font = Theme.Label, .ForeColor = Theme.Ink, .TextAlign = ContentAlignment.BottomRight, .Visible = False}
        Private ReadOnly txtUsername As New LsInput With {.Glyph = Glyphs.Contact, .MaxLength = 40, .Placeholder = "Enter your username"}
        Private ReadOnly txtPassword As New LsInput With {.Glyph = Glyphs.Lock, .IsPassword = True, .MaxLength = 72, .Placeholder = "Enter your password"}
        Private ReadOnly chkRemember As New LsCheck With {.Text = "Remember me"}
        Private ReadOnly lnkForgot As New LsLink With {.Text = "Forgot password?"}
        Private ReadOnly ntcMessage As New LsNotice()
        Private ReadOnly btnLogIn As New LsButton With {.Text = "Log in", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Forward, .GlyphAfter = True}
        Private ReadOnly lnkConnection As New LsLink With {.Text = "Connection settings", .Glyph = Glyphs.Settings}
        Private ReadOnly tmrShake As New Timer With {.Interval = Theme.FrameMs}
        Private _shakeStart As DateTime
        Private _subtitleTop As Integer
        Private _dividerTop As Integer
        Private _studioName As String

        Public Property ExitReason As LoginExit = LoginExit.Quit
        Public Property SignedInUser As SessionUser

        Public Sub New(services As AppServices, studioName As String)
            _services = services
            _studioName = studioName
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

            btnLogIn.Height = Theme.Dpi(50)
            chkRemember.Width = Gfx.MeasureLine(chkRemember.Text, chkRemember.Font).Width + Theme.Dpi(34)
            ntcMessage.HideMessage()
            pnlForm.Controls.AddRange(New Control() {lblUser, lblCaps, txtUsername, lblPass, txtPassword, chkRemember, lnkForgot, ntcMessage, btnLogIn})
            pnlPane.Controls.AddRange(New Control() {pnlForm, lnkConnection})
            Controls.Add(pnlPane)
            Controls.Add(_brand)
            SetDoubleBuffered(pnlForm)
            SetDoubleBuffered(pnlPane)
            AddHandler pnlForm.Paint, AddressOf PaintFormHeader
            AddHandler pnlPane.Paint, AddressOf PaintFooter
            AddHandler pnlPane.Resize, Sub(s, e) pnlPane.Invalidate()
            AddHandler ntcMessage.SizeChanged, Sub(s, e) PerformLayout()
            ' v1.6 custom title bar: window buttons at the white pane's top-right; the brand side and the pane's top strip move the window.
            AddCaptionButtons(pnlPane, onDark:=False)
            AddHandler _brand.MouseDown, Sub(s, e) BorderlessWindow.CaptionMouseDown(_brand, e)
            AddHandler pnlPane.MouseDown, Sub(s, e) If e.Y < Theme.Dpi(Theme.CaptionButtonHeight) Then BorderlessWindow.CaptionMouseDown(pnlPane, e)

            AddHandler btnLogIn.Click, AddressOf LogInClicked
            AddHandler lnkForgot.Click, Sub(s, e) ForgotClicked()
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
            chkRemember.TabIndex = 2
            lnkForgot.TabIndex = 3
            btnLogIn.TabIndex = 4

            Dim remembered = RememberedUser.Load()
            If remembered.Length > 0 Then
                txtUsername.Text = remembered
                chkRemember.Checked = True
            End If
            ActiveControl = If(remembered.Length > 0, CType(txtPassword, Control), txtUsername)
        End Sub

        Private Shared Sub SetDoubleBuffered(c As Control)
            GetType(Control).GetProperty("DoubleBuffered", Reflection.BindingFlags.Instance Or Reflection.BindingFlags.NonPublic).SetValue(c, True, Nothing)
        End Sub

        ' ---------------------------------------------------------------- layout
        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            If _brand Is Nothing Then Return
            Dim w = ClientSize.Width, h = ClientSize.Height
            ' Brand panel takes 46 % of the width (at least 340 px); the form gets the rest.
            Dim brandW = Math.Max(Theme.Dpi(340), CInt(w * 0.46))
            _brand.Bounds = New Rectangle(0, 0, brandW, h)
            pnlPane.Bounds = New Rectangle(brandW, 0, Math.Max(0, w - brandW), h)

            Dim fw = Theme.Dpi(FormWidth96)
            _subtitleTop = Theme.Heading.Height + Theme.Dpi(6)
            Dim subH = Gfx.MeasureParagraph(Subtitle, Theme.Body, fw).Height
            Dim y = _subtitleTop + subH + Theme.Dpi(30)
            Dim labelH = Theme.Label.Height + Theme.Dpi(2)
            Dim fieldH = txtUsername.PreferredFieldHeight()
            lblUser.Bounds = New Rectangle(0, y, fw, labelH)
            txtUsername.Bounds = New Rectangle(0, lblUser.Bottom + Theme.Dpi(7), fw, fieldH)
            y = txtUsername.Bottom + Theme.Dpi(2)
            lblPass.Bounds = New Rectangle(0, y, fw \ 2, labelH)
            lblCaps.Bounds = New Rectangle(fw \ 2, y, fw - fw \ 2, labelH)
            txtPassword.Bounds = New Rectangle(0, lblPass.Bottom + Theme.Dpi(7), fw, fieldH)
            y = txtPassword.Bottom + Theme.Dpi(2)

            Dim rowH = Math.Max(chkRemember.Height, lnkForgot.Height)
            chkRemember.Location = New Point(0, y + (rowH - chkRemember.Height) \ 2)
            lnkForgot.Location = New Point(fw - lnkForgot.Width, y + (rowH - lnkForgot.Height) \ 2)
            y += rowH + Theme.Dpi(22)

            If ntcMessage.Visible Then
                ntcMessage.Width = fw
                ntcMessage.Location = New Point(0, y)
                y += ntcMessage.Height + Theme.Dpi(16)
            End If
            btnLogIn.Bounds = New Rectangle(0, y, fw, btnLogIn.Height)
            y = btnLogIn.Bottom + Theme.Dpi(26)
            _dividerTop = y
            y += Theme.Dpi(20) + Theme.Small.Height + Theme.Dpi(4)

            ' Centre on the height without the notice, so the fields don't jump when a message appears.
            Dim resting = y - If(ntcMessage.Visible, ntcMessage.Height + Theme.Dpi(16), 0)
            Dim footerH = Theme.Hint.Height + Theme.Dpi(8)
            Dim usable = pnlPane.Height - footerH - Theme.Dpi(16)
            Dim top = Math.Max(Theme.Dpi(60), (usable - resting) \ 2)
            Dim left = Math.Max(Theme.Dpi(28), (pnlPane.Width - fw) \ 2)
            If Not tmrShake.Enabled Then pnlForm.Bounds = New Rectangle(left, top, fw, y) Else pnlForm.Size = New Size(fw, y)
            ' Under the window buttons (v1.6), not beside them.
            lnkConnection.Location = New Point(pnlPane.Width - lnkConnection.Width - Theme.Dpi(28), Theme.Dpi(Theme.CaptionButtonHeight + 20))
            pnlForm.Invalidate()
        End Sub

        Private Sub PaintFormHeader(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim fw = pnlForm.Width
            Gfx.Text(g, "Welcome back", Theme.Heading, Theme.Ink, New Rectangle(0, 0, fw, Theme.Heading.Height + Theme.Dpi(4)), TextFormatFlags.Left Or TextFormatFlags.Top)
            Dim subH = Gfx.MeasureParagraph(Subtitle, Theme.Body, fw).Height
            Gfx.Paragraph(g, Subtitle, Theme.Body, Theme.Slate, New Rectangle(0, _subtitleTop, fw, subH + Theme.Dpi(4)))
            ' Divider, then the account note centred under it.
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, 0, _dividerTop, fw, _dividerTop)
            End Using
            Gfx.Text(g, NoAccount, Theme.Small, Theme.Slate, New Rectangle(0, _dividerTop + Theme.Dpi(18), fw, Theme.Small.Height + Theme.Dpi(4)),
                     TextFormatFlags.HorizontalCenter Or TextFormatFlags.Top)
        End Sub

        Private Sub PaintFooter(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Dim footerH = Theme.Hint.Height + Theme.Dpi(8)
            Dim r As New Rectangle(Theme.Dpi(16), pnlPane.Height - footerH - Theme.Dpi(14), pnlPane.Width - Theme.Dpi(32), footerH)
            Dim studio = If(String.IsNullOrWhiteSpace(_studioName), "", "  ·  " & _studioName)
            Gfx.Text(g, "LENSYNC  ·  Studio Scheduling and Service Management" & studio & "  ·  " & _services.Settings.Describe(), Theme.Hint, Theme.Silver, r,
                     TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
        End Sub

        ' ---------------------------------------------------------------- start-up
        Protected Overrides Async Sub OnShown(e As EventArgs)
            MyBase.OnShown(e)
            _brand.Animate()
            If txtUsername.Text.Length > 0 Then txtPassword.Focus() Else txtUsername.Focus()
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
                If Not String.IsNullOrWhiteSpace(profile.StudioName) Then _studioName = profile.StudioName
                pnlPane.Invalidate()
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
                    RememberedUser.Save(If(chkRemember.Checked, user.Trim(), String.Empty))
                    SignedInUser = result.User
                    ExitReason = LoginExit.SignedIn
                    Close()
                    Return
                Case LoginOutcome.LockedOut
                    ShowNotice(LsNoticeKind.Error, "Too many failed attempts.", result.Message)
                Case LoginOutcome.Inactive
                    ShowNotice(LsNoticeKind.Warning, "This account is deactivated.", result.Message)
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
            lnkForgot.Enabled = Not busy
            chkRemember.Enabled = Not busy
            txtUsername.Enabled = Not busy
            txtPassword.Enabled = Not busy
            UseWaitCursor = busy
        End Sub

        Private Sub ForgotClicked()
            ' v1.4: an emailed code when this PC has Gmail set up (Settings → Email); otherwise the Owner resets it.
            If Not _services.Email.IsConfigured() Then
                LsDialog.Info(Me, "Ask the Owner to reset it.",
                              "In Settings → Staff, the Owner can give you a temporary password; you choose a new one when you log in. " &
                              "To reset passwords by email instead, the Owner can set up Settings → Email on this PC. " &
                              "If you're only locked out after wrong tries, wait five minutes and try again.")
                txtPassword.Focus()
                Return
            End If
            Dim done = ForgotPasswordForm.Run(Me, _services, txtUsername.Text, _studioName)
            If String.IsNullOrEmpty(done) Then
                txtPassword.Focus()
                Return
            End If
            txtUsername.Text = done
            txtPassword.Text = String.Empty
            If ntcMessage.Visible Then
                ntcMessage.HideMessage()
                PerformLayout()
            End If
            LsToast.Pop(Me, "Password changed. Log in with your new password.", LsToastKind.Success)
            txtPassword.Focus()
        End Sub

        ' ---------------------------------------------------------------- shake
        Private Sub Shake()
            _shakeStart = DateTime.Now
            tmrShake.Start()
        End Sub

        Private Sub ShakeTick(sender As Object, e As EventArgs)
            Dim restX = Math.Max(Theme.Dpi(28), (pnlPane.Width - pnlForm.Width) \ 2)
            Dim t = (DateTime.Now - _shakeStart).TotalMilliseconds / 420.0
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
    ''' "Remember me" on the sign-in screen: only the username (never a password), in the Windows user's own
    ''' %LocalAppData%\LenSync folder, so each person on a shared PC sees their own name.
    ''' </summary>
    Friend NotInheritable Class RememberedUser

        Private Sub New()
        End Sub

        Private Shared ReadOnly Property FilePath As String
            Get
                Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LenSync", "remembered-user.txt")
            End Get
        End Property

        Public Shared Function Load() As String
            Try
                If Not File.Exists(FilePath) Then Return String.Empty
                Dim s = File.ReadAllText(FilePath).Trim()
                Return If(s.Length <= 40, s, String.Empty)
            Catch ex As Exception
                AppLog.Error("The remembered username couldn't be read.", ex)
                Return String.Empty
            End Try
        End Function

        Public Shared Sub Save(username As String)
            Try
                If String.IsNullOrEmpty(username) Then
                    If File.Exists(FilePath) Then File.Delete(FilePath)
                Else
                    Directory.CreateDirectory(Path.GetDirectoryName(FilePath))
                    File.WriteAllText(FilePath, username)
                End If
            Catch ex As Exception
                AppLog.Error("The remembered username couldn't be saved.", ex)
            End Try
        End Sub

    End Class

    ''' <summary>
    ''' Left half of the sign-in screen, matching the accounting app's brand panel in this app's palette:
    ''' the shared navy backdrop (cached), the logo and today's date, a headline, what LenSync does, and the
    ''' studio's name and address in a frosted card. Each piece fades in and rises into place in turn.
    ''' </summary>
    Public NotInheritable Class LoginBrandPanel
        Inherits Control

        Private Const Eyebrow As String = "SCHEDULING FOR PHOTO STUDIOS"
        Private Const HeadlineTop As String = "Every session,"
        Private Const HeadlineBottom As String = "in sharp focus."
        Private Const Tagline As String = "Bookings, availability and the daily schedule for your studio, kept clear and in one place."
        Private Shared ReadOnly Features As String()() = {
            New String() {Glyphs.Calendar, "Availability in two clicks", "Pick a day, then a time. Only free times are offered."},
            New String() {Glyphs.Check, "No double bookings", "Every booking is checked against the studio's hours."},
            New String() {Glyphs.Report, "Schedules and reports", "Daily sheets, summaries and history, ready to print."}
        }

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly _anim As New Timer With {.Interval = Theme.FrameMs}
        Private _start As DateTime
        Private _t As Double = 1
        Private _studio As String
        Private _address As String = String.Empty
        Private _backdrop As Bitmap

        Public Sub New(studioName As String)
            SetStyle(ControlStyles.UserPaint Or ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            SetStyle(ControlStyles.Selectable, False)
            BackColor = Theme.Ink
            _studio = If(String.IsNullOrWhiteSpace(studioName), "LenSync Photo Studio", studioName)
            AddHandler _anim.Tick, Sub(s, e)
                                       _t = Math.Min(1.0, (DateTime.Now - _start).TotalMilliseconds / Theme.IntroMs)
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

        ''' <summary>Eased progress of one piece that starts <paramref name="delay"/> into the intro.</summary>
        Private Function Progress(delay As Double) As Single
            Dim x = Math.Max(0.0, Math.Min(1.0, (_t - delay) / 0.5))
            Return CSng(Theme.EaseOut(x))
        End Function

        ''' <summary>A color faded in from the navy behind it (GDI text has no alpha).</summary>
        Private Shared Function Fade(c As Color, p As Single) As Color
            Return Theme.Blend(Theme.Ink, c, p)
        End Function

        Private Shared Function Rise(p As Single) As Integer
            Return CInt((1 - p) * Theme.Dpi(16))
        End Function

        Protected Overrides Sub OnSizeChanged(e As EventArgs)
            MyBase.OnSizeChanged(e)
            _backdrop?.Dispose()
            _backdrop = Nothing
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Dim w = Width, h = Height
            If w <= 0 OrElse h <= 0 Then Return
            If _backdrop Is Nothing OrElse _backdrop.Width <> w OrElse _backdrop.Height <> h Then
                _backdrop?.Dispose()
                _backdrop = Gfx.Backdrop(w, h)
            End If
            g.DrawImageUnscaled(_backdrop, 0, 0)
            Gfx.HighQuality(g)

            Dim pad = If(w < Theme.Dpi(520), Theme.Dpi(36), Theme.Dpi(64))
            Dim contentW = Math.Max(0, Math.Min(w - pad * 2, Theme.Dpi(470)))
            Const oneLine As TextFormatFlags = TextFormatFlags.NoPrefix Or TextFormatFlags.NoPadding Or TextFormatFlags.SingleLine Or TextFormatFlags.EndEllipsis

            ' 1) Logo lockup top-left, today's date top-right.
            Dim top = Theme.Dpi(48)
            Dim pLogo = Progress(0)
            Dim markS = Theme.Dpi(46)
            Gfx.LogoBadge(g, New RectangleF(pad, top, markS, markS), pLogo)
            Dim wordX = pad + markS + Theme.Dpi(16)
            Dim tracking = Theme.DpiF(2)
            Dim wordTracking = Theme.DpiF(4)
            Dim wordW = BrandPanel.SpacedWidth("LENSYNC", Theme.TitleSmall, wordTracking)
            BrandPanel.DrawSpaced(g, "LENSYNC", Theme.TitleSmall, Fade(Color.White, pLogo), wordX, top + (markS - Theme.TitleSmall.Height) / 2.0F, wordTracking)
            Dim today = Clock.Now.ToString("ddd · dd MMM yyyy", _en).ToUpperInvariant()
            Dim todayW = BrandPanel.SpacedWidth(today, Theme.Caption, tracking)
            If wordX + wordW + Theme.Dpi(24) + todayW <= w - pad Then
                BrandPanel.DrawSpaced(g, today, Theme.Caption, Fade(Theme.Gold, pLogo), w - pad - todayW, top + (markS - Theme.Caption.Height) / 2.0F, tracking)
            End If

            ' 2) Studio card at the bottom.
            Dim cardH = Theme.Dpi(76)
            Dim cardBottom = h - Theme.Dpi(44)
            Dim pCard = Progress(0.5)
            Dim cardRect As New Rectangle(pad, cardBottom - cardH + Rise(pCard), Math.Min(contentW, Theme.Dpi(400)), cardH)
            DrawStudioCard(g, cardRect, pCard)
            Dim areaTop = top + markS + Theme.Dpi(32)
            Dim areaBottom = cardBottom - cardH - Theme.Dpi(32)
            Dim avail = areaBottom - areaTop

            ' 3) Hero block centred in the space between. The headline steps down on a narrow panel; the feature
            '    list, then the tagline, give way on a short one.
            Dim headFont = Theme.Hero
            If Math.Max(Gfx.MeasureLine(HeadlineTop, headFont).Width, Gfx.MeasureLine(HeadlineBottom, headFont).Width) > contentW Then headFont = Theme.TitleLarge
            Dim lineH = headFont.Height
            Dim eyebrowH = Theme.Caption.Height
            Dim bodyH = Gfx.MeasureParagraph(Tagline, Theme.Body, contentW).Height
            Dim rowH = Theme.Dpi(46)
            Dim rowGap = Theme.Dpi(16)
            Dim featuresH = Features.Length * rowH + (Features.Length - 1) * rowGap
            Dim heroH = eyebrowH + Theme.Dpi(16) + lineH * 2
            Dim showBody = heroH + Theme.Dpi(18) + bodyH <= avail
            If showBody Then heroH += Theme.Dpi(18) + bodyH
            Dim showFeatures = heroH + Theme.Dpi(40) + featuresH <= avail
            If showFeatures Then heroH += Theme.Dpi(40) + featuresH
            Dim y = areaTop + Math.Max(0, (avail - heroH) \ 2)

            Dim p = Progress(0.08)
            BrandPanel.DrawSpaced(g, Eyebrow, Theme.Caption, Fade(Theme.Gold, p), pad, y + Rise(p), tracking)
            y += eyebrowH + Theme.Dpi(16)

            p = Progress(0.14)
            TextRenderer.DrawText(g, HeadlineTop, headFont, New Rectangle(pad - Theme.Dpi(2), y + Rise(p), contentW, lineH), Fade(Color.White, p), oneLine)
            TextRenderer.DrawText(g, HeadlineBottom, headFont, New Rectangle(pad - Theme.Dpi(2), y + lineH + Rise(p), contentW, lineH), Fade(Theme.Gold, p), oneLine)
            y += lineH * 2

            If showBody Then
                y += Theme.Dpi(18)
                p = Progress(0.22)
                TextRenderer.DrawText(g, Tagline, Theme.Body, New Rectangle(pad, y + Rise(p), contentW, bodyH), Fade(Theme.OnInkMuted, p), TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix)
                y += bodyH
            End If

            If showFeatures Then
                y += Theme.Dpi(40)
                For i = 0 To Features.Length - 1
                    p = Progress(0.3 + i * 0.08)
                    DrawFeature(g, Features(i), New Rectangle(pad, y + Rise(p), contentW, rowH), p)
                    y += rowH + rowGap
                Next
            End If
        End Sub

        Private Shared Sub DrawFeature(g As Graphics, feature As String(), r As Rectangle, p As Single)
            Dim chip As New Rectangle(r.X, r.Y, r.Height, r.Height)
            Gfx.Glass(g, chip, Theme.DpiF(12), p)
            Gfx.Glyph(g, feature(0), 13.0F, Fade(Theme.Gold, p), chip)
            Dim textX = chip.Right + Theme.Dpi(16)
            Dim textW = Math.Max(0, r.Right - textX)
            Dim titleH = Theme.BodyBold.Height
            Dim descH = Theme.Small.Height
            Dim textTop = r.Y + (r.Height - titleH - descH - Theme.Dpi(2)) \ 2
            Gfx.Text(g, feature(1), Theme.BodyBold, Fade(Color.White, p), New Rectangle(textX, textTop, textW, titleH))
            Gfx.Text(g, feature(2), Theme.Small, Fade(Theme.OnInkMuted, p), New Rectangle(textX, textTop + titleH + Theme.Dpi(2), textW, descH))
        End Sub

        ''' <summary>The studio's logo badge, name and address in a frosted card.</summary>
        Private Sub DrawStudioCard(g As Graphics, r As Rectangle, p As Single)
            Gfx.Glass(g, r, Theme.DpiF(16), p)
            Dim inner = Theme.Dpi(14)
            Dim logoS = r.Height - inner * 2
            Dim logoRect As New RectangleF(r.X + inner, r.Y + inner, logoS, logoS)
            Gfx.LogoBadge(g, logoRect, p)
            Dim textX = CInt(logoRect.Right) + Theme.Dpi(14)
            Dim textW = Math.Max(0, r.Right - inner - textX)
            Dim nameH = Theme.BodyBold.Height
            Dim addrH = If(_address.Length > 0, Theme.Small.Height, 0)
            Dim textTop = r.Y + (r.Height - nameH - addrH - If(addrH > 0, Theme.Dpi(2), 0)) \ 2
            Gfx.Text(g, _studio, Theme.BodyBold, Fade(Color.White, p), New Rectangle(textX, textTop, textW, nameH))
            If addrH > 0 Then Gfx.Text(g, _address, Theme.Small, Fade(Theme.OnInkMuted, p), New Rectangle(textX, textTop + nameH + Theme.Dpi(2), textW, addrH))
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                _anim.Dispose()
                _backdrop?.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
