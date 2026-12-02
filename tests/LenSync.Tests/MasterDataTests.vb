Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.VisualStudio.TestTools.UnitTesting

Friend Module Sessions
    Public ReadOnly Owner As New SessionUser(1, "Studio Owner", "owner", UserRole.Owner, False)
    Public ReadOnly Staff As New SessionUser(2, "Front Desk", "staff", UserRole.Staff, False)
End Module

<TestClass>
Public Class PermissionTests

    <TestMethod>
    Public Sub Owner_MayDoEverything()
        For Each p In [Enum].GetValues(GetType(Permission)).Cast(Of Permission)()
            Assert.IsTrue(Permissions.Allows(Sessions.Owner, p), p.ToString())
        Next
    End Sub

    <TestMethod>
    Public Sub Staff_MayOnlyEditClientsAndRunAppointments()
        For Each p In [Enum].GetValues(GetType(Permission)).Cast(Of Permission)()
            Dim expected = p = Permission.EditClients OrElse p = Permission.ManageAppointments
            Assert.AreEqual(expected, Permissions.Allows(Sessions.Staff, p), p.ToString())
        Next
    End Sub

    <TestMethod>
    Public Sub NoSession_MayDoNothing()
        Assert.IsFalse(Permissions.Allows(Nothing, Permission.EditClients))
        Assert.AreEqual("Sign in first.", Permissions.Check(Nothing, Permission.EditClients).Message)
    End Sub

    <TestMethod>
    Public Sub Check_SaysWhoMay()
        StringAssert.Contains(Permissions.Check(Sessions.Staff, Permission.ArchiveClients).Message, "Only the Owner")
    End Sub

End Class

<TestClass>
Public Class MoneyParsingTests

    <TestMethod>
    <DataRow("800", "800")>
    <DataRow("1,200.50", "1200.50")>
    <DataRow("₱ 450", "450")>
    <DataRow("0", "0")>
    <DataRow(" 75.5 ", "75.5")>
    Public Sub TryParseMoney_Accepts(input As String, expected As String)
        Dim v As Decimal
        Assert.IsTrue(Validators.TryParseMoney(input, v))
        Assert.AreEqual(Decimal.Parse(expected, Globalization.CultureInfo.InvariantCulture), v)
    End Sub

    <TestMethod>
    <DataRow("")>
    <DataRow("-5")>
    <DataRow("12.345")>
    <DataRow("abc")>
    Public Sub TryParseMoney_Rejects(input As String)
        Dim v As Decimal
        Assert.IsFalse(Validators.TryParseMoney(input, v))
    End Sub

    <TestMethod>
    Public Sub TryParseWhole_RejectsSignsAndDecimals()
        Dim v As Integer
        Assert.IsTrue(Validators.TryParseWhole("30", v))
        Assert.AreEqual(30, v)
        Assert.IsFalse(Validators.TryParseWhole("-3", v))
        Assert.IsFalse(Validators.TryParseWhole("2.5", v))
        Assert.IsFalse(Validators.TryParseWhole("", v))
    End Sub

    <TestMethod>
    Public Sub FormatMoney_Peso()
        Assert.AreEqual("₱1,200.00", Validators.FormatMoney(1200D))
    End Sub

End Class

<TestClass>
Public Class ClientServiceTests

    Private _repo As FakeClientRepository
    Private _svc As ClientService

    <TestInitialize>
    Public Sub Setup()
        _repo = New FakeClientRepository()
        _svc = New ClientService(_repo, New FixedClock(New DateTime(2026, 12, 1, 10, 0, 0)))
    End Sub

    Private Shared Function Input(name As String, mobile As String, Optional id As Integer? = Nothing) As ClientInput
        Return New ClientInput With {.ClientId = id, .FullName = name, .Mobile = mobile, .Email = " ", .SocialHandle = "", .Notes = Nothing}
    End Function

    <TestMethod>
    Public Sub Save_New_NormalizesMobile_CleansBlanks_Audits()
        Dim r = _svc.Save(Sessions.Staff, Input("  Rhea Agustin ", "+63 917 555 0140"))
        Assert.IsTrue(r.Ok, r.Message)
        Dim c = _repo.Clients.Single()
        Assert.AreEqual("Rhea Agustin", c.FullName)
        Assert.AreEqual("09175550140", c.MobileNo)
        Assert.IsNull(c.Email)
        Assert.IsNull(c.SocialHandle)
        Assert.AreEqual(AuditActions.ClientCreated, _repo.Audits.Single().Action)
        Assert.AreEqual(c.ClientId, _repo.Audits.Single().EntityId)
        Assert.AreEqual(Sessions.Staff.UserId, _repo.Audits.Single().UserId)
    End Sub

    <TestMethod>
    Public Sub Save_DuplicateMobile_IsReported_UntilConfirmed()
        Assert.IsTrue(_svc.Save(Sessions.Staff, Input("Rhea Agustin", "09175550140")).Ok)
        Dim r = _svc.Save(Sessions.Staff, Input("Rhea A.", "0917 555 0140"))
        Assert.IsFalse(r.Ok)
        Assert.AreEqual(ClientService.DuplicateField, r.Field)
        StringAssert.Contains(r.Message, "Rhea Agustin")
        Assert.AreEqual(1, _repo.Clients.Count)
        Assert.IsTrue(_svc.Save(Sessions.Staff, Input("Rhea's sister", "0917 555 0140"), allowDuplicateMobile:=True).Ok)
        Assert.AreEqual(2, _repo.Clients.Count)
    End Sub

    <TestMethod>
    Public Sub Save_Edit_OwnMobileIsNotADuplicate()
        Dim id = _svc.Save(Sessions.Staff, Input("Rhea Agustin", "09175550140")).Value
        Dim r = _svc.Save(Sessions.Staff, Input("Rhea M. Agustin", "09175550140", id))
        Assert.IsTrue(r.Ok, r.Message)
        Assert.AreEqual("Rhea M. Agustin", _repo.GetById(id).FullName)
        Assert.AreEqual(AuditActions.ClientUpdated, _repo.Audits.Last().Action)
    End Sub

    <TestMethod>
    Public Sub FindDuplicate_WorksWhileTyping()
        _svc.Save(Sessions.Staff, Input("Rhea Agustin", "09175550140"))
        Assert.IsNull(_svc.FindDuplicate("0917 555", Nothing), "Incomplete numbers never match.")
        Assert.AreEqual("Rhea Agustin", _svc.FindDuplicate("0917-555-0140", Nothing).FullName)
        Assert.IsNull(_svc.FindDuplicate("09175550140", 1), "The client being edited is excluded.")
    End Sub

    <TestMethod>
    Public Sub Validate_Fields()
        Assert.AreEqual("fullName", ClientService.Validate(Input("", "09175550140")).Field)
        Assert.AreEqual("mobile", ClientService.Validate(Input("A", "")).Field)
        Assert.AreEqual("mobile", ClientService.Validate(Input("A", "12345")).Field)
        Dim bad = Input("A", "09175550140")
        bad.Email = "nope"
        Assert.AreEqual("email", ClientService.Validate(bad).Field)
        bad.Email = Nothing
        bad.Notes = New String("x"c, 2001)
        Assert.AreEqual("notes", ClientService.Validate(bad).Field)
    End Sub

    <TestMethod>
    Public Sub Archive_OwnerOnly_AndNeverDeletes()
        Dim id = _svc.Save(Sessions.Staff, Input("Rhea Agustin", "09175550140")).Value
        Dim denied = _svc.SetArchived(Sessions.Staff, id, True)
        Assert.IsFalse(denied.Ok)
        Assert.IsFalse(_repo.GetById(id).IsArchived)

        Assert.IsTrue(_svc.SetArchived(Sessions.Owner, id, True).Ok)
        Assert.IsTrue(_repo.GetById(id).IsArchived)
        Assert.AreEqual(1, _repo.Clients.Count, "Archiving keeps the row.")
        Assert.AreEqual(0, _svc.Search("", False).Count)
        Assert.AreEqual(1, _svc.Search("", True).Count)
        Assert.AreEqual(AuditActions.ClientArchived, _repo.Audits.Last().Action)

        Assert.IsTrue(_svc.SetArchived(Sessions.Owner, id, False).Ok)
        Assert.AreEqual(AuditActions.ClientRestored, _repo.Audits.Last().Action)
    End Sub

    <TestMethod>
    Public Sub Save_NoSession_Refused()
        Assert.IsFalse(_svc.Save(Nothing, Input("A", "09175550140")).Ok)
        Assert.AreEqual(0, _repo.Clients.Count)
    End Sub

End Class

<TestClass>
Public Class CatalogServiceTests

    Private _repo As FakeCatalogRepository
    Private _svc As CatalogService

    <TestInitialize>
    Public Sub Setup()
        _repo = New FakeCatalogRepository()
        _svc = New CatalogService(_repo)
    End Sub

    Private Shared Function Family() As Package
        Return New Package With {.Name = "Family / Barkada", .Category = "Family", .BasePrice = 800D, .DurationMin = 30, .PaxIncluded = 4, .PaxMax = 6, .BackdropsIncluded = 1}
    End Function

    <TestMethod>
    Public Sub Packages_StaffCanView_ButNotChange()
        Assert.IsTrue(_svc.SavePackage(Sessions.Owner, Family()).Ok)
        Assert.AreEqual(1, _svc.ListPackages(False).Count)
        Dim r = _svc.SavePackage(Sessions.Staff, New Package With {.Name = "Promo", .Category = "Promo", .DurationMin = 10})
        Assert.IsFalse(r.Ok)
        StringAssert.Contains(r.Message, "Only the Owner")
        Assert.IsFalse(_svc.SetPackageActive(Sessions.Staff, 1, False).Ok)
        Assert.IsTrue(_repo.Packages(0).IsActive)
    End Sub

    <TestMethod>
    Public Sub Package_Rules()
        Dim p = Family()
        p.DurationMin = 27
        Assert.AreEqual("duration", CatalogService.ValidatePackage(p).Field)
        p = Family() : p.DurationMin = 0
        Assert.AreEqual("duration", CatalogService.ValidatePackage(p).Field)
        p = Family() : p.PaxMax = 3
        Assert.AreEqual("paxMax", CatalogService.ValidatePackage(p).Field)
        p = Family() : p.Category = "Wedding"
        Assert.AreEqual("category", CatalogService.ValidatePackage(p).Field)
        p = Family() : p.BasePrice = -1D
        Assert.AreEqual("price", CatalogService.ValidatePackage(p).Field)
        p = Family() : p.Name = " "
        Assert.AreEqual("name", CatalogService.ValidatePackage(p).Field)
        Assert.IsTrue(CatalogService.ValidatePackage(Family()).Ok)
    End Sub

    <TestMethod>
    Public Sub Package_DuplicateName_Refused()
        _svc.SavePackage(Sessions.Owner, Family())
        Dim r = _svc.SavePackage(Sessions.Owner, Family())
        Assert.AreEqual("name", r.Field)
        Assert.AreEqual(1, _repo.Packages.Count)
    End Sub

    <TestMethod>
    Public Sub Package_PaxMaxEqualToIncluded_StoredAsBlank()
        Dim p = Family()
        p.PaxMax = 4
        _svc.SavePackage(Sessions.Owner, p)
        Assert.IsNull(_repo.Packages(0).PaxMax)
        Assert.AreEqual("4", _repo.Packages(0).PaxText)
    End Sub

    <TestMethod>
    Public Sub Package_Deactivate_KeepsRow_Audits()
        _svc.SavePackage(Sessions.Owner, Family())
        Assert.IsTrue(_svc.SetPackageActive(Sessions.Owner, 1, False).Ok)
        Assert.AreEqual(1, _repo.Packages.Count)
        Assert.AreEqual(0, _svc.ListPackages(False).Count)
        Assert.AreEqual(1, _svc.ListPackages(True).Count)
        Assert.AreEqual(AuditActions.PackageDeactivated, _repo.Audits.Last().Action)
    End Sub

    <TestMethod>
    Public Sub Addon_Rules_AndSave()
        Dim a As New Addon With {.Name = "Additional 10 minutes", .UnitLabel = "block", .Price = 100D, .ExtraMin = 10}
        Assert.IsTrue(_svc.SaveAddon(Sessions.Owner, a).Ok)
        Assert.AreEqual("extraMin", CatalogService.ValidateAddon(New Addon With {.Name = "X", .UnitLabel = "each", .ExtraMin = 7}).Field)
        Assert.AreEqual("unit", CatalogService.ValidateAddon(New Addon With {.Name = "X", .UnitLabel = " "}).Field)
        Assert.IsFalse(_svc.SaveAddon(Sessions.Staff, New Addon With {.Name = "Y", .UnitLabel = "each"}).Ok)
        Assert.AreEqual(AuditActions.AddonCreated, _repo.Audits.Single().Action)
    End Sub

End Class

<TestClass>
Public Class StudioServiceTests

    Private _repo As FakeStudioSettingsRepository
    Private _svc As StudioService

    <TestInitialize>
    Public Sub Setup()
        _repo = New FakeStudioSettingsRepository()
        _svc = New StudioService(_repo, New FixedClock(New DateTime(2026, 12, 1, 10, 0, 0)))
    End Sub

    <TestMethod>
    Public Sub Profile_OwnerOnly_AndChoicesChecked()
        Dim p As New StudioProfile With {.StudioName = "Harbor Light", .RefPrefix = "HL", .SlotStepMin = 10, .BufferMin = 5, .IdleLockMin = 15}
        Assert.IsFalse(_svc.SaveProfile(Sessions.Staff, p).Ok)
        Assert.IsTrue(_svc.SaveProfile(Sessions.Owner, p).Ok)
        Assert.AreEqual("HL", _repo.Profile.RefPrefix)
        p.SlotStepMin = 7
        Assert.AreEqual("slotStep", _svc.SaveProfile(Sessions.Owner, p).Field)
        p.SlotStepMin = 5 : p.BufferMin = 3
        Assert.AreEqual("buffer", _svc.SaveProfile(Sessions.Owner, p).Field)
    End Sub

    <TestMethod>
    Public Sub ClosedDates_NoPast_NoDuplicates_OwnerOnly()
        Assert.AreEqual("date", _svc.AddClosedDate(Sessions.Owner, New DateTime(2026, 11, 30), "Past").Field)
        Assert.IsFalse(_svc.AddClosedDate(Sessions.Staff, New DateTime(2026, 12, 25), "Christmas Day").Ok)
        Assert.IsTrue(_svc.AddClosedDate(Sessions.Owner, New DateTime(2026, 12, 25), "Christmas Day").Ok)
        Assert.AreEqual("date", _svc.AddClosedDate(Sessions.Owner, New DateTime(2026, 12, 25), "Again").Field)
        Assert.AreEqual(1, _svc.ListClosedDates(False).Count)
        Assert.IsTrue(_svc.AddClosedDate(Sessions.Owner, New DateTime(2026, 12, 1), Nothing).Ok, "Today can be closed.")
        Assert.IsTrue(_svc.RemoveClosedDate(Sessions.Owner, New DateTime(2026, 12, 25)).Ok)
        Assert.AreEqual(1, _svc.ListClosedDates(False).Count)
    End Sub

    <TestMethod>
    Public Sub Hours_UseSetupRules()
        Dim hours = BusinessHour.Defaults()
        hours(3).ClosesAt = hours(3).OpensAt
        Assert.AreEqual("4", _svc.SaveHours(Sessions.Owner, hours).Field)
        Assert.IsFalse(_svc.SaveHours(Sessions.Staff, BusinessHour.Defaults()).Ok)
        Assert.IsTrue(_svc.SaveHours(Sessions.Owner, BusinessHour.Defaults()).Ok)
        StringAssert.Contains(_repo.Audits.Last().Details, "Mon closed")
    End Sub

    <TestMethod>
    Public Sub GetHours_FillsMissingDays()
        _repo.Hours = BusinessHour.Defaults().Take(5).ToList()
        Assert.AreEqual(7, _svc.GetHours().Count)
    End Sub

    <TestMethod>
    Public Sub Logo_SizeLimit()
        Assert.AreEqual("logo", _svc.SaveLogo(Sessions.Owner, New Byte(StudioService.MaxLogoBytes) {}).Field)
        Assert.IsTrue(_svc.SaveLogo(Sessions.Owner, New Byte(99) {}).Ok)
        Assert.IsTrue(_svc.SaveLogo(Sessions.Owner, Nothing).Ok)
        Assert.IsNull(_repo.Logo)
    End Sub

    <TestMethod>
    Public Sub Photographers_AddRenameDeactivate()
        Assert.AreEqual("fullName", _svc.SavePhotographer(Sessions.Owner, New Photographer With {.FullName = " "}).Field)
        Assert.IsFalse(_svc.SavePhotographer(Sessions.Staff, New Photographer With {.FullName = "Nico"}).Ok)
        Dim id = _svc.SavePhotographer(Sessions.Owner, New Photographer With {.FullName = "Nico"}).Value
        Assert.IsTrue(_svc.SavePhotographer(Sessions.Owner, New Photographer With {.PhotographerId = id, .FullName = "Nico Reyes", .IsActive = True}).Ok)
        Assert.IsTrue(_svc.SetPhotographerActive(Sessions.Owner, id, False).Ok)
        Assert.AreEqual(0, _svc.ListPhotographers(False).Count)
        Assert.AreEqual("Nico Reyes", _svc.ListPhotographers(True).Single().FullName)
    End Sub

End Class
