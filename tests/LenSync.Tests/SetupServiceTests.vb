Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.VisualStudio.TestTools.UnitTesting

<TestClass>
Public Class SetupServiceTests

    Private Shared Function ValidInput() As SetupInput
        Return New SetupInput With {
            .Profile = New StudioProfile With {.StudioName = "  Harbor Light Photo Studio ", .Address = "Centro 14, Aparri, Cagayan", .ContactNo = "0917 555 0142", .Email = "hello@harborlight.example", .RefPrefix = "LS"},
            .Hours = BusinessHour.Defaults(),
            .OwnerFullName = "Carmela Villanueva",
            .OwnerUsername = "Carmela",
            .OwnerPassword = "lensync26",
            .OwnerPasswordConfirm = "lensync26"
        }
    End Function

    <TestMethod>
    Public Sub Complete_Valid_SavesOwnerAndProfile()
        Dim repo As New FakeSetupRepository()
        Dim r = New SetupService(repo).Complete(ValidInput())
        Assert.IsTrue(r.Ok, r.Message)
        Assert.AreEqual(1, repo.Calls)
        Assert.AreEqual("Harbor Light Photo Studio", repo.SavedProfile.StudioName)
        Assert.AreEqual("carmela", repo.SavedOwner.Username)
        Assert.AreEqual(UserRole.Owner, repo.SavedOwner.Role)
        Assert.IsFalse(repo.SavedOwner.MustChangePassword)
        Assert.IsTrue(PasswordHasher.Verify("lensync26", repo.SavedOwner.PasswordHash))
        Assert.AreNotEqual("lensync26", repo.SavedOwner.PasswordHash)
        Assert.AreEqual(7, repo.SavedHours.Count)
        Assert.IsTrue(r.Value.IsOwner)
    End Sub

    <TestMethod>
    Public Sub Complete_WhenOwnerExists_Refuses()
        Dim repo As New FakeSetupRepository With {.OwnerExists = True}
        Dim r = New SetupService(repo).Complete(ValidInput())
        Assert.IsFalse(r.Ok)
        Assert.AreEqual(0, repo.Calls)
    End Sub

    <TestMethod>
    Public Sub Complete_InvalidStep_NothingSaved()
        Dim repo As New FakeSetupRepository()
        Dim input = ValidInput()
        input.OwnerPasswordConfirm = "different1"
        Dim r = New SetupService(repo).Complete(input)
        Assert.IsFalse(r.Ok)
        Assert.AreEqual("confirm", r.Field)
        Assert.AreEqual(0, repo.Calls)
    End Sub

    <TestMethod>
    Public Sub ValidateProfile_Fields()
        Assert.AreEqual("studioName", SetupService.ValidateProfile(New StudioProfile With {.StudioName = " ", .RefPrefix = "LS"}).Field)
        Assert.AreEqual("refPrefix", SetupService.ValidateProfile(New StudioProfile With {.StudioName = "X", .RefPrefix = "L1"}).Field)
        Assert.AreEqual("email", SetupService.ValidateProfile(New StudioProfile With {.StudioName = "X", .RefPrefix = "LS", .Email = "nope"}).Field)
        Assert.AreEqual("contactNo", SetupService.ValidateProfile(New StudioProfile With {.StudioName = "X", .RefPrefix = "LS", .ContactNo = "call me"}).Field)
        Assert.IsTrue(SetupService.ValidateProfile(New StudioProfile With {.StudioName = "X", .RefPrefix = "LS"}).Ok, "Address, contact and email are optional.")
    End Sub

    <TestMethod>
    Public Sub ValidateHours_ClosingBeforeOpening_NamesTheDay()
        Dim hours = BusinessHour.Defaults()
        hours(2).OpensAt = New TimeSpan(18, 0, 0)
        hours(2).ClosesAt = New TimeSpan(9, 0, 0)
        Dim r = SetupService.ValidateHours(hours)
        Assert.IsFalse(r.Ok)
        Assert.AreEqual("3", r.Field)
        StringAssert.StartsWith(r.Message, "Wednesday")
    End Sub

    <TestMethod>
    Public Sub ValidateHours_ClosedDayIgnoresTimes_ButOneDayMustBeOpen()
        Dim hours = BusinessHour.Defaults()
        hours(0).OpensAt = New TimeSpan(20, 0, 0)   ' Monday is closed, so its times don't matter
        Assert.IsTrue(SetupService.ValidateHours(hours).Ok)
        For Each h In hours
            h.IsClosed = True
        Next
        Assert.IsFalse(SetupService.ValidateHours(hours).Ok)
    End Sub

    <TestMethod>
    Public Sub ValidateHours_NeedsSevenDistinctDays()
        Dim hours = BusinessHour.Defaults()
        hours.RemoveAt(6)
        Assert.IsFalse(SetupService.ValidateHours(hours).Ok)
        hours.Add(New BusinessHour(1, New TimeSpan(9, 0, 0), New TimeSpan(17, 0, 0), False))
        Assert.IsFalse(SetupService.ValidateHours(hours).Ok)
    End Sub

    <TestMethod>
    Public Sub ValidateOwner_Fields()
        Assert.AreEqual("fullName", SetupService.ValidateOwner("", "carmela", "lensync26", "lensync26").Field)
        Assert.AreEqual("username", SetupService.ValidateOwner("C V", "c", "lensync26", "lensync26").Field)
        Assert.AreEqual("password", SetupService.ValidateOwner("C V", "carmela", "lensync", "lensync").Field)
        Assert.AreEqual("confirm", SetupService.ValidateOwner("C V", "carmela", "lensync26", "lensync27").Field)
        Assert.IsTrue(SetupService.ValidateOwner("C V", "carmela", "lensync26", "lensync26").Ok)
    End Sub

End Class
