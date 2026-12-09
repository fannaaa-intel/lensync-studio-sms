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
        Private _footer As String = "Studio scheduling and service management"
        Private _caption As String = String.Empty
        Private ReadOnly _content As New Panel()

        Private _backdrop As Bitmap

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = Theme.Ink
            _content.BackColor = Color.Transparent
            Controls.Add(_content)
        End Sub

        Protected Overrides Sub OnSizeChanged(e As EventArgs)
            MyBase.OnSizeChanged(e)
            _backdrop?.Dispose()
            _backdrop = Nothing
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _backdrop?.Dispose()
            MyBase.Dispose(disposing)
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
            If Width <= 0 OrElse Height <= 0 Then Return
            If _backdrop Is Nothing OrElse _backdrop.Width <> Width OrElse _backdrop.Height <> Height Then
                _backdrop?.Dispose()
                _backdrop = Gfx.Backdrop(Width, Height)
            End If
            g.DrawImageUnscaled(_backdrop, 0, 0)
            Gfx.HighQuality(g)
            Dim x = Gutter
            Dim y = Theme.Dpi(64)
            Gfx.LogoBadge(g, New RectangleF(x, y, Theme.Dpi(64), Theme.Dpi(64)))
            y += Theme.Dpi(64) + Theme.Dpi(28)
            DrawSpaced(g, "LENSYNC", Theme.WordmarkLarge, Color.White, x, y, Theme.DpiF(7))
            y = TaglineTop
            Dim tagH = Gfx.MeasureParagraph(_tagline, Theme.Body, TextWidth).Height
            Gfx.Paragraph(g, _tagline, Theme.Body, Theme.OnInkMuted, New Rectangle(x, y, TextWidth, tagH))
            y += tagH + Theme.Dpi(48)
            If _caption.Length > 0 Then DrawSpaced(g, _caption.ToUpperInvariant(), Theme.Caption, Theme.Gold, x, y, Theme.DpiF(2.5F))

            ' Footer on a glass strip along the bottom.
            Dim footR As New RectangleF(x, Height - Theme.Dpi(76), Math.Min(TextWidth, Gfx.MeasureLine(_footer, Theme.Hint).Width + Theme.Dpi(32)), Theme.Dpi(32))
            If _footer.Length > 0 Then
                Gfx.Glass(g, footR, footR.Height / 2)
                Gfx.Text(g, _footer, Theme.Hint, Theme.OnInkMuted, Rectangle.Round(footR), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            End If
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

        ''' <summary>The letter spacing (at most <paramref name="spacing"/>, never below 0) that keeps the spaced text
        ''' within <paramref name="maxWidth"/>.</summary>
        Public Shared Function FitSpacing(text As String, font As Font, spacing As Single, maxWidth As Single) As Single
            If text.Length < 2 Then Return 0
            Dim glyphs = SpacedWidth(text, font, 0)
            Return Math.Max(0.0F, Math.Min(spacing, (maxWidth - glyphs) / (text.Length - 1)))
        End Function

    End Class

End Namespace
