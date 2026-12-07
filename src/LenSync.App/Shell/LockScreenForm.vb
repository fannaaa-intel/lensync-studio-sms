Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports System.Threading.Tasks
Imports LenSync.App.Kit
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Shell

    ''' <summary>
    ''' The idle lock (PLAN.md §6.1): covers the main window after the studio's idle time, or when the user locks
    ''' it (Ctrl+L). Only the signed-in user's password opens it again; after five wrong tries, or with
    ''' "Sign out instead", the session ends. Nothing the user was doing is lost: drawers stay as they were.
    ''' </summary>
    Public NotInheritable Class LockScreenForm
        Inherits Form

        Public Const MaxTries As Integer = AuthService.MaxFailedAttempts

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly _services As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _reason As String
        Private ReadOnly pnlCard As New Panel With {.BackColor = Theme.White}
        Private ReadOnly txtPassword As New LsInput With {.LabelText = "Password", .IsPassword = True, .Glyph = Glyphs.Lock, .MaxLength = 72, .Placeholder = "Your password"}
        Private ReadOnly btnUnlock As New LsButton With {.Text = "Unlock", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Unlock}
        Private ReadOnly lnkSignOut As New LsLink With {.Text = "Sign out instead", .Glyph = Glyphs.SignOut}
        Private ReadOnly tmrClock As New Timer With {.Interval = 15000}
        Private _tries As Integer
        Private _done As Boolean
        Private _backdrop As Bitmap

        ''' <summary>True when the user chose (or was forced) to sign out instead of unlocking.</summary>
        Public Property SignOutRequested As Boolean

        Private Sub New(services As AppServices, user As SessionUser, reason As String)
            _services = services
            _user = user
            _reason = reason
            FormBorderStyle = FormBorderStyle.None
            StartPosition = FormStartPosition.Manual
            ShowInTaskbar = False
            KeyPreview = True
            BackColor = Theme.Ink
            Font = Theme.Body
            AutoScaleMode = AutoScaleMode.None
            DoubleBuffered = True
            Text = "LenSync · Locked"

            pnlCard.Size = Theme.Dpi(420, 380)
            ' Rounded card corners.
            Using path = Gfx.RoundedRect(New RectangleF(0, 0, pnlCard.Width, pnlCard.Height), Theme.DpiF(Theme.RadiusLarge))
                pnlCard.Region = New Region(path)
            End Using
            AddHandler pnlCard.Paint, AddressOf PaintCard
            Dim pad = Theme.Dpi(36)
            Dim inner = pnlCard.Width - pad * 2
            txtPassword.Bounds = New Rectangle(pad, Theme.Dpi(196), inner, txtPassword.PreferredFieldHeight())
            btnUnlock.Bounds = New Rectangle(pad, txtPassword.Bottom + Theme.Dpi(2), inner, Theme.Dpi(Theme.ButtonHeight + 4))
            lnkSignOut.Location = New Point((pnlCard.Width - lnkSignOut.Width) \ 2, btnUnlock.Bottom + Theme.Dpi(16))
            pnlCard.Controls.AddRange(New Control() {txtPassword, btnUnlock, lnkSignOut})
            Controls.Add(pnlCard)
            AcceptButton = btnUnlock
            AddHandler btnUnlock.Click, AddressOf UnlockClicked
            AddHandler lnkSignOut.Click, Sub(s, e)
                                             SignOutRequested = True
                                             Finish()
                                         End Sub
            AddHandler tmrClock.Tick, Sub(s, e) Invalidate()
            tmrClock.Start()
        End Sub

        ''' <summary>Locks <paramref name="owner"/> until unlocked. Returns True to keep the session, False to sign out.</summary>
        Public Shared Function Run(owner As Form, services As AppServices, user As SessionUser, reason As String) As Boolean
            Using f As New LockScreenForm(services, user, reason)
                f.Bounds = If(owner IsNot Nothing AndAlso owner.WindowState <> FormWindowState.Minimized, owner.Bounds, Screen.PrimaryScreen.Bounds)
                If owner IsNot Nothing AndAlso owner.WindowState = FormWindowState.Minimized Then owner.WindowState = FormWindowState.Maximized
                f.ShowDialog(owner)
                Return Not f.SignOutRequested
            End Using
        End Function

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            If pnlCard Is Nothing Then Return
            pnlCard.Location = New Point((ClientSize.Width - pnlCard.Width) \ 2, Math.Max(Theme.Dpi(24), (ClientSize.Height - pnlCard.Height) \ 2 + Theme.Dpi(40)))
        End Sub

        Protected Overrides Sub OnShown(e As EventArgs)
            MyBase.OnShown(e)
            Activate()
            txtPassword.Focus()
        End Sub

        Private Async Sub UnlockClicked(sender As Object, e As EventArgs)
            If btnUnlock.IsBusy Then Return
            Dim pw = txtPassword.Text
            If pw.Length = 0 Then
                txtPassword.SetError("Enter your password.")
                Return
            End If
            btnUnlock.SetBusy(True, "Checking…")
            Dim r As Result = Nothing
            Try
                r = Await Task.Run(Function() _services.Auth.Unlock(_user, pw))
            Catch ex As Exception
                AppLog.Error("Unlock check failed.", ex)
                r = Result.Fail("LenSync couldn't reach the database. Try again in a moment.")
            Finally
                If Not IsDisposed Then btnUnlock.SetBusy(False)
            End Try
            If IsDisposed Then Return
            If r.Ok Then
                Finish()
                Return
            End If
            _tries += 1
            txtPassword.Text = String.Empty
            If _tries >= MaxTries Then
                SignOutRequested = True
                LsDialog.Warning(Me, "Signed out for safety.", $"{MaxTries} wrong passwords in a row. Sign in again from the start screen.")
                Finish()
                Return
            End If
            Dim left = MaxTries - _tries
            txtPassword.SetError(r.Message & If(left <= 2, $" {left} {If(left = 1, "try", "tries")} left before you're signed out.", ""))
            txtPassword.Focus()
        End Sub

        Private Sub Finish()
            _done = True
            Close()
        End Sub

        Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
            ' Alt+F4 doesn't get past the lock; only Unlock or Sign out do.
            If Not _done AndAlso e.CloseReason = CloseReason.UserClosing Then e.Cancel = True
            MyBase.OnFormClosing(e)
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            If ClientSize.Width <= 0 OrElse ClientSize.Height <= 0 Then Return
            If _backdrop Is Nothing OrElse _backdrop.Size <> ClientSize Then
                _backdrop?.Dispose()
                _backdrop = Gfx.Backdrop(ClientSize.Width, ClientSize.Height)
            End If
            g.DrawImageUnscaled(_backdrop, 0, 0)
            Gfx.HighQuality(g)
            Dim m = Theme.DpiF(32)
            Gfx.Viewfinder(g, New RectangleF(m, m, ClientSize.Width - m * 2, ClientSize.Height - m * 2), Color.FromArgb(90, Theme.Gold), Theme.DpiF(30), Theme.DpiF(1.5F))
            Dim ls = Theme.DpiF(40)
            Gfx.LogoBadge(g, New RectangleF(m + Theme.DpiF(24), m + Theme.DpiF(24), ls, ls))
            BrandPanel.DrawSpaced(g, "LENSYNC", Theme.TitleSmall, Color.White, m + Theme.DpiF(24) + ls + Theme.DpiF(14), m + Theme.DpiF(24) + (ls - Theme.TitleSmall.Height) / 2, Theme.DpiF(4))
            Dim now = Clock.Now
            Dim timeTop = pnlCard.Top - Theme.Dpi(110)
            Gfx.Text(g, now.ToString("h:mm tt", _en), Theme.Display, Color.White, New Rectangle(0, timeTop, ClientSize.Width, Theme.Dpi(44)), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Gfx.Text(g, now.ToString(Theme.LongDateFormat, _en), Theme.Body, Theme.OnInkMuted, New Rectangle(0, timeTop + Theme.Dpi(46), ClientSize.Width, Theme.Dpi(24)), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
        End Sub

        Private Sub PaintCard(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim w = pnlCard.Width
            Dim m = Theme.DpiF(10)
            Gfx.Viewfinder(g, New RectangleF(m, m, w - m * 2, pnlCard.Height - m * 2), Theme.Ink, Theme.DpiF(18), Theme.DpiF(1.75F))
            Dim d = Theme.Dpi(64)
            Dim circle As New Rectangle((w - d) \ 2, Theme.Dpi(34), d, d)
            Using b As New SolidBrush(Theme.Ink)
                g.FillEllipse(b, circle)
            End Using
            Gfx.Text(g, _user.Initials, Theme.TitleSmall, Color.White, circle, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Gfx.Text(g, _user.FullName, Theme.TitleSmall, Theme.Ink, New Rectangle(0, Theme.Dpi(110), w, Theme.Dpi(28)), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Gfx.Text(g, "LenSync locked " & _reason, Theme.Small, Theme.Slate, New Rectangle(Theme.Dpi(24), Theme.Dpi(140), w - Theme.Dpi(48), Theme.Dpi(22)), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                tmrClock.Dispose()
                _backdrop?.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
