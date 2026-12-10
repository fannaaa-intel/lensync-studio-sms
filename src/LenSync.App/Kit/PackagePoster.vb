Option Strict On
Option Explicit On
Option Infer On

Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.Drawing.Text
Imports System.IO
Imports LenSync.Core.Models

Namespace Kit

    ''' <summary>What one poster shows. Images are borrowed: the caller owns and disposes them.</summary>
    Public NotInheritable Class PosterData
        Public Property Package As Package
        ''' <summary>"PACKAGE #n"; 0 leaves the number out (deactivated packages).</summary>
        Public Property Number As Integer
        Public Property Photo As Image
        Public Property StudioName As String = String.Empty
        ''' <summary>Contact number or address under the studio name; may be empty.</summary>
        Public Property StudioLine As String = String.Empty
        ''' <summary>The studio's own logo from Settings; Nothing draws LenSync's aperture logo.</summary>
        Public Property StudioLogo As Image
        ''' <summary>True on screen: an empty photo frame says "Add a photo". A saved poster shows the logo there instead.</summary>
        Public Property ForScreen As Boolean
    End Class

    ''' <summary>
    ''' The package poster (v1.7), laid out like the studio's own price posters, in navy, white and gold:
    ''' "PACKAGE #n", the package name in a big gold title band, the photo in a white frame, the inclusions with
    ''' Segoe MDL2 icons, the price in a big gold pill ("Php 300.00"), and the studio logo and name at the bottom,
    ''' inside gold viewfinder corners. It is drawn in a 1080 × 1080 design space and scaled, so the card in
    ''' Services and the saved 1080 × 1080 PNG are the same picture. Text uses GDI+ (it follows the scale), with
    ''' grayscale anti-aliasing so exported PNGs have no ClearType color fringes.
    ''' </summary>
    Public NotInheritable Class PackagePoster

        Private Sub New()
        End Sub

        ''' <summary>Side of the saved poster: square, the size Facebook and Messenger show best.</summary>
        Public Const ExportSize As Integer = 1080
        Private Const D As Single = 1080.0F   ' design space
        Private Const M As Single = 72.0F     ' outer margin

        Private Shared ReadOnly Semibold As String = Theme.FontFamilySemibold
        Private Shared ReadOnly Regular As String = Theme.FontFamilyName

        ''' <summary>Icon for each inclusion line (Segoe MDL2 Assets).</summary>
        Public Shared Function IconOf(kind As InclusionKind) As String
            Select Case kind
                Case InclusionKind.Pax : Return Glyphs.Contact          ' person
                Case InclusionKind.Time : Return Glyphs.Pending         ' stopwatch
                Case InclusionKind.Backdrops : Return Glyphs.Picture    ' backdrop
                Case InclusionKind.Prints : Return Glyphs.Print         ' printed copy
                Case Else : Return Glyphs.Mail                          ' enhanced photos, soft copy of all raw photos
            End Select
        End Function

        ''' <summary>The poster as a <paramref name="size"/>-pixel square PNG (1080 by default).</summary>
        Public Shared Function RenderPng(data As PosterData, Optional size As Integer = ExportSize) As Byte()
            Using bmp = RenderBitmap(data, size), ms As New MemoryStream()
                bmp.Save(ms, ImageFormat.Png)
                Return ms.ToArray()
            End Using
        End Function

        Public Shared Function RenderBitmap(data As PosterData, size As Integer) As Bitmap
            Dim bmp As New Bitmap(Math.Max(1, size), Math.Max(1, size), PixelFormat.Format32bppArgb)
            bmp.SetResolution(96, 96)
            Using g = Graphics.FromImage(bmp)
                Draw(g, New RectangleF(0, 0, size, size), data)
            End Using
            Return bmp
        End Function

        ''' <summary>Draws the poster into the square <paramref name="r"/> (its width sets the scale).</summary>
        Public Shared Sub Draw(g As Graphics, r As RectangleF, data As PosterData)
            If data Is Nothing OrElse data.Package Is Nothing OrElse r.Width < 8 Then Return
            Dim state = g.Save()
            g.SmoothingMode = SmoothingMode.AntiAlias
            g.InterpolationMode = InterpolationMode.HighQualityBicubic
            g.PixelOffsetMode = PixelOffsetMode.HighQuality
            g.CompositingQuality = CompositingQuality.HighQuality
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit
            g.TranslateTransform(r.X, r.Y)
            g.ScaleTransform(r.Width / D, r.Width / D)
            g.SetClip(New RectangleF(0, 0, D, D), CombineMode.Intersect)
            Dim p = data.Package

            PaintBackground(g)
            Gfx.Viewfinder(g, New RectangleF(34, 34, D - 68, D - 68), Theme.Gold, 74, 6)

            ' Header: PACKAGE #n on the left, the category on the right.
            Using f As New Font(Semibold, 28, FontStyle.Regular, GraphicsUnit.Pixel)
                Tracked(g, If(data.Number > 0, $"PACKAGE #{data.Number}", "PACKAGE"), f, Theme.Gold, M, 66, 7, False)
                Tracked(g, If(p.Category, "").ToUpperInvariant(), f, Color.FromArgb(170, Theme.OnInkMuted), D - M, 66, 7, True)
            End Using

            ' Title band: the package name, big, navy on gold.
            Dim band As New RectangleF(0, 116, D, 132)
            Using b As New LinearGradientBrush(band, Theme.GoldHover, Theme.Gold, LinearGradientMode.Vertical)
                g.FillRectangle(b, band)
            End Using
            Using pen As New Pen(Theme.GoldPressed, 4)
                g.DrawLine(pen, 0, band.Bottom - 2, D, band.Bottom - 2)
            End Using
            FitTitle(g, p.Name, New RectangleF(M, band.Y, D - M * 2, band.Height))

            ' Photo in a white frame.
            Dim frame As New RectangleF(M, 290, 440, 560)
            PaintPhoto(g, frame, data)

            ' What's included.
            Dim lx = frame.Right + 52, lw = D - M - lx
            Using f As New Font(Semibold, 24, FontStyle.Regular, GraphicsUnit.Pixel)
                Tracked(g, "WHAT'S INCLUDED", f, Theme.Gold, lx, 296, 5, False)
            End Using
            Dim lines = PackageInclusions.Lines(p)
            Dim top = 348.0F, bottom = frame.Bottom
            Dim rowH = Math.Min(92.0F, (bottom - top) / Math.Max(1, lines.Count))
            Dim y = top
            For Each line In lines
                PaintInclusion(g, line, New RectangleF(lx, y, lw, rowH))
                y += rowH
            Next

            ' Footer: studio logo and name on the left, the price pill on the right.
            PaintStudio(g, data, New RectangleF(M, 892, 520, 100))
            PaintPrice(g, p.BasePrice, D - M, 892, 100)
            g.Restore(state)
        End Sub

        ' ---------------------------------------------------------------- parts
        Private Shared Sub PaintBackground(g As Graphics)
            Gfx.FillInk(g, New RectangleF(0, 0, D, D))
            Gfx.Glow(g, New PointF(D * 0.98F, D * 0.02F), D * 0.55F, Theme.Gold, 28)
            Gfx.Glow(g, New PointF(D * 0.0F, D * 1.02F), D * 0.7F, Theme.InkLift, 150)
            ' Faint lens rings bottom-right (one gold), the brand's backdrop motif.
            Dim c As New PointF(D + 110, D + 70)
            For i = 0 To 4
                Dim rr = 200.0F + i * 96.0F
                Using pen As New Pen(If(i = 2, Color.FromArgb(46, Theme.Gold), Color.FromArgb(11, Color.White)), 2.0F)
                    g.DrawEllipse(pen, c.X - rr, c.Y - rr, rr * 2, rr * 2)
                End Using
            Next
        End Sub

        ''' <summary>The name at up to 76 px, smaller until it fits; two lines only when even 48 px is too wide.</summary>
        Private Shared Sub FitTitle(g As Graphics, name As String, r As RectangleF)
            Dim text = If(name, "").Trim()
            Using sf As New StringFormat(StringFormat.GenericTypographic) With {.LineAlignment = StringAlignment.Center, .Trimming = StringTrimming.EllipsisWord}
                For px = 76 To 48 Step -4
                    Using f As New Font(Semibold, px, FontStyle.Regular, GraphicsUnit.Pixel)
                        If g.MeasureString(text, f, PointF.Empty, sf).Width <= r.Width Then
                            Using b As New SolidBrush(Theme.Ink)
                                sf.FormatFlags = StringFormatFlags.NoWrap
                                g.DrawString(text, f, b, r, sf)
                            End Using
                            Return
                        End If
                    End Using
                Next
                Using f As New Font(Semibold, 46, FontStyle.Regular, GraphicsUnit.Pixel), b As New SolidBrush(Theme.Ink)
                    g.DrawString(text, f, b, r, sf)
                End Using
            End Using
        End Sub

        Private Shared Sub PaintPhoto(g As Graphics, frame As RectangleF, data As PosterData)
            ' Soft shadow, then the white frame (a print-like border, a little deeper at the bottom).
            For i = 1 To 4
                Using b As New SolidBrush(Color.FromArgb(18, 0, 0, 0))
                    Using path = Gfx.RoundedRect(New RectangleF(frame.X - i * 2 + 6, frame.Y + i * 3, frame.Width + i * 4 - 12, frame.Height + i * 2), 22)
                        g.FillPath(b, path)
                    End Using
                End Using
            Next
            Gfx.FillRounded(g, Color.White, frame, 18)
            Dim inner As New RectangleF(frame.X + 18, frame.Y + 18, frame.Width - 36, frame.Height - 36)
            Using clip = Gfx.RoundedRect(inner, 8)
                Dim st = g.Save()
                g.SetClip(clip, CombineMode.Intersect)
                If data.Photo IsNot Nothing Then
                    ' Cover: fill the frame and crop the overflow evenly (centered).
                    Dim img = data.Photo
                    Dim scale = Math.Max(inner.Width / img.Width, inner.Height / img.Height)
                    Dim sw = inner.Width / scale, sh = inner.Height / scale
                    Dim src As New RectangleF((img.Width - sw) / 2, (img.Height - sh) / 2, sw, sh)
                    g.DrawImage(img, inner, src, GraphicsUnit.Pixel)
                Else
                    Using b As New LinearGradientBrush(inner, Theme.Snow, Theme.Mist, LinearGradientMode.Vertical)
                        g.FillRectangle(b, inner)
                    End Using
                    Dim mark As New RectangleF(inner.X + inner.Width / 2 - 90, inner.Y + inner.Height / 2 - 120, 180, 180)
                    If data.ForScreen Then
                        Gfx.ApertureMark(g, mark, Theme.Silver, 7)
                        Using f As New Font(Semibold, 30, FontStyle.Regular, GraphicsUnit.Pixel), b As New SolidBrush(Theme.Slate),
                              sf As New StringFormat With {.Alignment = StringAlignment.Center}
                            g.DrawString("Add a photo", f, b, New RectangleF(inner.X, mark.Bottom + 34, inner.Width, 44), sf)
                        End Using
                        Using f As New Font(Regular, 22, FontStyle.Regular, GraphicsUnit.Pixel), b As New SolidBrush(Theme.Slate),
                              sf As New StringFormat With {.Alignment = StringAlignment.Center}
                            g.DrawString("Edit the package to choose one", f, b, New RectangleF(inner.X, mark.Bottom + 80, inner.Width, 34), sf)
                        End Using
                    Else
                        PaintLogo(g, data, New RectangleF(inner.X + inner.Width / 2 - 110, inner.Y + inner.Height / 2 - 110, 220, 220), False)
                    End If
                End If
                g.Restore(st)
            End Using
        End Sub

        Private Shared Sub PaintInclusion(g As Graphics, line As InclusionLine, r As RectangleF)
            Dim d = 60.0F
            Dim disc As New RectangleF(r.X, r.Y + (Math.Min(r.Height, 92) - d) / 2 - 6, d, d)
            Using b As New SolidBrush(Color.FromArgb(26, Theme.Gold))
                g.FillEllipse(b, disc)
            End Using
            Using pen As New Pen(Theme.Gold, 3)
                g.DrawEllipse(pen, disc)
            End Using
            Using f As New Font(Theme.GlyphFontName, 28, FontStyle.Regular, GraphicsUnit.Pixel), b As New SolidBrush(Theme.Gold),
                  sf As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
                g.DrawString(IconOf(line.Kind), f, b, New RectangleF(disc.X, disc.Y + 1, disc.Width, disc.Height), sf)
            End Using
            Dim tx = disc.Right + 22
            Dim box As New RectangleF(tx, disc.Y - 12, r.Right - tx, d + 24)
            Using sf As New StringFormat With {.LineAlignment = StringAlignment.Center, .Trimming = StringTrimming.EllipsisWord}
                Using f As New Font(Semibold, 33, FontStyle.Regular, GraphicsUnit.Pixel), b As New SolidBrush(Color.White)
                    ' One line when it fits; the longer lines ("Soft copy of all raw photos") wrap to two at 29 px.
                    If g.MeasureString(line.Text, f).Width <= box.Width Then
                        g.DrawString(line.Text, f, b, box, sf)
                        Return
                    End If
                End Using
                Using f As New Font(Semibold, 29, FontStyle.Regular, GraphicsUnit.Pixel), b As New SolidBrush(Color.White)
                    g.DrawString(line.Text, f, b, box, sf)
                End Using
            End Using
        End Sub

        Private Shared Sub PaintPrice(g As Graphics, price As Decimal, right As Single, top As Single, height As Single)
            Dim text = PackageInclusions.PriceText(price)
            Using f As New Font(Semibold, 50, FontStyle.Regular, GraphicsUnit.Pixel), sf As New StringFormat(StringFormat.GenericTypographic)
                Dim w = g.MeasureString(text, f, PointF.Empty, sf).Width + 88
                Dim pill As New RectangleF(right - w, top, w, height)
                Gfx.Glow(g, New PointF(pill.X + pill.Width / 2, pill.Y + pill.Height / 2), pill.Width * 0.62F, Theme.Gold, 34)
                Using b As New LinearGradientBrush(pill, Theme.GoldHover, Theme.GoldPressed, LinearGradientMode.Vertical)
                    Using path = Gfx.RoundedRect(pill, height / 2)
                        g.FillPath(b, path)
                    End Using
                End Using
                ' Drawn with the default format: the typographic one drops the space in "Php 300.00" at small sizes.
                Using b As New SolidBrush(Theme.Ink), draw As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center, .FormatFlags = StringFormatFlags.NoWrap}
                    g.DrawString(text, f, b, New RectangleF(pill.X - 20, pill.Y + 2, pill.Width + 40, pill.Height), draw)
                End Using
            End Using
        End Sub

        Private Shared Sub PaintStudio(g As Graphics, data As PosterData, r As RectangleF)
            Dim badge As New RectangleF(r.X, r.Y + 4, 92, 92)
            PaintLogo(g, data, badge, True)
            Dim tx = badge.Right + 22
            Dim name = If(String.IsNullOrWhiteSpace(data.StudioName), "LenSync", data.StudioName.Trim())
            Dim hasLine = Not String.IsNullOrWhiteSpace(data.StudioLine)
            Using sf As New StringFormat With {.Trimming = StringTrimming.EllipsisCharacter, .FormatFlags = StringFormatFlags.NoWrap}
                Using f As New Font(Semibold, 32, FontStyle.Regular, GraphicsUnit.Pixel), b As New SolidBrush(Color.White)
                    sf.LineAlignment = If(hasLine, StringAlignment.Far, StringAlignment.Center)
                    g.DrawString(name, f, b, New RectangleF(tx, r.Y, r.Right - tx, If(hasLine, 54, r.Height)), sf)
                End Using
                If hasLine Then
                    Using f As New Font(Regular, 24, FontStyle.Regular, GraphicsUnit.Pixel), b As New SolidBrush(Theme.OnInkMuted)
                        sf.LineAlignment = StringAlignment.Near
                        g.DrawString(data.StudioLine.Trim(), f, b, New RectangleF(tx, r.Y + 58, r.Right - tx, 36), sf)
                    End Using
                End If
            End Using
        End Sub

        ''' <summary>The studio's own logo on a white disc, or LenSync's aperture logo badge when there is none.</summary>
        Private Shared Sub PaintLogo(g As Graphics, data As PosterData, r As RectangleF, onInk As Boolean)
            If data.StudioLogo Is Nothing Then
                If onInk Then
                    Gfx.LogoBadge(g, r)
                Else
                    Gfx.LogoPlain(g, r)
                End If
                Return
            End If
            If onInk Then
                Using b As New SolidBrush(Color.White)
                    g.FillEllipse(b, r)
                End Using
            End If
            Dim inset = If(onInk, r.Width * 0.16F, 0)
            Dim box As New RectangleF(r.X + inset, r.Y + inset, r.Width - inset * 2, r.Height - inset * 2)
            Dim img = data.StudioLogo
            Dim scale = Math.Min(box.Width / img.Width, box.Height / img.Height)
            Dim w = img.Width * scale, h = img.Height * scale
            g.DrawImage(img, New RectangleF(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h))
        End Sub

        ''' <summary>Letter-spaced caps (the brand's caption style), drawn from the left or ending at the right.</summary>
        Private Shared Sub Tracked(g As Graphics, text As String, f As Font, color As Color, x As Single, y As Single, tracking As Single, alignRight As Boolean)
            If String.IsNullOrEmpty(text) Then Return
            Using sf As New StringFormat(StringFormat.GenericTypographic) With {.FormatFlags = StringFormatFlags.MeasureTrailingSpaces}, b As New SolidBrush(color)
                Dim widths = text.Select(Function(ch) g.MeasureString(ch.ToString(), f, PointF.Empty, sf).Width).ToList()
                Dim total = widths.Sum() + tracking * (text.Length - 1)
                Dim cx = If(alignRight, x - total, x)
                For i = 0 To text.Length - 1
                    g.DrawString(text(i).ToString(), f, b, cx, y, sf)
                    cx += widths(i) + tracking
                Next
            End Using
        End Sub

    End Class

End Namespace
