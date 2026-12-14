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
    ''' Asks the signed-in Owner for their password before a sensitive change (v1.9: deactivating a package or add-on).
    ''' The check is <see cref="AuthService.ConfirmOwner"/>; after five wrong tries the prompt closes and nothing changes.
    ''' </summary>
    Public NotInheritable Class PasswordPrompt
        Inherits Form

        Private ReadOnly _services As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _title As String
        Private ReadOnly _message As String
        Private ReadOnly txtPassword As New LsInput With {.LabelText = "Owner password", .IsPassword = True, .Glyph = Glyphs.Lock, .MaxLength = 72, .Placeholder = "Enter your password"}
        Private ReadOnly btnOk As New LsButton With {.Kind = LsButtonKind.Primary}
        Private ReadOnly btnNo As New LsButton With {.Text = "Cancel", .Kind = LsButtonKind.Secondary}
        Private _tries As Integer
        Private _nativeRound As Boolean
        Private ReadOnly _titleH As Integer
        Private ReadOnly _messageH As Integer

        Private Sub New(services As AppServices, user As SessionUser, title As String, message As String, okText As String)
            _services = services
            _user = user
            _title = title
            _message = message
            FormBorderStyle = FormBorderStyle.None
            StartPosition = FormStartPosition.Manual
            ShowInTaskbar = False
            KeyPreview = True
            BackColor = Theme.White
            Font = Theme.Body
            AutoScaleMode = AutoScaleMode.None
            DoubleBuffered = True
            Me.Text = title

            Dim pad = Theme.Dpi(32)
            Dim w = Theme.Dpi(440)
            Dim inner = w - pad * 2
            _titleH = Gfx.MeasureParagraph(title, Theme.TitleSmall, inner).Height
            _messageH = Gfx.MeasureParagraph(message, Theme.Body, inner).Height
            Dim y = pad + _titleH + Theme.Dpi(8) + _messageH + Theme.Dpi(18)
            txtPassword.Bounds = New Rectangle(pad, y, inner, txtPassword.PreferredFieldHeight())
            y = txtPassword.Bottom + Theme.Dpi(10)
            btnOk.Text = okText
            btnOk.Width = btnOk.PreferredWidth()
            btnOk.Location = New Point(w - pad - btnOk.Width, y)
            btnNo.Width = btnNo.PreferredWidth()
            btnNo.Location = New Point(btnOk.Left - Theme.Dpi(10) - btnNo.Width, y)
            ClientSize = New Size(w, btnOk.Bottom + Theme.Dpi(28))
            Controls.AddRange(New Control() {txtPassword, btnNo, btnOk})
            AcceptButton = btnOk
            AddHandler btnOk.Click, AddressOf OkClicked
            AddHandler btnNo.Click, Sub(s, e) Finish(DialogResult.Cancel)
        End Sub

        ''' <summary>True once the Owner's password was entered correctly; False when cancelled or refused.</summary>
        Public Shared Function Ask(owner As Form, services As AppServices, user As SessionUser, title As String, message As String, okText As String) As Boolean
            Using f As New PasswordPrompt(services, user, title, message, okText), overlay As New DimOverlay(owner)
                f.Location = New Point(owner.Left + (owner.Width - f.Width) \ 2, owner.Top + (owner.Height - f.Height) \ 2)
                overlay.Show(owner)
                Try
                    Return f.ShowDialog(overlay) = DialogResult.OK
                Finally
                    overlay.Close()
                    If Not owner.IsDisposed Then owner.Activate()
                End Try
            End Using
        End Function

        Private Async Sub OkClicked(sender As Object, e As EventArgs)
            If btnOk.IsBusy Then Return
            Dim pw = txtPassword.Text
            If pw.Length = 0 Then
                txtPassword.SetError("Enter your password.")
                txtPassword.Focus()
                Return
            End If
            btnOk.SetBusy(True, "Checking…")
            Dim r As Result
            Dim reached = True
            Try
                r = Await Task.Run(Function() _services.Auth.ConfirmOwner(_user, pw))
            Catch ex As Exception
                AppLog.Error("Password check failed.", ex)
                reached = False
                r = Result.Fail("LenSync couldn't reach the database. Try again in a moment.")
            End Try
            If IsDisposed OrElse Not Visible Then Return
            btnOk.SetBusy(False)
            If r.Ok Then
                Finish(DialogResult.OK)
                Return
            End If
            If reached Then _tries += 1
            txtPassword.Text = String.Empty
            If _tries >= AuthService.MaxFailedAttempts Then
                LsDialog.Warning(Me, "Nothing was changed.", $"{_tries} wrong passwords in a row.")
                Finish(DialogResult.Cancel)
                Return
            End If
            txtPassword.SetError(r.Message)
            txtPassword.Focus()
        End Sub

        Private Sub Finish(outcome As DialogResult)
            DialogResult = outcome
            Close()
        End Sub

        Protected Overrides Sub OnHandleCreated(e As EventArgs)
            MyBase.OnHandleCreated(e)
            _nativeRound = Gfx.RoundWindow(Me, Theme.Dpi(Theme.Radius))
        End Sub

        Protected Overrides Sub OnShown(e As EventArgs)
            MyBase.OnShown(e)
            txtPassword.Focus()
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode <> Keys.Escape Then Return
            e.Handled = True
            Finish(DialogResult.Cancel)
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Gfx.PopupFrame(g, ClientSize, _nativeRound, False)
            Dim pad = Theme.Dpi(32)
            Dim inner = ClientSize.Width - pad * 2
            Gfx.Paragraph(g, _title, Theme.TitleSmall, Theme.Ink, New Rectangle(pad, pad, inner, _titleH))
            Gfx.Paragraph(g, _message, Theme.Body, Theme.Charcoal, New Rectangle(pad, pad + _titleH + Theme.Dpi(8), inner, _messageH))
        End Sub

    End Class

End Namespace
