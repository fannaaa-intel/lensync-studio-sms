Option Strict On
Option Explicit On
Option Infer On

Imports System.Threading.Tasks
Imports LenSync.App.Kit
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Shell

    ''' <summary>
    ''' "Forgot password?" by email (v1.4). Step 1: the username; LenSync emails a 6-digit code to the account's
    ''' address. Step 2: the code and a new password. A modal card over the sign-in screen, so it is not maximized.
    ''' </summary>
    Public NotInheritable Class ForgotPasswordForm
        Inherits Form

        Private ReadOnly _services As AppServices
        Private ReadOnly _studioName As String
        Private _sent As ResetCodeSent
        Private _center As Point
        Private _nativeRound As Boolean

        Private ReadOnly lblCaption As New LsText With {.Font = Theme.Caption, .ForeColor = Theme.Slate, .Text = "F O R G O T   P A S S W O R D"}
        Private ReadOnly lblTitle As LsText = LsText.Heading(String.Empty, Theme.TitleSmall)
        Private ReadOnly lblIntro As LsText = LsText.Para(String.Empty)
        Private ReadOnly txtUsername As New LsInput With {.LabelText = "Username", .MaxLength = 40, .Glyph = Glyphs.Contact, .Placeholder = "The name you log in with"}
        Private ReadOnly txtCode As New LsInput With {.LabelText = "Code from the email", .MaxLength = 7, .Glyph = Glyphs.Mail, .Placeholder = "6 digits"}
        Private ReadOnly txtNew As New LsInput With {.LabelText = "New password", .IsPassword = True, .MaxLength = 72, .HintText = "At least 8 characters, with a letter and a number"}
        Private ReadOnly txtConfirm As New LsInput With {.LabelText = "Confirm new password", .IsPassword = True, .MaxLength = 72}
        Private ReadOnly lnkResend As New LsLink With {.Text = "Send a new code", .Glyph = Glyphs.Refresh}
        Private ReadOnly btnBack As New LsButton With {.Kind = LsButtonKind.Secondary}
        Private ReadOnly btnNext As New LsButton With {.Kind = LsButtonKind.Primary}

        ''' <summary>The username whose password was changed (to fill the sign-in screen).</summary>
        Public ReadOnly Property ResetUsername As String
            Get
                Return If(_sent Is Nothing, String.Empty, _sent.Username)
            End Get
        End Property

        Private Sub New(services As AppServices, username As String, studioName As String)
            _services = services
            _studioName = studioName
            FormBorderStyle = FormBorderStyle.None
            StartPosition = FormStartPosition.Manual
            ShowInTaskbar = False
            Text = "LenSync · Forgot password"
            Icon = Gfx.AppIcon()
            BackColor = Theme.White
            AutoScaleMode = AutoScaleMode.None
            Font = Theme.Body
            KeyPreview = True
            DoubleBuffered = True
            txtUsername.Text = If(username, String.Empty).Trim()

            AddHandler btnNext.Click, AddressOf NextClicked
            AddHandler btnBack.Click, Sub(s, e)
                                          If _sent IsNot Nothing Then
                                              ShowStep1()
                                          Else
                                              DialogResult = DialogResult.Cancel
                                              Close()
                                          End If
                                      End Sub
            AddHandler lnkResend.Click, Sub(s, e) SendCode(resend:=True)
            AcceptButton = btnNext
            ShowStep1()
        End Sub

        ' ---------------------------------------------------------------- steps
        Private Sub ShowStep1()
            _sent = Nothing
            lblTitle.Text = "Reset your password"
            lblIntro.Text = "Enter your username. LenSync emails a 6-digit code to the address on your account."
            btnBack.Text = "Cancel"
            btnNext.Text = "Email me a code"
            btnNext.Glyph = Glyphs.Mail
            Arrange({lblCaption, lblTitle, lblIntro, txtUsername}, showResend:=False)
            ActiveControl = txtUsername
        End Sub

        Private Sub ShowStep2()
            lblTitle.Text = "Check your email"
            lblIntro.Text = $"We emailed a code to {_sent.MaskedEmail}. It works once, for {CInt(PasswordResetService.CodeLifetime.TotalMinutes)} minutes. Not there? Check Spam."
            btnBack.Text = "Back"
            btnNext.Text = "Set new password"
            btnNext.Glyph = Glyphs.Key
            txtCode.Text = String.Empty
            txtNew.Text = String.Empty
            txtConfirm.Text = String.Empty
            Arrange({lblCaption, lblTitle, lblIntro, txtCode, txtNew, txtConfirm}, showResend:=True)
            ActiveControl = txtCode
        End Sub

        Private Sub Arrange(items As Control(), showResend As Boolean)
            SuspendLayout()
            Controls.Clear()
            Dim w = Theme.Dpi(500)
            Dim pad = Theme.Dpi(40)
            Dim inner = w - pad * 2
            Dim y = pad
            For Each c In items
                c.Location = New Point(pad, y)
                c.Width = inner
                Controls.Add(c)
                Dim gap = If(c Is lblCaption, 8, If(c Is lblTitle, 6, If(c Is lblIntro, 20, 2)))
                y += c.Height + Theme.Dpi(gap)
            Next
            If showResend Then
                lnkResend.Location = New Point(pad, y + Theme.Dpi(2))
                Controls.Add(lnkResend)
                y += lnkResend.Height + Theme.Dpi(10)
            End If
            y += Theme.Dpi(12)
            btnNext.Width = btnNext.PreferredWidth()
            btnNext.Location = New Point(w - pad - btnNext.Width, y)
            btnBack.Width = btnBack.PreferredWidth()
            btnBack.Location = New Point(btnNext.Left - Theme.Dpi(10) - btnBack.Width, y)
            Controls.Add(btnNext)
            Controls.Add(btnBack)
            ClientSize = New Size(w, y + btnNext.Height + pad)
            ResumeLayout()
            If Not _center.IsEmpty Then Location = New Point(_center.X - Width \ 2, _center.Y - Height \ 2)
            If IsHandleCreated AndAlso Not _nativeRound Then _nativeRound = Gfx.RoundWindow(Me, Theme.Dpi(Theme.Radius))
            Invalidate()
        End Sub

        ' ---------------------------------------------------------------- actions
        Private Sub NextClicked(sender As Object, e As EventArgs)
            If _sent Is Nothing Then SendCode(resend:=False) Else SetPassword()
        End Sub

        Private Sub SetBusy(busy As Boolean, Optional text As String = Nothing)
            btnNext.SetBusy(busy, text)
            btnBack.Enabled = Not busy
            lnkResend.Enabled = Not busy
            UseWaitCursor = busy
        End Sub

        Private Async Sub SendCode(resend As Boolean)
            If btnNext.IsBusy Then Return
            Dim username = If(resend AndAlso _sent IsNot Nothing, _sent.Username, txtUsername.Text)
            If username.Trim().Length = 0 Then
                txtUsername.SetError("Enter your username.")
                txtUsername.Focus()
                Return
            End If
            SetBusy(True, "Sending…")
            Dim r As Result(Of ResetCodeSent) = Nothing
            Dim failure As Exception = Nothing
            Try
                r = Await Task.Run(Function() _services.PasswordReset.RequestCode(username, _studioName))
            Catch ex As Exception
                failure = ex
            End Try
            If IsDisposed Then Return
            SetBusy(False)
            If failure IsNot Nothing Then
                AppLog.Error("Requesting a reset code failed.", failure)
                LsDialog.Error(Me, "No code was sent.", "LenSync couldn't reach the database. Check that MySQL is running in XAMPP, then try again.")
                Return
            End If
            If Not r.Ok Then
                If resend OrElse r.Field <> "username" Then
                    LsDialog.Warning(Me, "No code was sent.", r.Message)
                Else
                    txtUsername.SetError(r.Message)
                    txtUsername.Focus()
                End If
                Return
            End If
            _sent = r.Value
            If Not resend Then
                ShowStep2()
            Else
                txtCode.Text = String.Empty
                lblIntro.Text = $"We emailed a new code to {_sent.MaskedEmail}. Only the newest code works, for {CInt(PasswordResetService.CodeLifetime.TotalMinutes)} minutes."
                Arrange({lblCaption, lblTitle, lblIntro, txtCode, txtNew, txtConfirm}, showResend:=True)
                txtCode.Focus()
            End If
        End Sub

        Private Async Sub SetPassword()
            If btnNext.IsBusy OrElse _sent Is Nothing Then Return
            Dim user = _sent.Username, code = txtCode.Text, nw = txtNew.Text, conf = txtConfirm.Text
            SetBusy(True, "Saving…")
            Dim r As Result = Nothing
            Dim failure As Exception = Nothing
            Try
                r = Await Task.Run(Function() _services.PasswordReset.ResetWithCode(user, code, nw, conf))
            Catch ex As Exception
                failure = ex
            End Try
            If IsDisposed Then Return
            SetBusy(False)
            If failure IsNot Nothing Then
                AppLog.Error("Resetting a password with a code failed.", failure)
                LsDialog.Error(Me, "The password wasn't changed.", "LenSync couldn't reach the database. Try again in a moment.")
                Return
            End If
            If Not r.Ok Then
                Dim target = If(r.Field = "new", txtNew, If(r.Field = "confirm", txtConfirm, txtCode))
                target.SetError(r.Message)
                target.Focus()
                Return
            End If
            DialogResult = DialogResult.OK
            Close()
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Escape AndAlso Not btnNext.IsBusy Then
                DialogResult = DialogResult.Cancel
                Close()
            End If
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                ' Each step shows only some fields; dispose the ones not on the form right now too.
                For Each c As Control In New Control() {lblCaption, lblTitle, lblIntro, txtUsername, txtCode, txtNew, txtConfirm, lnkResend, btnBack, btnNext}
                    If c.Parent Is Nothing Then c.Dispose()
                Next
            End If
            MyBase.Dispose(disposing)
        End Sub

        ' ---------------------------------------------------------------- frame
        Protected Overrides Sub OnHandleCreated(e As EventArgs)
            MyBase.OnHandleCreated(e)
            _nativeRound = Gfx.RoundWindow(Me, Theme.Dpi(Theme.Radius))
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            Gfx.HighQuality(e.Graphics)
            Gfx.PopupFrame(e.Graphics, ClientSize, _nativeRound)
        End Sub

        ''' <summary>
        ''' Shows the card centered over <paramref name="owner"/> with the window dimmed. Returns the username whose
        ''' password was reset, or Nothing if the person cancelled.
        ''' </summary>
        Public Shared Function Run(owner As Form, services As AppServices, username As String, studioName As String) As String
            Using f As New ForgotPasswordForm(services, username, studioName)
                Dim area = If(owner IsNot Nothing AndAlso owner.Visible, owner.Bounds, Screen.PrimaryScreen.WorkingArea)
                f._center = New Point(area.Left + area.Width \ 2, area.Top + area.Height \ 2)
                f.Location = New Point(f._center.X - f.Width \ 2, f._center.Y - f.Height \ 2)
                Dim overlay As DimOverlay = Nothing
                If owner IsNot Nothing AndAlso owner.Visible Then
                    overlay = New DimOverlay(owner)
                    overlay.Show(owner)
                End If
                Try
                    If f.ShowDialog(If(overlay IsNot Nothing, CType(overlay, IWin32Window), owner)) = DialogResult.OK Then Return f.ResetUsername
                    Return Nothing
                Finally
                    If overlay IsNot Nothing Then
                        overlay.Close()
                        overlay.Dispose()
                    End If
                End Try
            End Using
        End Function

    End Class

End Namespace
