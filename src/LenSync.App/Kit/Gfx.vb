Option Strict On
Option Explicit On
Option Infer On

Imports System.Drawing.Drawing2D
Imports System.Drawing.Text

Namespace Kit

    ''' <summary>GDI+ helpers shared by the owner-drawn kit.</summary>
    Public NotInheritable Class Gfx

        Private Sub New()
        End Sub

        Public Shared Sub HighQuality(g As Graphics)
            g.SmoothingMode = SmoothingMode.AntiAlias
            g.PixelOffsetMode = PixelOffsetMode.HighQuality
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit
        End Sub

        Public Shared Function RoundedRect(r As RectangleF, radius As Single) As GraphicsPath
            Dim path As New GraphicsPath()
            Dim d = Math.Min(radius * 2, Math.Min(r.Width, r.Height))
            If d <= 1 Then
                path.AddRectangle(r)
                Return path
            End If
            path.AddArc(r.X, r.Y, d, d, 180, 90)
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90)
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90)
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90)
            path.CloseFigure()
            Return path
        End Function

        Public Shared Sub FillRounded(g As Graphics, color As Color, r As RectangleF, radius As Single)
            Using path = RoundedRect(r, radius), b As New SolidBrush(color)
                g.FillPath(b, path)
            End Using
        End Sub

        Public Shared Sub DrawRounded(g As Graphics, color As Color, r As RectangleF, radius As Single, Optional width As Single = 1.0F, Optional dashed As Boolean = False)
            Dim half = width / 2
            Dim inner As New RectangleF(r.X + half, r.Y + half, r.Width - width, r.Height - width)
            Using path = RoundedRect(inner, radius), p As New Pen(color, width)
                If dashed Then p.DashPattern = {3.0F, 2.0F}
                g.DrawPath(p, path)
            End Using
        End Sub

        ''' <summary>A soft drop shadow under a card: a few stacked, fading rounded rectangles.</summary>
        Public Shared Sub Shadow(g As Graphics, r As RectangleF, radius As Single, Optional depth As Integer = 6)
            For i = depth To 1 Step -1
                Dim alpha = CInt(10 * (1 - (i - 1) / depth)) + 2
                Dim grow = Theme.DpiF(i)
                Dim rr As New RectangleF(r.X - grow / 2, r.Y + grow / 2, r.Width + grow, r.Height + grow)
                FillRounded(g, Color.FromArgb(alpha, Theme.InkPressed), rr, radius + grow / 2)
            Next
        End Sub

        ''' <summary>
        ''' Camera-viewfinder corner brackets, the brand motif shared with the billing app.
        ''' Marks the active nav tab, focused cards and the selected day.
        ''' </summary>
        Public Shared Sub Viewfinder(g As Graphics, r As RectangleF, color As Color, arm As Single, thickness As Single)
            Using p As New Pen(color, thickness)
                p.StartCap = LineCap.Square
                p.EndCap = LineCap.Square
                Dim h = thickness / 2
                Dim l = r.Left + h, t = r.Top + h, rt = r.Right - h, b = r.Bottom - h
                g.DrawLines(p, {New PointF(l, t + arm), New PointF(l, t), New PointF(l + arm, t)})
                g.DrawLines(p, {New PointF(rt - arm, t), New PointF(rt, t), New PointF(rt, t + arm)})
                g.DrawLines(p, {New PointF(l, b - arm), New PointF(l, b), New PointF(l + arm, b)})
                g.DrawLines(p, {New PointF(rt - arm, b), New PointF(rt, b), New PointF(rt, b - arm)})
            End Using
        End Sub

        ''' <summary>
        ''' LenSync's aperture mark: a ring with six blades meeting around a hexagonal opening. Drawn in one color.
        ''' </summary>
        Public Shared Sub ApertureMark(g As Graphics, r As RectangleF, color As Color, Optional stroke As Single = 0)
            Dim cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2
            Dim w = If(stroke > 0, stroke, Math.Max(1.2F, r.Width / 18.0F))
            Dim radius = Math.Min(r.Width, r.Height) / 2 - w / 2
            Dim inner = radius * 0.4F
            Dim verts(5) As PointF
            For i = 0 To 5
                Dim a = (i * 60 - 90) * Math.PI / 180
                verts(i) = New PointF(CSng(inner * Math.Cos(a)), CSng(inner * Math.Sin(a)))
            Next
            Dim state = g.Save()
            Using p As New Pen(color, w)
                p.LineJoin = LineJoin.Round
                g.DrawEllipse(p, cx - radius, cy - radius, radius * 2, radius * 2)
                For i = 0 To 5
                    Dim v = verts(i), nxt = verts((i + 1) Mod 6)
                    Dim dx = nxt.X - v.X, dy = nxt.Y - v.Y
                    Dim len = CSng(Math.Sqrt(dx * dx + dy * dy))
                    dx /= len : dy /= len
                    ' Walk backwards from v along the blade edge until the ring.
                    Dim vd = v.X * dx + v.Y * dy
                    Dim t = vd + CSng(Math.Sqrt(vd * vd - (v.X * v.X + v.Y * v.Y) + radius * radius))
                    Dim start As New PointF(cx + v.X - t * dx, cy + v.Y - t * dy)
                    g.DrawLine(p, start, New PointF(cx + nxt.X, cy + nxt.Y))
                Next
            End Using
            g.Restore(state)
        End Sub

        ''' <summary>Draws a Segoe MDL2 glyph centered in <paramref name="r"/>.</summary>
        Public Shared Sub Glyph(g As Graphics, glyph As String, sizePt As Single, color As Color, r As Rectangle)
            TextRenderer.DrawText(g, glyph, Theme.GlyphFont(sizePt), r, color,
                                  TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPadding Or TextFormatFlags.SingleLine)
        End Sub

        ''' <summary>Single-line text with ellipsis.</summary>
        Public Shared Sub Text(g As Graphics, s As String, font As Font, color As Color, r As Rectangle, Optional flags As TextFormatFlags = TextFormatFlags.Left Or TextFormatFlags.VerticalCenter)
            TextRenderer.DrawText(g, s, font, r, color, flags Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine Or TextFormatFlags.NoPadding)
        End Sub

        ''' <summary>Wrapped text inside a rectangle.</summary>
        Public Shared Sub Paragraph(g As Graphics, s As String, font As Font, color As Color, r As Rectangle)
            TextRenderer.DrawText(g, s, font, r, color, TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix Or TextFormatFlags.Left Or TextFormatFlags.Top Or TextFormatFlags.NoPadding)
        End Sub

        Public Shared Function MeasureParagraph(s As String, font As Font, width As Integer) As Size
            Return TextRenderer.MeasureText(s, font, New Size(width, Integer.MaxValue), TextFormatFlags.WordBreak Or TextFormatFlags.NoPrefix Or TextFormatFlags.NoPadding)
        End Function

        Public Shared Function MeasureLine(s As String, font As Font) As Size
            Return TextRenderer.MeasureText(s, font, New Size(Integer.MaxValue, Integer.MaxValue), TextFormatFlags.NoPrefix Or TextFormatFlags.NoPadding Or TextFormatFlags.SingleLine)
        End Function

        ''' <summary>Diagonal hatch used for "closed" and "not available" areas (pattern, not color, carries the meaning).</summary>
        Public Shared Function Hatch(fore As Color, back As Color) As HatchBrush
            Return New HatchBrush(HatchStyle.WideUpwardDiagonal, fore, back)
        End Function

        Private Shared _appIcon As Icon

        ''' <summary>Window icon: white aperture mark on an Ink rounded square, drawn at runtime (no image files).</summary>
        Public Shared Function AppIcon() As Icon
            If _appIcon Is Nothing Then
                Using bmp As New Bitmap(32, 32)
                    Using g = Graphics.FromImage(bmp)
                        HighQuality(g)
                        g.Clear(Color.Transparent)
                        FillRounded(g, Theme.Ink, New RectangleF(0, 0, 32, 32), 7)
                        ApertureMark(g, New RectangleF(5, 5, 22, 22), Color.White, 1.8F)
                    End Using
                    _appIcon = Icon.FromHandle(bmp.GetHicon())
                End Using
            End If
            Return _appIcon
        End Function

    End Class

End Namespace
