Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.App.Views
Imports LenSync.Core.Models

Namespace Shell

    ''' <summary>
    ''' Shows a temporary password once (new account or reset). LenSync keeps only its hash, so the Owner copies
    ''' it or reads it to the person now. A small modal card, not maximized.
    ''' </summary>
    Public NotInheritable Class TempPasswordForm
        Inherits Form

        Private ReadOnly _issued As TempPasswordIssued
        Private ReadOnly _isReset As Boolean
        Private ReadOnly btnCopy As New LsButton With {.Text = "Copy sign-in details", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Copy}
        Private ReadOnly btnDone As New LsButton With {.Text = "Done", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Check}

        Private Sub New(issued As TempPasswordIssued, isReset As Boolean)
            _issued = issued
            _isReset = isReset
            FormBorderStyle = FormBorderStyle.None
            StartPosition = FormStartPosition.Manual
            ShowInTaskbar = False
            KeyPreview = True
            BackColor = Theme.White
            Font = Theme.Body
            AutoScaleMode = AutoScaleMode.None
            DoubleBuffered = True
            ClientSize = Theme.Dpi(500, 410)
            For Each b In {btnCopy, btnDone}
                b.Width = b.PreferredWidth()
            Next
            Dim by = ClientSize.Height - Theme.Dpi(32) - btnDone.Height
            btnDone.Location = New Point(ClientSize.Width - Theme.Dpi(36) - btnDone.Width, by)
            btnCopy.Location = New Point(btnDone.Left - Theme.Dpi(10) - btnCopy.Width, by)
            Controls.AddRange(New Control() {btnCopy, btnDone})
            AddHandler btnDone.Click, Sub(s, e) Close()
            AddHandler btnCopy.Click, Sub(s, e)
                                          Dim text = $"LenSync sign-in{Environment.NewLine}Username: {_issued.Username}{Environment.NewLine}Temporary password: {_issued.TempPassword}{Environment.NewLine}You'll choose your own password when you sign in."
                                          If AppointmentDesk.CopyToClipboard(text) Then
                                              btnCopy.Text = "Copied"
                                              btnCopy.Glyph = Glyphs.Check
                                          End If
                                      End Sub
        End Sub

        Public Shared Sub ShowFor(owner As Form, issued As TempPasswordIssued, isReset As Boolean)
            Using f As New TempPasswordForm(issued, isReset)
                Dim area = If(owner IsNot Nothing AndAlso owner.Visible, owner.Bounds, Screen.PrimaryScreen.WorkingArea)
                f.Location = New Point(area.Left + (area.Width - f.Width) \ 2, area.Top + (area.Height - f.Height) \ 2)
                Dim overlay As DimOverlay = Nothing
                If owner IsNot Nothing AndAlso owner.Visible Then
                    overlay = New DimOverlay(owner)
                    overlay.Show(owner)
                End If
                Try
                    f.ShowDialog(If(overlay IsNot Nothing, CType(overlay, IWin32Window), owner))
                Finally
                    If overlay IsNot Nothing Then
                        overlay.Close()
                        overlay.Dispose()
                    End If
                End Try
            End Using
        End Sub

        Protected Overrides Sub OnShown(e As EventArgs)
            MyBase.OnShown(e)
            btnCopy.Focus()
        End Sub

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Escape OrElse e.KeyCode = Keys.Enter Then Close()
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim w = ClientSize.Width
            Using p As New Pen(Theme.Silver, 1)
                g.DrawRectangle(p, 0, 0, w - 1, ClientSize.Height - 1)
            End Using
            Dim m = Theme.DpiF(10)
            Gfx.Viewfinder(g, New RectangleF(m, m, w - m * 2, ClientSize.Height - m * 2), Theme.Ink, Theme.DpiF(18), Theme.DpiF(1.75F))
            Dim x = Theme.Dpi(36), tw = w - x * 2
            Dim y = Theme.Dpi(34)
            BrandPanel.DrawSpaced(g, If(_isReset, "PASSWORD RESET", "NEW ACCOUNT"), Theme.Caption, Theme.Slate, x, y, Theme.DpiF(2.5F))
            y += Theme.Dpi(26)
            Gfx.Text(g, $"Give this to {_issued.FullName}", Theme.TitleSmall, Theme.Ink, New Rectangle(x, y, tw, Theme.Dpi(30)))
            y += Theme.Dpi(36)
            Dim note = "It's shown only this once. They sign in with it and then choose their own password."
            Dim nh = Gfx.MeasureParagraph(note, Theme.Small, tw).Height
            Gfx.Paragraph(g, note, Theme.Small, Theme.Charcoal, New Rectangle(x, y, tw, nh))
            y += nh + Theme.Dpi(18)
            Dim box As New RectangleF(x, y, tw, Theme.Dpi(132))
            Gfx.FillRounded(g, Theme.Snow, box, Theme.DpiF(Theme.RadiusSmall))
            Gfx.DrawRounded(g, Theme.Mist, box, Theme.DpiF(Theme.RadiusSmall))
            Dim bx = x + Theme.Dpi(20)
            Gfx.Text(g, "USERNAME", Theme.Caption, Theme.Slate, New Rectangle(bx, y + Theme.Dpi(16), tw, Theme.Dpi(16)))
            Gfx.Text(g, _issued.Username, Theme.BodyBold, Theme.Ink, New Rectangle(bx, y + Theme.Dpi(34), tw - Theme.Dpi(40), Theme.Dpi(24)))
            Gfx.Text(g, "TEMPORARY PASSWORD", Theme.Caption, Theme.Slate, New Rectangle(bx, y + Theme.Dpi(66), tw, Theme.Dpi(16)))
            BrandPanel.DrawSpaced(g, _issued.TempPassword, Theme.Display, Theme.Ink, bx, y + Theme.Dpi(82), Theme.DpiF(1))
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
