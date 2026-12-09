Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.App.Kit
Imports LenSync.Core.Models

Namespace Views

    ' ======================================================================== back link wrapper
    ''' <summary>An inspector with a link bar above it (Today: "Close" hides the session details again).</summary>
    Public NotInheritable Class BackLinkInspector
        Inherits Panel

        Private ReadOnly lnkBack As New LsLink With {.Glyph = Glyphs.Back}
        Private ReadOnly pnlTop As New Panel()

        Public Event BackRequested As EventHandler

        Public Sub New(content As Control, backText As String, Optional glyph As String = Nothing)
            BackColor = Theme.White
            Dock = DockStyle.Fill
            pnlTop.Dock = DockStyle.Top
            pnlTop.Height = Theme.Dpi(44)
            pnlTop.BackColor = Theme.White
            AddHandler pnlTop.Paint, Sub(s, e)
                                         Using p As New Pen(Theme.Mist, 1)
                                             e.Graphics.DrawLine(p, 0, 0, 0, pnlTop.Height)
                                             e.Graphics.DrawLine(p, 0, pnlTop.Height - 1, pnlTop.Width, pnlTop.Height - 1)
                                         End Using
                                     End Sub
            lnkBack.Text = backText
            If glyph IsNot Nothing Then lnkBack.Glyph = glyph
            lnkBack.Location = New Point(Theme.Dpi(24), Theme.Dpi(12))
            AddHandler lnkBack.Click, Sub(s, e) RaiseEvent BackRequested(Me, EventArgs.Empty)
            pnlTop.Controls.Add(lnkBack)
            content.Dock = DockStyle.Fill
            Controls.Add(content)
            Controls.Add(pnlTop)
        End Sub

    End Class

End Namespace
