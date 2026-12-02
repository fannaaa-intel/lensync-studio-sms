Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Reports
Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>The RDLC slip loads and renders (PLAN.md §6.4: A5, print or PDF).</summary>
<TestClass>
Public Class SlipReportTests

    Private Shared Function Sample(Optional notes As String = "") As AppointmentSlip
        Dim d As New AppointmentDetail With {
            .AppointmentId = 1, .RefCode = "LS-2612-0042", .ClientName = "Rhea Agustin", .MobileNo = "09175550140",
            .PackageName = "Family / Barkada", .PaxCount = 5, .StartAt = New DateTime(2026, 12, 12, 14, 15, 0),
            .EndAt = New DateTime(2026, 12, 12, 14, 55, 0), .Status = AppointmentStatus.Confirmed, .Notes = notes}
        d.Lines.Add(New AddonLine With {.AddonId = 2, .Name = "Additional 10 minutes", .Qty = 1})
        d.Lines.Add(New AddonLine With {.AddonId = 4, .Name = "Additional pax", .Qty = 2})
        Dim p As New StudioProfile With {.StudioName = "Harbor Light Photo Studio", .Address = "Rizal St., Aparri", .ContactNo = "0917 555 0100"}
        Return FrontDeskService.BuildSlip(d, p, Nothing, New DateTime(2026, 12, 2, 9, 0, 0))
    End Function

    <TestMethod>
    Public Sub Slip_RendersAsPdf()
        Dim pdf = SlipReport.RenderPdf(Sample("Bring two outfits." & Environment.NewLine & "Pet: one small dog."))
        Assert.IsTrue(pdf.Length > 2000, "PDF is too small")
        Assert.AreEqual("%PDF", Text.Encoding.ASCII.GetString(pdf, 0, 4))
    End Sub

    <TestMethod>
    Public Sub Slip_PreviewIsOneA5Page()
        Using bmp = SlipReport.RenderPreview(Sample("Bring two outfits."), 96)
            ' A5 is 14.8 × 21 cm: about 559 × 794 px at 96 dpi.
            Assert.AreEqual(559, bmp.Width, 4)
            Assert.AreEqual(794, bmp.Height, 4)
            ' For a visual check of the layout: set LENSYNC_SLIP_PREVIEW to a .png path.
            Dim savePath = Environment.GetEnvironmentVariable("LENSYNC_SLIP_PREVIEW")
            If Not String.IsNullOrWhiteSpace(savePath) Then bmp.Save(savePath, Drawing.Imaging.ImageFormat.Png)
        End Using
    End Sub

    <TestMethod>
    Public Sub MissingLogo_UsesLenSyncsMark()
        Dim png = SlipReport.MarkPng()
        Assert.IsTrue(png.Length > 100)
        Assert.AreEqual(&H89, CInt(png(0)))
        Assert.AreEqual("PNG", Text.Encoding.ASCII.GetString(png, 1, 3))
    End Sub

End Class
