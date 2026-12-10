Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Reports
Imports LenSync.Core.Data
Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>v1.7 phase 6: terms and conditions on the slip (studio_profile.terms_text).</summary>
<TestClass>
Public Class SlipTermsTests

    Private Shared ReadOnly NL As String = Environment.NewLine

    Private Shared Function Profile(Optional terms As String = Nothing) As StudioProfile
        Return New StudioProfile With {.StudioName = "Harbor Light", .RefPrefix = "HL", .SlotStepMin = 5, .BufferMin = 5, .IdleLockMin = 15, .TermsText = terms}
    End Function

    Private Shared Function Slip(terms As String, Optional notes As String = "Bring two outfits.") As AppointmentSlip
        Dim d As New AppointmentDetail With {
            .AppointmentId = 1, .RefCode = "LS-2612-0042", .ClientName = "Rhea Agustin", .MobileNo = "09175550140",
            .PackageName = "Family / Barkada", .PaxCount = 5, .StartAt = New DateTime(2026, 12, 12, 14, 15, 0),
            .EndAt = New DateTime(2026, 12, 12, 14, 55, 0), .Status = AppointmentStatus.Pending, .Notes = notes}
        d.Lines.Add(New AddonLine With {.AddonId = 2, .Name = "Additional 10 minutes", .Qty = 1})
        d.Lines.Add(New AddonLine With {.AddonId = 4, .Name = "Additional pax", .Qty = 2})
        Dim p As New StudioProfile With {.StudioName = "Harbor Light Photo Studio", .Address = "Rizal St., Aparri, Cagayan",
                                         .ContactNo = "0917 555 0100", .Email = "hello@harborlight.example", .TermsText = terms}
        Return FrontDeskService.BuildSlip(d, p, Nothing, New DateTime(2026, 12, 2, 9, 0, 0))
    End Function

    ''' <summary>Exactly <paramref name="length"/> characters in <paramref name="lines"/> lines of ordinary words.</summary>
    Private Shared Function LongTerms(lines As Integer, length As Integer) As String
        Const words As String = "Sessions start on time and the studio keeps every booked slot for the client who reserved it in advance. "
        Dim perLine = (length - (lines - 1) * NL.Length) \ lines
        Dim list As New List(Of String)
        For i = 1 To lines
            Dim prefix = $"{i}. "
            Dim body = String.Concat(Enumerable.Repeat(words, 1 + perLine \ words.Length))
            list.Add((prefix & body).Substring(0, perLine).TrimEnd() & ".")
        Next
        Dim text = String.Join(NL, list)
        ' Trim or top up the last line to the exact length.
        If text.Length > length Then Return text.Substring(0, length - 1) & "."
        Return text & New String("x"c, length - text.Length)
    End Function

    ' ---------------------------------------------------------------- the standard text
    <TestMethod>
    Public Sub Standard_CoversTheClientsPoints_AndTheOldReminders()
        Dim s = StudioTerms.Standard
        For Each point In {"10 minutes", "late arrival shortens", "at least 1 day ahead", "reference code", "No refunds for no-shows",
                           "for marketing unless you tell us not to", "kept for 30 days"}
            StringAssert.Contains(s, point)
        Next
        Assert.AreEqual(6, StudioTerms.LineCount(s))
        Assert.IsTrue(s.Length <= StudioTerms.MaxLength)
    End Sub

    <TestMethod>
    Public Sub Normalize_BlankOrStandardIsNull_OwnTextIsTidied()
        Assert.IsNull(StudioTerms.Normalize(Nothing))
        Assert.IsNull(StudioTerms.Normalize("   " & NL & "  "))
        Assert.IsNull(StudioTerms.Normalize(StudioTerms.Standard))
        Assert.IsNull(StudioTerms.Normalize(NL & StudioTerms.Standard.Replace(NL, vbLf & "  ") & "  " & NL), "Spacing and line endings don't matter")
        Assert.AreEqual("1. Be on time." & NL & NL & "2. Smile.", StudioTerms.Normalize(NL & "  1. Be on time.  " & vbLf & vbLf & "2. Smile." & NL))
        Assert.AreEqual(StudioTerms.Standard, StudioTerms.Effective(Nothing))
        Assert.AreEqual("Own text.", StudioTerms.Effective(" Own text. "))
    End Sub

    ' ---------------------------------------------------------------- saving (StudioService)
    <TestMethod>
    Public Sub Save_OwnerOnly_StoresNullForTheStandardText_AndAudits()
        Dim repo As New FakeStudioSettingsRepository()
        Dim svc As New StudioService(repo)
        Assert.IsFalse(svc.SaveProfile(Sessions.Staff, Profile("1. Staff can't change this.")).Ok)
        Assert.AreEqual(0, repo.Audits.Count)

        Assert.IsTrue(svc.SaveProfile(Sessions.Owner, Profile("  1. Pay the downpayment first.  " & NL & "2. Be on time.")).Ok)
        Assert.AreEqual("1. Pay the downpayment first." & NL & "2. Be on time.", repo.Profile.TermsText)
        StringAssert.Contains(repo.Audits.Last().Details, "own terms")
        Assert.AreEqual(AuditActions.StudioUpdated, repo.Audits.Last().Action)

        Assert.IsTrue(svc.SaveProfile(Sessions.Owner, Profile(StudioTerms.Standard)).Ok, "Use the standard text")
        Assert.IsNull(repo.Profile.TermsText)
        StringAssert.Contains(repo.Audits.Last().Details, "standard terms")

        Assert.IsTrue(svc.SaveProfile(Sessions.Owner, Profile("   ")).Ok)
        Assert.IsNull(repo.Profile.TermsText, "An empty box goes back to the standard text")
    End Sub

    <TestMethod>
    Public Sub Save_RefusesTooLongOrTooManyLines()
        Dim svc As New StudioService(New FakeStudioSettingsRepository())
        Dim longest = LongTerms(StudioTerms.MaxLines, StudioTerms.MaxLength)
        Assert.AreEqual(StudioTerms.MaxLength, longest.Length)
        Assert.IsTrue(svc.SaveProfile(Sessions.Owner, Profile(longest)).Ok)
        Dim tooLong = svc.SaveProfile(Sessions.Owner, Profile(longest & "y"))
        Assert.IsFalse(tooLong.Ok)
        Assert.AreEqual("terms", tooLong.Field)
        StringAssert.Contains(tooLong.Message, "1,500")
        Dim manyLines = String.Join(NL, Enumerable.Range(1, StudioTerms.MaxLines + 1).Select(Function(i) $"{i}. Short point."))
        Assert.AreEqual("terms", svc.SaveProfile(Sessions.Owner, Profile(manyLines)).Field)
    End Sub

    <TestMethod>
    Public Sub Setup_LeavesTheTermsNull()
        Dim repo As New FakeSetupRepository()
        Dim r = New SetupService(repo).Complete(New SetupInput With {
            .Profile = New StudioProfile With {.StudioName = "Harbor Light", .RefPrefix = "LS", .TermsText = "ignored"}, .Hours = BusinessHour.Defaults(),
            .OwnerFullName = "Studio Owner", .OwnerUsername = "owner", .OwnerPassword = "lensync26", .OwnerPasswordConfirm = "lensync26"})
        Assert.IsTrue(r.Ok, r.Message)
        Assert.IsNull(repo.SavedProfile.TermsText)
    End Sub

    ' ---------------------------------------------------------------- the slip
    <TestMethod>
    Public Sub BuildSlip_PrintsTheStandardOrTheOwnersTerms()
        Assert.AreEqual(StudioTerms.Standard, Slip(Nothing).TermsText)
        Assert.AreEqual("1. Own rule.", Slip(" 1. Own rule. ").TermsText)
    End Sub

    <TestMethod>
    Public Sub Slip_WithTheLongestTerms_StaysOneA5Page()
        Dim savePath = Environment.GetEnvironmentVariable("LENSYNC_SLIP_PREVIEW")
        ' The longest text in the most lines; in 11 lines (each just too long for one printed line, so every one
        ' wraps: the most printed lines 1,500 characters can take); one long paragraph; and the standard text.
        For Each terms In {LongTerms(StudioTerms.MaxLines, StudioTerms.MaxLength), LongTerms(11, StudioTerms.MaxLength),
                           LongTerms(1, StudioTerms.MaxLength), Nothing}
            Assert.IsTrue(StudioService.ValidateTerms(terms).Ok)
            Dim s = Slip(terms, "Bring two outfits." & NL & "Pet: one small dog.")
            Using bmp = SlipReport.RenderPreview(s, 96)
                If Not String.IsNullOrWhiteSpace(savePath) Then
                    bmp.Save(IO.Path.ChangeExtension(savePath, $".terms{StudioTerms.LineCount(terms)}.png"), Drawing.Imaging.ImageFormat.Png)
                End If
                Assert.AreEqual(559, bmp.Width, 4)
                Assert.AreEqual(794, bmp.Height, 4)
            End Using
            Assert.AreEqual(1, SlipReport.PageCount(s), $"Printed: terms of {If(terms, "").Length} characters in {StudioTerms.LineCount(terms)} lines spill onto a second page.")
            Dim pdf = Text.Encoding.ASCII.GetString(SlipReport.RenderPdf(s))
            Assert.AreEqual(1, Text.RegularExpressions.Regex.Matches(pdf, "/Type\s*/Page(?!s)").Count, "PDF: the slip spills onto a second page.")
        Next
    End Sub

    ' ---------------------------------------------------------------- database
    <TestMethod>
    Public Sub Schema_AndUpgrade_HaveTermsText()
        StringAssert.Contains(SqlScripts.ReadResource(SqlScripts.SchemaResource), "terms_text      TEXT")
        Assert.IsTrue(SqlScripts.UpgradeColumns.Any(Function(c) c.Table = "studio_profile" AndAlso c.Column = "terms_text" AndAlso c.Definition.StartsWith("TEXT NULL")))
    End Sub

End Class
