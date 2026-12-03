Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit

Namespace Shell

    ''' <summary>
    ''' The navy left panel of the pre-sign-in screens: aperture mark, spaced LENSYNC wordmark, tagline,
    ''' an optional content area (the wizard's steps) and a film-strip edge at the bottom.
    ''' </summary>
    Public Class BrandPanel
        Inherits Panel

        Private _tagline As String = "Front-desk scheduling for the studio. Book sessions without overlaps, confirm them, and track every one to completion."
        Private _footer As String = "Version 0.1 · Sprint 1"
        Private _caption As String = String.Empty
        Private ReadOnly _content As New Panel()

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = Theme.Ink
            _content.BackColor = Theme.Ink
            Controls.Add(_content)
        End Sub

        Public Property Tagline As String
            Get
                Return _tagline
            End Get
            Set(value As String)
                _tagline = If(value, String.Empty)
                PerformLayout()
                Invalidate()
            End Set
        End Property

        Public Property FooterText As String
            Get
                Return _footer
            End Get
            Set(value As String)
                _footer = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        ''' <summary>Small spaced caption above the content area, e.g. "FIRST-RUN SETUP".</summary>
        Public Property Caption As String
            Get
                Return _caption
            End Get
            Set(value As String)
                _caption = If(value, String.Empty)
                PerformLayout()
                Invalidate()
            End Set
        End Property

        ''' <summary>Area under the tagline for extra controls (the wizard's step list).</summary>
        Public ReadOnly Property Content As Panel
            Get
                Return _content
            End Get
        End Property

        Private ReadOnly Property Gutter As Integer
            Get
                Return Math.Max(Theme.Dpi(40), Width \ 11)
            End Get
        End Property

        Private ReadOnly Property TextWidth As Integer
            Get
                Return Math.Min(Theme.Dpi(420), Width - Gutter * 2)
            End Get
        End Property

        Private ReadOnly Property TaglineTop As Integer
            Get
                ' mark (64) + gap (28) + wordmark line (~48) + breathing room (24)
                Return Theme.Dpi(64) + Theme.Dpi(64) + Theme.Dpi(28) + Theme.Dpi(48) + Theme.Dpi(24)
            End Get
        End Property

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            Dim tagH = Gfx.MeasureParagraph(_tagline, Theme.Body, TextWidth).Height
            Dim contentTop = TaglineTop + tagH + Theme.Dpi(48)
            If _caption.Length > 0 Then contentTop += Theme.Dpi(36)
            _content.Bounds = New Rectangle(Gutter, contentTop, Math.Min(Theme.Dpi(460), Width - Gutter * 2), Math.Max(0, Height - contentTop - Theme.Dpi(110)))
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(Theme.Ink)
            Dim x = Gutter
            Dim y = Theme.Dpi(64)
            Gfx.ApertureMark(g, New RectangleF(x, y, Theme.Dpi(60), Theme.Dpi(60)), Color.White, Theme.DpiF(2.25F))
            y += Theme.Dpi(64) + Theme.Dpi(28)
            DrawSpaced(g, "LENSYNC", Theme.WordmarkLarge, Color.White, x, y, Theme.DpiF(7))
            y = TaglineTop
            Dim tagH = Gfx.MeasureParagraph(_tagline, Theme.Body, TextWidth).Height
            Gfx.Paragraph(g, _tagline, Theme.Body, Theme.OnInkMuted, New Rectangle(x, y, TextWidth, tagH))
            y += tagH + Theme.Dpi(48)
            If _caption.Length > 0 Then DrawSpaced(g, _caption.ToUpperInvariant(), Theme.Caption, Color.White, x, y, Theme.DpiF(2.5F))

            ' Footer line and film-strip perforations along the bottom edge.
            Dim stripH = Theme.Dpi(34)
            Gfx.Text(g, _footer, Theme.Hint, Theme.OnInkMuted, New Rectangle(x, Height - stripH - Theme.Dpi(48), Width - x * 2, Theme.Dpi(20)))
            Using b As New SolidBrush(Theme.InkPressed)
                g.FillRectangle(b, 0, Height - stripH, Width, stripH)
            End Using
            Dim holeW = Theme.Dpi(20), holeH = Theme.Dpi(13), stepX = Theme.Dpi(36)
            Dim hx = Theme.Dpi(14)
            While hx < Width
                Gfx.FillRounded(g, Theme.Charcoal, New RectangleF(hx, Height - stripH + (stripH - holeH) / 2.0F, holeW, holeH), Theme.DpiF(3))
                hx += stepX
            End While
        End Sub

        ''' <summary>Draws text with extra letter spacing (the shared LENSYNC wordmark style).</summary>
        Public Shared Sub DrawSpaced(g As Graphics, text As String, font As Font, color As Color, x As Single, y As Single, spacing As Single)
            Dim cx = x
            For Each ch In text
                Dim s = ch.ToString()
                Dim w = Gfx.MeasureLine(s, font).Width
                TextRenderer.DrawText(g, s, font, New Point(CInt(cx), CInt(y)), color, TextFormatFlags.NoPadding Or TextFormatFlags.NoPrefix)
                cx += w + spacing
            Next
        End Sub

        Public Shared Function SpacedWidth(text As String, font As Font, spacing As Single) As Integer
            Return CInt(text.Sum(Function(ch) Gfx.MeasureLine(ch.ToString(), font).Width + spacing) - spacing)
        End Function

    End Class

End Namespace
