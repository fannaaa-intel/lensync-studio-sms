Option Strict On
Option Explicit On
Option Infer On

Imports System.Drawing.Imaging
Imports System.Drawing.Printing
Imports System.IO
Imports LenSync.App.Kit
Imports LenSync.Core.Models
Imports Microsoft.Reporting.WinForms

Namespace Reports

    ''' <summary>
    ''' Renders the A5 appointment slip (Reports/AppointmentSlip.rdlc, embedded) from a Core
    ''' <see cref="AppointmentSlip"/>: PDF for "Save as PDF", a PNG for the on-screen preview, and EMF pages for
    ''' printing. No database access here; the data comes from FrontDeskService.
    ''' </summary>
    Public NotInheritable Class SlipReport

        Public Const ResourceName As String = "LenSync.App.AppointmentSlip.rdlc"
        Public Const DataSetName As String = "Slip"

        Private Sub New()
        End Sub

        Private Shared Function CreateReport(slip As AppointmentSlip) As LocalReport
            If slip Is Nothing Then Throw New ArgumentNullException(NameOf(slip))
            If slip.Logo Is Nothing OrElse slip.Logo.Length = 0 Then slip.Logo = MarkPng()
            Dim report As New LocalReport()
            Using s = GetType(SlipReport).Assembly.GetManifestResourceStream(ResourceName)
                If s Is Nothing Then Throw New InvalidOperationException("The slip layout is missing from the program.")
                report.LoadReportDefinition(s)
            End Using
            report.DataSources.Add(New ReportDataSource(DataSetName, New List(Of AppointmentSlip) From {slip}))
            Return report
        End Function

        ''' <summary>The slip as a PDF file.</summary>
        Public Shared Function RenderPdf(slip As AppointmentSlip) As Byte()
            Using report = CreateReport(slip)
                Return report.Render("PDF")
            End Using
        End Function

        ''' <summary>The slip's page as a picture for the preview (PNG at <paramref name="dpi"/>).</summary>
        Public Shared Function RenderPreview(slip As AppointmentSlip, Optional dpi As Integer = 120) As Bitmap
            Dim info = $"<DeviceInfo><OutputFormat>PNG</OutputFormat><DpiX>{dpi}</DpiX><DpiY>{dpi}</DpiY><StartPage>1</StartPage><EndPage>1</EndPage></DeviceInfo>"
            Dim bytes As Byte()
            Using report = CreateReport(slip)
                bytes = report.Render("IMAGE", info)
            End Using
            Using ms As New MemoryStream(bytes), img = Image.FromStream(ms)
                Return New Bitmap(img)
            End Using
        End Function

        ''' <summary>How many pages the slip takes (always 1 within the terms limit; checked by the tests).</summary>
        Public Shared Function PageCount(slip As AppointmentSlip) As Integer
            Dim pages = RenderPages(slip)
            For Each p In pages
                p.Dispose()
            Next
            Return pages.Count
        End Function

        ''' <summary>EMF pages for printing (one for a normal slip).</summary>
        Private Shared Function RenderPages(slip As AppointmentSlip) As List(Of Metafile)
            Dim streams As New List(Of MemoryStream)
            Dim warnings As Warning() = Nothing
            Using report = CreateReport(slip)
                report.Render("IMAGE", "<DeviceInfo><OutputFormat>EMF</OutputFormat></DeviceInfo>",
                              Function(name As String, ext As String, enc As Text.Encoding, mime As String, willSeek As Boolean) As Stream
                                  Dim ms As New MemoryStream()
                                  streams.Add(ms)
                                  Return ms
                              End Function, warnings)
            End Using
            Dim pages As New List(Of Metafile)
            For Each buf In streams
                buf.Position = 0
                pages.Add(New Metafile(buf))
            Next
            Return pages
        End Function

        ''' <summary>
        ''' Asks for a printer (Windows print dialog) and prints the slip on A5 when the printer has it.
        ''' Returns False when the user cancels.
        ''' </summary>
        Public Shared Function Print(owner As IWin32Window, slip As AppointmentSlip) As Boolean
            Dim pages = RenderPages(slip)
            Try
                Using doc As New PrintDocument()
                    doc.DocumentName = "Appointment slip " & slip.RefCode
                    Using dlg As New PrintDialog With {.Document = doc, .UseEXDialog = True, .AllowSomePages = False, .AllowSelection = False}
                        If dlg.ShowDialog(owner) <> DialogResult.OK Then Return False
                    End Using
                    Dim a5 = doc.PrinterSettings.PaperSizes.Cast(Of PaperSize)().FirstOrDefault(Function(p) p.Kind = PaperKind.A5)
                    doc.DefaultPageSettings.PaperSize = If(a5, New PaperSize("A5", 583, 827))
                    doc.DefaultPageSettings.Landscape = False
                    Dim index = 0
                    AddHandler doc.PrintPage,
                        Sub(s, e)
                            Dim page = pages(index)
                            Dim r As New Rectangle(e.PageBounds.Left - CInt(e.PageSettings.HardMarginX), e.PageBounds.Top - CInt(e.PageSettings.HardMarginY),
                                                   e.PageBounds.Width, e.PageBounds.Height)
                            e.Graphics.FillRectangle(Brushes.White, r)
                            e.Graphics.DrawImage(page, r)
                            index += 1
                            e.HasMorePages = index < pages.Count
                        End Sub
                    doc.Print()
                End Using
                Return True
            Finally
                For Each p In pages
                    p.Dispose()
                Next
            End Try
        End Function

        ''' <summary>
        ''' The LenSync logo (Assets\logo.png), used on the slip when the studio has no logo. Falls back to the drawn
        ''' aperture mark on an Ink square if the embedded file cannot be read.
        ''' </summary>
        Public Shared Function MarkPng() As Byte()
            Using s = GetType(SlipReport).Assembly.GetManifestResourceStream("LenSync.App.logo.png")
                If s IsNot Nothing Then
                    Using ms As New MemoryStream()
                        s.CopyTo(ms)
                        Return ms.ToArray()
                    End Using
                End If
            End Using
            Using bmp As New Bitmap(256, 256)
                Using g = Graphics.FromImage(bmp)
                    Gfx.HighQuality(g)
                    g.Clear(Color.White)
                    Gfx.FillRounded(g, Theme.Ink, New RectangleF(0, 0, 256, 256), 48)
                    Gfx.ApertureMark(g, New RectangleF(44, 44, 168, 168), Color.White, 12)
                End Using
                Using ms As New MemoryStream()
                    bmp.Save(ms, ImageFormat.Png)
                    Return ms.ToArray()
                End Using
            End Using
        End Function

    End Class

End Namespace
