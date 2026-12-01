Option Strict On
Option Explicit On
Option Infer On

Imports System.Threading.Tasks
Imports LenSync.App.Kit
Imports LenSync.Core.Common
Imports LenSync.Core.Models

Namespace Shell

    ''' <summary>
    ''' Change-password card. Forced after sign-in when the account has a temporary password (staff created by
    ''' the Owner, or after a reset); voluntary from My account. A modal dialog, so it is not maximized.
    ''' </summary>
    Public NotInheritable Class ChangePasswordForm
        Inherits Form

        Private ReadOnly _services As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _forced As Boolean

        Private ReadOnly lblCaption As New LsText With {.Font = Theme.Caption, .ForeColor = Theme.Slate}
        Private ReadOnly lblTitle As LsText = LsText.Heading(String.Empty, Theme.TitleSmall)
        Private ReadOnly lblIntro As LsText = LsText.Para(String.Empty)
        Private ReadOnly txtCurrent As New LsInput With {.LabelText = "Current password", .IsPassword = True, .MaxLength = 72}
        Private ReadOnly txtNew As New LsInput With {.LabelText = "New password", .IsPassword = True, .MaxLength = 72, .HintText = "At least 8 characters, with a letter and a number"}
        Private ReadOnly txtConfirm As New LsInput With {.LabelText = "Confirm new password", .IsPassword = True, .MaxLength = 72}
        Private ReadOnly btnCancel As New LsButton With {.Kind = LsButtonKind.Secondary}
        Private ReadOnly btnSave As New LsButton With {.Text = "Change password", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Key}

        Public Sub New(services As AppServices, user As SessionUser, forced As Boolean)
            _services = services
            _user = user
            _forced = forced
            FormBorderStyle = FormBorderStyle.None
            StartPosition = FormStartPosition.Manual
            ShowInTaskbar = forced
            Text = "LenSync · Change password"
            Icon = Gfx.AppIcon()
            BackColor = Theme.White
            AutoScaleMode = AutoScaleMode.None
            Font = Theme.Body
            KeyPreview = True
            DoubleBuffered = True

            lblCaption.Text = If(forced, "F I R S T   S I G N - I N", "M Y   A C C O U N T")
            lblTitle.Text = If(forced, $"Choose your own password, {user.FirstName}", "Change your password")
            lblIntro.Text = If(forced,
                "Your account has a temporary password. Choose a new one that only you know before you continue.",
                "You'll use the new password the next time you sign in.")
            txtCurrent.LabelText = If(forced, "Temporary password", "Current password")
            btnCancel.Text = If(forced, "Sign out", "Cancel")

            Dim w = Theme.Dpi(500)
            Dim pad = Theme.Dpi(40)
            Dim inner = w - pad * 2
            Dim y = pad
            For Each c As Control In New Control() {lblCaption, lblTitle, lblIntro, txtCurrent, txtNew, txtConfirm}
                c.Location = New Point(pad, y)
                c.Width = inner
                Controls.Add(c)
                Dim gap = If(c Is lblCaption, 8, If(c Is lblTitle, 6, If(c Is lblIntro, 20, 2)))
                y += c.Height + Theme.Dpi(gap)
            Next
            y += Theme.Dpi(12)
            btnSave.Width = btnSave.PreferredWidth()
            btnSave.Location = New Point(w - pad - btnSave.Width, y)
            btnCancel.Width = btnCancel.PreferredWidth()
            btnCancel.Location = New Point(btnSave.Left - Theme.Dpi(10) - btnCancel.Width, y)
            Controls.Add(btnSave)
            Controls.Add(btnCancel)
            ClientSize = New Size(w, y + btnSave.Height + pad)

            AddHandler btnSave.Click, AddressOf SaveClicked
            AddHandler btnCancel.Click, Sub(s, e)
                                            DialogResult = DialogResult.Cancel
                                            Close()
                                        End Sub
            AcceptButton = btnSave
            ActiveControl = txtCurrent
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Escape Then
                DialogResult = DialogResult.Cancel
                Close()
            End If
        End Sub

        Private Async Sub SaveClicked(sender As Object, e As EventArgs)
            If btnSave.IsBusy Then Return
            Dim cur = txtCurrent.Text, nw = txtNew.Text, conf = txtConfirm.Text
            btnSave.SetBusy(True, "Saving…")
            Dim result As Result = Nothing
            Dim failure As Exception = Nothing
            Try
                result = Await Task.Run(Function() _services.Auth.ChangePassword(_user, cur, nw, conf))
            Catch ex As Exception
                failure = ex
            Finally
                If Not IsDisposed Then btnSave.SetBusy(False)
            End Try
            If IsDisposed Then Return
            If failure IsNot Nothing Then
                AppLog.Error("Password change failed.", failure)
                LsDialog.Error(Me, "The password wasn't changed.", "LenSync couldn't reach the database. Try again in a moment.")
                Return
            End If
            If Not result.Ok Then
                Dim target = If(result.Field = "new", txtNew, If(result.Field = "confirm", txtConfirm, txtCurrent))
                target.SetError(result.Message)
                target.Focus()
                Return
            End If
            DialogResult = DialogResult.OK
            Close()
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Using p As New Pen(Theme.Silver, 1)
                g.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1)
            End Using
            Dim m = Theme.DpiF(10)
            Gfx.Viewfinder(g, New RectangleF(m, m, ClientSize.Width - m * 2, ClientSize.Height - m * 2), Theme.Ink, Theme.DpiF(18), Theme.DpiF(1.75F))
        End Sub

        ''' <summary>Shows the card centered over <paramref name="owner"/> with the window dimmed behind it.</summary>
        Public Shared Function Run(owner As Form, services As AppServices, user As SessionUser, forced As Boolean) As Boolean
            Using f As New ChangePasswordForm(services, user, forced)
                Dim area = If(owner IsNot Nothing AndAlso owner.Visible, owner.Bounds, Screen.PrimaryScreen.WorkingArea)
                f.Location = New Point(area.Left + (area.Width - f.Width) \ 2, area.Top + (area.Height - f.Height) \ 2)
                Dim overlay As DimOverlay = Nothing
                If owner IsNot Nothing AndAlso owner.Visible Then
                    overlay = New DimOverlay(owner)
                    overlay.Show(owner)
                End If
                Try
                    Return f.ShowDialog(If(overlay IsNot Nothing, CType(overlay, IWin32Window), owner)) = DialogResult.OK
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
