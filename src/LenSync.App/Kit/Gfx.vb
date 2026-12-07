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

        ''' <summary>A soft, diffuse drop shadow under a card: stacked, fading rounded rectangles offset downward.</summary>
        Public Shared Sub Shadow(g As Graphics, r As RectangleF, radius As Single, Optional depth As Integer = 6)
            For i = depth To 1 Step -1
                Dim alpha = CInt(7 * (1 - (i - 1) / CSng(depth))) + 2
                Dim grow = Theme.DpiF(i)
                Dim rr As New RectangleF(r.X - grow / 2, r.Y + grow * 0.6F, r.Width + grow, r.Height + grow / 2)
                FillRounded(g, Color.FromArgb(alpha, Theme.InkDeep), rr, radius + grow / 2)
            Next
        End Sub

        ''' <summary>Fills a rounded rectangle with a two-stop gradient (angle in degrees; 90 = top to bottom).</summary>
        Public Shared Sub FillGradient(g As Graphics, r As RectangleF, radius As Single, c1 As Color, c2 As Color, Optional angle As Single = 90)
            If r.Width < 1 OrElse r.Height < 1 Then Return
            Using path = RoundedRect(r, radius), b As New LinearGradientBrush(New RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), c1, c2, angle)
                g.FillPath(b, path)
            End Using
        End Sub

        ''' <summary>Navy gradient used by title bands, drawers and KPI cards (deep → navy → lifted, diagonal).</summary>
        Public Shared Sub FillInk(g As Graphics, r As RectangleF, Optional radius As Single = 0)
            If r.Width < 1 OrElse r.Height < 1 Then Return
            Using b As New LinearGradientBrush(New RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), Theme.InkDeep, Theme.InkLift, LinearGradientMode.ForwardDiagonal)
                b.InterpolationColors = New ColorBlend() With {.Colors = {Theme.InkDeep, Theme.Ink, Theme.InkLift}, .Positions = {0.0F, 0.55F, 1.0F}}
                If radius > 0 Then
                    Using path = RoundedRect(r, radius)
                        g.FillPath(b, path)
                    End Using
                Else
                    g.FillRectangle(b, r)
                End If
            End Using
        End Sub

        ''' <summary>A round light glow that fades to nothing at its edge (no visible rim).</summary>
        Public Shared Sub Glow(g As Graphics, center As PointF, radius As Single, glowColor As Color, alpha As Integer)
            If radius < 2 Then Return
            Using path As New GraphicsPath()
                path.AddEllipse(center.X - radius, center.Y - radius, radius * 2, radius * 2)
                Using b As New PathGradientBrush(path)
                    b.CenterPoint = center
                    b.CenterColor = Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), glowColor)
                    b.SurroundColors = {Color.FromArgb(0, glowColor)}
                    b.Blend = New Blend() With {.Factors = {0.0F, 0.25F, 0.65F, 1.0F}, .Positions = {0.0F, 0.4F, 0.75F, 1.0F}}
                    g.FillPath(b, path)
                End Using
            End Using
        End Sub

        ''' <summary>
        ''' The navy backdrop shared by the sign-in, setup, connection and lock screens: diagonal navy gradient, a warm
        ''' gold glow top-right, a cool navy glow bottom-left, faint lens rings (one gold) and a fading dot grid.
        ''' Draw it into a cached bitmap; it is too heavy to repaint on every frame.
        ''' </summary>
        Public Shared Function Backdrop(w As Integer, h As Integer) As Bitmap
            Dim bmp As New Bitmap(Math.Max(1, w), Math.Max(1, h))
            Using g = Graphics.FromImage(bmp)
                g.SmoothingMode = SmoothingMode.AntiAlias
                FillInk(g, New RectangleF(0, 0, w, h))
                Dim big As Single = Math.Max(w, h)
                Glow(g, New PointF(w * 0.96F, h * 0.04F), big * 0.55F, Theme.Gold, 46)
                Glow(g, New PointF(w * 0.02F, h * 1.0F), big * 0.6F, Theme.InkLift, 150)
                Dim c As New PointF(w * 1.02F, h * 0.92F)
                Dim baseR As Single = Math.Min(w, h)
                For i = 0 To 5
                    Dim r = baseR * (0.14F + i * 0.1F)
                    Using p As New Pen(If(i = 2, Color.FromArgb(80, Theme.Gold), Color.FromArgb(22, Color.White)), If(i = 2, Theme.DpiF(1.5F), 1.0F))
                        g.DrawEllipse(p, c.X - r, c.Y - r, r * 2, r * 2)
                    End Using
                Next
                Dim stepPx = Theme.Dpi(22)
                Dim dot = Theme.DpiF(1.6F)
                Using b As New SolidBrush(Color.White)
                    For y = stepPx \ 2 To h Step stepPx
                        For x = stepPx \ 2 To w Step stepPx
                            Dim a = CInt(34 * (x / CSng(w)) * (1 - y / CSng(h)))
                            If a < 3 Then Continue For
                            b.Color = Color.FromArgb(a, Color.White)
                            g.FillEllipse(b, x - dot / 2, y - dot / 2, dot, dot)
                        Next
                    Next
                End Using
            End Using
            Return bmp
        End Function

        ''' <summary>
        ''' The box of a field (select, date): soft fill at rest, white with a slate edge on hover, and white inside a
        ''' gold focus halo when focused or open (gold means focus). Errors keep the heavy navy edge.
        ''' </summary>
        Public Shared Sub FieldBox(g As Graphics, b As RectangleF, enabled As Boolean, active As Boolean, hover As Boolean, Optional hasError As Boolean = False)
            Dim radius = Theme.DpiF(Theme.RadiusSmall)
            If Not enabled Then
                FillRounded(g, Theme.Snow, b, radius)
                DrawRounded(g, Theme.Mist, b, radius, Theme.DpiF(1))
            ElseIf active AndAlso Not hasError Then
                FillRounded(g, Theme.FocusHalo, b, radius)
                Dim ring = Theme.DpiF(3)
                Dim inner As New RectangleF(b.X + ring, b.Y + ring, b.Width - ring * 2, b.Height - ring * 2)
                FillRounded(g, Theme.White, inner, radius - ring / 2)
                DrawRounded(g, Theme.GoldDeep, inner, radius - ring / 2, Theme.DpiF(1.25F))
            Else
                FillRounded(g, If(hover OrElse hasError, Theme.White, Theme.InputFill), b, radius)
                DrawRounded(g, If(hasError, Theme.Ink, If(hover, Theme.Slate, Theme.Mist)), b, radius, If(hasError, Theme.DpiF(2), Theme.DpiF(1.25F)))
            End If
        End Sub

        ''' <summary>A frosted-glass rounded rectangle on navy (alpha scaled by <paramref name="p"/>, 0..1).</summary>
        Public Shared Sub Glass(g As Graphics, r As RectangleF, radius As Single, Optional p As Single = 1)
            Using path = RoundedRect(New RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), radius)
                Using b As New SolidBrush(Color.FromArgb(CInt(Theme.GlassOnInk.A * p), Theme.GlassOnInk))
                    g.FillPath(b, path)
                End Using
                Using pen As New Pen(Color.FromArgb(CInt(Theme.GlassLineOnInk.A * p), Theme.GlassLineOnInk), 1.0F)
                    g.DrawPath(pen, path)
                End Using
            End Using
        End Sub

        ' ---------------------------------------------------------------- the studio's logo (Assets\logo.png)
        Private Shared _logo As Image
        Private Shared ReadOnly LogoCache As New Dictionary(Of Integer, Bitmap)

        ''' <summary>The LenSync aperture logo (embedded resource), or Nothing if it couldn't load.</summary>
        Public Shared ReadOnly Property Logo As Image
            Get
                If _logo Is Nothing Then
                    Try
                        Using s = GetType(Gfx).Assembly.GetManifestResourceStream("LenSync.App.logo.png")
                            If s IsNot Nothing Then
                                Using img = Image.FromStream(s)
                                    _logo = New Bitmap(img)
                                End Using
                            End If
                        End Using
                    Catch
                        _logo = Nothing
                    End Try
                End If
                Return _logo
            End Get
        End Property

        ''' <summary>The logo pre-scaled to <paramref name="size"/> px with high-quality filtering (cached).</summary>
        Public Shared Function LogoAt(size As Integer) As Bitmap
            If Logo Is Nothing OrElse size < 4 Then Return Nothing
            Dim bmp As Bitmap = Nothing
            If LogoCache.TryGetValue(size, bmp) Then Return bmp
            bmp = New Bitmap(size, size, Imaging.PixelFormat.Format32bppPArgb)
            Using g = Graphics.FromImage(bmp)
                g.InterpolationMode = InterpolationMode.HighQualityBicubic
                g.PixelOffsetMode = PixelOffsetMode.HighQuality
                g.SmoothingMode = SmoothingMode.AntiAlias
                g.DrawImage(Logo, New Rectangle(0, 0, size, size))
            End Using
            LogoCache(size) = bmp
            Return bmp
        End Function

        ''' <summary>
        ''' The logo on a white disc, for navy backgrounds (the logo's black blades need a light ground).
        ''' <paramref name="p"/> fades it in (0..1). Falls back to the drawn aperture mark.
        ''' </summary>
        Public Shared Sub LogoBadge(g As Graphics, r As RectangleF, Optional p As Single = 1)
            Dim state = g.Save()
            g.SmoothingMode = SmoothingMode.AntiAlias
            Dim a = CInt(255 * Math.Max(0, Math.Min(1, p)))
            Glow(g, New PointF(r.X + r.Width / 2, r.Y + r.Height / 2), r.Width * 0.85F, Theme.Gold, CInt(36 * p))
            Using b As New SolidBrush(Color.FromArgb(a, Color.White))
                g.FillEllipse(b, r)
            End Using
            Dim inset = r.Width * 0.12F
            Dim inner As New RectangleF(r.X + inset, r.Y + inset, r.Width - inset * 2, r.Height - inset * 2)
            Dim bmp = LogoAt(CInt(Math.Round(inner.Width)))
            If bmp IsNot Nothing Then
                If a >= 250 Then
                    g.DrawImage(bmp, inner.X, inner.Y)
                Else
                    Using ia As New Imaging.ImageAttributes()
                        ia.SetColorMatrix(New Imaging.ColorMatrix() With {.Matrix33 = a / 255.0F})
                        g.DrawImage(bmp, Rectangle.Round(inner), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, ia)
                    End Using
                End If
            Else
                ApertureMark(g, inner, Color.FromArgb(a, Theme.Ink))
            End If
            g.Restore(state)
        End Sub

        ''' <summary>The logo alone (for white backgrounds).</summary>
        Public Shared Sub LogoPlain(g As Graphics, r As RectangleF)
            Dim bmp = LogoAt(CInt(Math.Round(r.Width)))
            If bmp IsNot Nothing Then
                g.DrawImage(bmp, r.X, r.Y)
            Else
                ApertureMark(g, r, Theme.Ink)
            End If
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

        <Runtime.InteropServices.DllImport("dwmapi.dll")>
        Private Shared Function DwmSetWindowAttribute(hwnd As IntPtr, attr As Integer, ByRef value As Integer, size As Integer) As Integer
        End Function

        ''' <summary>
        ''' Rounds the corners of a borderless pop-up (dialog, toast). Windows 11 rounds it natively through DWM
        ''' (returns True, and DWM also draws the hairline edge); elsewhere the window gets a rounded Region
        ''' (returns False, so the caller draws its own rounded edge). Call from OnHandleCreated.
        ''' </summary>
        Public Shared Function RoundWindow(f As Form, radius As Integer) As Boolean
            ' OSVersion lies without a manifest, so the build number comes from the registry.
            If IsWindows11() Then
                Try
                    Dim pref = 2 ' DWMWCP_ROUND
                    If DwmSetWindowAttribute(f.Handle, 33, pref, 4) = 0 Then Return True
                Catch ex As DllNotFoundException
                Catch ex As EntryPointNotFoundException
                End Try
            End If
            Using path = RoundedRect(New RectangleF(0, 0, f.Width, f.Height), radius)
                f.Region = New Region(path)
            End Using
            Return False
        End Function

        ''' <summary>
        ''' Edge of a white pop-up card (dialog, password cards): a rounded hairline when the corners aren't native,
        ''' plus light viewfinder corners. <paramref name="heavy"/> (errors, warnings) makes them navy and thick.
        ''' </summary>
        Public Shared Sub PopupFrame(g As Graphics, size As Size, nativeRound As Boolean, Optional heavy As Boolean = False)
            If Not nativeRound Then DrawRounded(g, Theme.Silver, New RectangleF(0, 0, size.Width, size.Height), Theme.DpiF(Theme.Radius))
            Dim m = Theme.DpiF(12)
            Viewfinder(g, New RectangleF(m, m, size.Width - m * 2, size.Height - m * 2), If(heavy, Theme.Ink, Theme.Silver), Theme.DpiF(16), Theme.DpiF(If(heavy, 3.0F, 1.5F)))
        End Sub

        Private Shared Function IsWindows11() As Boolean
            Try
                Dim build = TryCast(Microsoft.Win32.Registry.GetValue("HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", Nothing), String)
                Dim n As Integer
                Return Integer.TryParse(build, n) AndAlso n >= 22000
            Catch
                Return False
            End Try
        End Function

        Private Shared _appIcon As Icon

        ''' <summary>Window icon: the studio's aperture logo (Assets\lensync.ico); a drawn mark if it can't load.</summary>
        Public Shared Function AppIcon() As Icon
            If _appIcon Is Nothing Then
                Try
                    Using s = GetType(Gfx).Assembly.GetManifestResourceStream("LenSync.App.lensync.ico")
                        If s IsNot Nothing Then _appIcon = New Icon(s)
                    End Using
                Catch
                    _appIcon = Nothing
                End Try
            End If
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
