Option Strict On
Option Explicit On
Option Infer On

Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.IO

Namespace Kit

    ''' <summary>
    ''' Photo helpers for package posters (v1.7). A chosen PNG or JPG is turned upright (phone photos carry an EXIF
    ''' orientation), shrunk so neither side exceeds 1200 px, flattened onto white and saved as JPEG at the best
    ''' quality that stays within 1 MB.
    ''' </summary>
    Public NotInheritable Class ImageTools

        Private Sub New()
        End Sub

        Private Const ExifOrientation As Integer = &H112

        ''' <summary>Reads a PNG/JPG file and returns JPEG bytes of at most <paramref name="maxBytes"/>, longest side ≤ <paramref name="maxSide"/>.</summary>
        Public Shared Function ShrinkPhoto(path As String, maxSide As Integer, maxBytes As Integer) As Byte()
            Using fs = File.OpenRead(path), src = Image.FromStream(fs, True, True)
                Upright(src)
                Dim side = maxSide
                For attempt = 0 To 5
                    Dim scale = Math.Min(1.0, side / CDbl(Math.Max(src.Width, src.Height)))
                    Dim w = Math.Max(1, CInt(Math.Round(src.Width * scale))), h = Math.Max(1, CInt(Math.Round(src.Height * scale)))
                    Using bmp As New Bitmap(w, h, PixelFormat.Format24bppRgb)
                        Using g = Graphics.FromImage(bmp)
                            g.Clear(Color.White)   ' a transparent PNG gets a white ground, like the poster frame
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality
                            g.CompositingQuality = CompositingQuality.HighQuality
                            g.DrawImage(src, New Rectangle(0, 0, w, h))
                        End Using
                        For Each q In {90L, 82L, 74L, 66L}
                            Dim bytes = Jpeg(bmp, q)
                            If bytes.Length <= maxBytes Then Return bytes
                        Next
                    End Using
                    side = CInt(side * 0.85)   ' still too big at quality 66: shrink a little more and try again
                Next
            End Using
            Throw New InvalidOperationException("The photo couldn't be made small enough.")
        End Function

        ''' <summary>Decodes stored photo bytes into a bitmap that no longer needs the stream. Nothing for bad data.</summary>
        Public Shared Function FromBytes(bytes As Byte()) As Bitmap
            If bytes Is Nothing OrElse bytes.Length = 0 Then Return Nothing
            Try
                Using ms As New MemoryStream(bytes), img = Image.FromStream(ms, True, True)
                    Return New Bitmap(img)
                End Using
            Catch ex As ArgumentException
                Return Nothing
            Catch ex As OutOfMemoryException   ' GDI+'s answer to some damaged image files
                Return Nothing
            End Try
        End Function

        Public Shared Function Jpeg(bmp As Image, quality As Long) As Byte()
            Dim codec = ImageCodecInfo.GetImageEncoders().First(Function(c) c.FormatID = ImageFormat.Jpeg.Guid)
            Using ps As New EncoderParameters(1), ms As New MemoryStream()
                ps.Param(0) = New EncoderParameter(Encoder.Quality, quality)
                bmp.Save(ms, codec, ps)
                Return ms.ToArray()
            End Using
        End Function

        ''' <summary>Applies the EXIF orientation so a portrait phone photo isn't shown on its side.</summary>
        Private Shared Sub Upright(img As Image)
            If Not img.PropertyIdList.Contains(ExifOrientation) Then Return
            Dim value = img.GetPropertyItem(ExifOrientation).Value
            If value Is Nothing OrElse value.Length = 0 Then Return
            Dim flip As RotateFlipType
            Select Case value(0)
                Case 2 : flip = RotateFlipType.RotateNoneFlipX
                Case 3 : flip = RotateFlipType.Rotate180FlipNone
                Case 4 : flip = RotateFlipType.Rotate180FlipX
                Case 5 : flip = RotateFlipType.Rotate90FlipX
                Case 6 : flip = RotateFlipType.Rotate90FlipNone
                Case 7 : flip = RotateFlipType.Rotate270FlipX
                Case 8 : flip = RotateFlipType.Rotate270FlipNone
                Case Else : Return
            End Select
            img.RotateFlip(flip)
            img.RemovePropertyItem(ExifOrientation)
        End Sub

    End Class

End Namespace
