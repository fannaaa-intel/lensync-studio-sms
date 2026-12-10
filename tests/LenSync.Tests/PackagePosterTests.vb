Option Strict On
Option Explicit On
Option Infer On

Imports System.Drawing
Imports System.Drawing.Imaging
Imports System.IO
Imports LenSync.App.Kit
Imports LenSync.Core.Data
Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>v1.7 phase 5: package inclusions, poster photos, the poster wording and the 1080 × 1080 PNG.</summary>
<TestClass>
Public Class PackagePosterTests

    Private Shared Function SelfLove() As Package
        Return New Package With {.PackageId = 3, .Name = "Self-Love / Solo", .Category = "Solo", .BasePrice = 300D, .DurationMin = 15, .PaxIncluded = 1,
                                 .BackdropsIncluded = 1, .PrintsIncluded = 1, .EnhancedPhotos = 10, .RawSoftcopy = True}
    End Function

    ''' <summary>A small real JPEG (or PNG) for photo tests.</summary>
    Private Shared Function ImageBytes(w As Integer, h As Integer, format As ImageFormat) As Byte()
        Using bmp As New Bitmap(w, h), g = Graphics.FromImage(bmp), ms As New MemoryStream()
            g.Clear(Color.SaddleBrown)
            g.FillEllipse(Brushes.Bisque, w \ 4, h \ 4, w \ 2, h \ 2)
            bmp.Save(ms, format)
            Return ms.ToArray()
        End Using
    End Function

    ' ---------------------------------------------------------------- wording
    <TestMethod>
    Public Sub Inclusions_SelfLove_ReadLikeTheStudiosPoster()
        Dim lines = PackageInclusions.Lines(SelfLove())
        CollectionAssert.AreEqual({"1 pax", "15 minutes (Unli Shots)", "1 backdrop", "1 printed 4R copy", "10 enhanced photos", "Soft copy of all raw photos"},
                                  lines.Select(Function(l) l.Text).ToArray())
        CollectionAssert.AreEqual({InclusionKind.Pax, InclusionKind.Time, InclusionKind.Backdrops, InclusionKind.Prints, InclusionKind.EnhancedPhotos, InclusionKind.RawSoftcopy},
                                  lines.Select(Function(l) l.Kind).ToArray())
        Assert.AreEqual("Php 300.00", PackageInclusions.PriceText(300D))
        Assert.AreEqual("Php 1,250.50", PackageInclusions.PriceText(1250.5D))
    End Sub

    <TestMethod>
    Public Sub Inclusions_LeaveOutWhatIsNotIncluded_AndUsePlurals()
        Dim p = New Package With {.Name = "Family / Barkada", .DurationMin = 30, .PaxIncluded = 4, .PaxMax = 6, .BackdropsIncluded = 2,
                                  .PrintsIncluded = 2, .EnhancedPhotos = 1, .RawSoftcopy = False}
        CollectionAssert.AreEqual({"4–6 pax", "30 minutes (Unli Shots)", "2 backdrops", "2 printed 4R copies", "1 enhanced photo"},
                                  PackageInclusions.Lines(p).Select(Function(l) l.Text).ToArray())
        Dim bare = New Package With {.Name = "Mini", .DurationMin = 10, .PaxIncluded = 1, .RawSoftcopy = False}
        Assert.AreEqual(2, PackageInclusions.Lines(bare).Count, "Only pax and minutes when nothing else is included.")
    End Sub

    <TestMethod>
    Public Sub PosterFileName_IsSafe_AndNumbered()
        Assert.AreEqual("Package 3 - Self-Love Solo.png", PackageInclusions.PosterFileName(3, "Self-Love / Solo"))
        Assert.AreEqual("Mini Promo.png", PackageInclusions.PosterFileName(0, "Mini: Promo"))
        Assert.AreEqual("Package 1 - Package.png", PackageInclusions.PosterFileName(1, "///"))
    End Sub

    ' ---------------------------------------------------------------- service
    <TestMethod>
    Public Sub Package_EnhancedPhotos_AndPhoto_AreChecked()
        Dim svc As New CatalogService(New FakeCatalogRepository())
        Dim p = SelfLove() : p.PackageId = 0 : p.EnhancedPhotos = 201
        Assert.AreEqual("enhanced", svc.SavePackage(Sessions.Owner, p).Field)
        p.EnhancedPhotos = 10
        p.Photo = {1, 2, 3, 4, 5, 6, 7, 8, 9} : p.PhotoChanged = True
        Assert.AreEqual("photo", svc.SavePackage(Sessions.Owner, p).Field, "Not a PNG or JPG.")
        Dim big(CatalogService.MaxPhotoBytes) As Byte
        big(0) = &HFF : big(1) = &HD8 : big(2) = &HFF
        p.Photo = big
        Assert.AreEqual("photo", svc.SavePackage(Sessions.Owner, p).Field, "Larger than 1 MB.")
        Assert.IsTrue(CatalogService.IsJpegOrPng(ImageBytes(10, 10, ImageFormat.Png)))
        Assert.IsTrue(CatalogService.IsJpegOrPng(ImageBytes(10, 10, ImageFormat.Jpeg)))
        Assert.IsFalse(CatalogService.IsJpegOrPng(ImageBytes(10, 10, ImageFormat.Bmp)))
    End Sub

    <TestMethod>
    Public Sub Package_Photo_IsSaved_Kept_AndRemoved()
        Dim repo As New FakeCatalogRepository()
        Dim svc As New CatalogService(repo)
        Dim jpg = ImageBytes(40, 50, ImageFormat.Jpeg)
        Dim p = SelfLove() : p.PackageId = 0 : p.Photo = jpg : p.PhotoChanged = True
        Dim id = svc.SavePackage(Sessions.Owner, p).Value
        Assert.IsTrue(svc.ListPackages(True).Single().HasPhoto)
        CollectionAssert.AreEqual(jpg, svc.GetPackagePhoto(id))
        StringAssert.Contains(repo.Audits.Last().Details, "photo set")

        ' An edit that doesn't touch the photo keeps it.
        Dim edit = SelfLove() : edit.PackageId = id : edit.BasePrice = 350D
        Assert.IsTrue(svc.SavePackage(Sessions.Owner, edit).Ok)
        CollectionAssert.AreEqual(jpg, svc.GetPackagePhoto(id))
        Assert.AreEqual(1, svc.ListPackagePhotos().Count)

        ' Remove photo.
        Dim remove = SelfLove() : remove.PackageId = id : remove.PhotoChanged = True : remove.Photo = Nothing
        Assert.IsTrue(svc.SavePackage(Sessions.Owner, remove).Ok)
        Assert.IsNull(svc.GetPackagePhoto(id))
        Assert.IsFalse(svc.ListPackages(True).Single().HasPhoto)
        StringAssert.Contains(repo.Audits.Last().Details, "photo removed")

        ' Staff can't change packages (or their photos).
        Dim byStaff = SelfLove() : byStaff.PackageId = id : byStaff.Photo = jpg : byStaff.PhotoChanged = True
        Assert.IsFalse(svc.SavePackage(Sessions.Staff, byStaff).Ok)
        Assert.IsNull(svc.GetPackagePhoto(id))
    End Sub

    ' ---------------------------------------------------------------- schema and seed
    <TestMethod>
    Public Sub Schema_Seed_AndUpgrade_HaveThePackageCardColumns()
        Dim schema = SqlScripts.ReadResource(SqlScripts.SchemaResource)
        For Each col In {"enhanced_photos", "raw_softcopy", "photo"}
            StringAssert.Contains(schema, "  " & col & " ")
            Assert.IsTrue(SqlScripts.UpgradeColumns.Any(Function(c) c.Table = "packages" AndAlso c.Column = col), col)
        Next
        StringAssert.Contains(schema, "photo               MEDIUMBLOB")
        Dim seed = SqlScripts.ReadResource(SqlScripts.SeedResource)
        ' Self-Love / Solo: 1 pax, 15 min, 1 backdrop, 1 printed copy, 10 enhanced photos, raw soft copy, ₱300.
        StringAssert.Contains(seed, "('Self-Love / Solo', 'Solo',   300.00, 15, 1, NULL, 1, 1, 10, 1,")
        Dim followUp = SqlScripts.UpgradeFollowUps("packages.enhanced_photos").Single()
        StringAssert.StartsWith(followUp, "UPDATE packages SET enhanced_photos = 10, prints_included = 1")
        StringAssert.Contains(followUp, "prints_included = 0 AND enhanced_photos = 0", "Only an untouched seed row is updated.")
    End Sub

    ' ---------------------------------------------------------------- poster image
    <TestMethod>
    Public Sub Poster_Is1080SquarePng_WithAndWithoutPhoto()
        Using photo = ImageTools.FromBytes(ImageBytes(600, 800, ImageFormat.Jpeg))
            For Each withPhoto In {True, False}
                Dim data As New PosterData With {.Package = SelfLove(), .Number = 3, .Photo = If(withPhoto, photo, Nothing),
                                                 .StudioName = "Harbor Light Photo Studio", .StudioLine = "0917 555 0140"}
                Dim png = PackagePoster.RenderPng(data)
                CollectionAssert.AreEqual(New Byte() {&H89, &H50, &H4E, &H47}, png.Take(4).ToArray(), "PNG signature")
                Using ms As New MemoryStream(png), img = Image.FromStream(ms)
                    Assert.AreEqual(1080, img.Width)
                    Assert.AreEqual(1080, img.Height)
                    Using bmp As New Bitmap(img)
                        ' Navy ground in a corner, gold title band, white photo frame.
                        Dim corner = bmp.GetPixel(8, 1070)
                        Assert.IsTrue(corner.B > corner.R AndAlso corner.R < 60, $"navy corner, was {corner}")
                        Dim band = bmp.GetPixel(1000, 130)
                        Assert.IsTrue(band.R > 200 AndAlso band.G > 150 AndAlso band.B < 140, $"gold band, was {band}")
                        Dim frame = bmp.GetPixel(80, 560)
                        Assert.IsTrue(frame.R > 240 AndAlso frame.G > 240 AndAlso frame.B > 240, $"white frame, was {frame}")
                    End Using
                End Using
            Next
        End Using
    End Sub

    <TestMethod>
    Public Sub ShrinkPhoto_MakesAnUprightJpeg_AtMost1200px_And1MB()
        Dim path = IO.Path.Combine(IO.Path.GetTempPath(), "lensync-photo-" & Guid.NewGuid().ToString("N") & ".png")
        Try
            ' A noisy 3000 × 2000 PNG compresses badly, so the quality/size steps are exercised.
            Dim rnd As New Random(7)
            Using bmp As New Bitmap(3000, 2000)
                Using g = Graphics.FromImage(bmp)
                    For i = 1 To 4000
                        Using b As New SolidBrush(Color.FromArgb(rnd.Next(256), rnd.Next(256), rnd.Next(256)))
                            g.FillRectangle(b, rnd.Next(3000), rnd.Next(2000), rnd.Next(4, 60), rnd.Next(4, 60))
                        End Using
                    Next
                End Using
                bmp.Save(path, ImageFormat.Png)
            End Using
            Dim bytes = ImageTools.ShrinkPhoto(path, CatalogService.MaxPhotoSide, CatalogService.MaxPhotoBytes)
            Assert.IsTrue(bytes.Length <= CatalogService.MaxPhotoBytes, $"{bytes.Length} bytes")
            Assert.AreEqual(&HFF, CInt(bytes(0)))
            Assert.AreEqual(&HD8, CInt(bytes(1)))
            Using img = ImageTools.FromBytes(bytes)
                Assert.AreEqual(1200, Math.Max(img.Width, img.Height))
                Assert.AreEqual(800, img.Height)
            End Using
        Finally
            If File.Exists(path) Then File.Delete(path)
        End Try
    End Sub

End Class
