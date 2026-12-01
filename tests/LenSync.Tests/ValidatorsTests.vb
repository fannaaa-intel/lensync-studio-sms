Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports Microsoft.VisualStudio.TestTools.UnitTesting

<TestClass>
Public Class ValidatorsTests

    <TestMethod>
    <DataRow("09175550140", "09175550140")>
    <DataRow("0917 555 0140", "09175550140")>
    <DataRow("0917-555-0140", "09175550140")>
    <DataRow("+63 917 555 0140", "09175550140")>
    <DataRow("+639175550140", "09175550140")>
    <DataRow("639175550140", "09175550140")>
    <DataRow("9175550140", "09175550140")>
    <DataRow("(0917) 555 0140", "09175550140")>
    Public Sub NormalizeMobile_AcceptsPhilippineFormats(input As String, expected As String)
        Assert.AreEqual(expected, Validators.NormalizeMobile(input))
    End Sub

    <TestMethod>
    <DataRow("")>
    <DataRow("   ")>
    <DataRow("0917555014")>
    <DataRow("091755501400")>
    <DataRow("08175550140")>
    <DataRow("+1 917 555 0140")>
    <DataRow("0917a550140")>
    <DataRow("(02) 8555 0140")>
    Public Sub NormalizeMobile_RejectsOthers(input As String)
        Assert.IsNull(Validators.NormalizeMobile(input))
    End Sub

    <TestMethod>
    Public Sub NormalizeMobile_Null_ReturnsNull()
        Assert.IsNull(Validators.NormalizeMobile(Nothing))
    End Sub

    <TestMethod>
    Public Sub FormatMobile_GroupsDigits()
        Assert.AreEqual("0917 555 0140", Validators.FormatMobile("09175550140"))
    End Sub

    <TestMethod>
    <DataRow("hello@harborlight.example", True)>
    <DataRow("a.b+c@studio.ph", True)>
    <DataRow("no-at-sign.com", False)>
    <DataRow("two@@signs.com", False)>
    <DataRow("space in@mail.com", False)>
    <DataRow("x@y", False)>
    <DataRow("", False)>
    Public Sub IsValidEmail(input As String, expected As Boolean)
        Assert.AreEqual(expected, Validators.IsValidEmail(input))
    End Sub

    <TestMethod>
    <DataRow("carmela", Nothing)>
    <DataRow("Carmela.V", Nothing)>
    <DataRow("staff_01", Nothing)>
    <DataRow("ab", "Use at least 3 characters.")>
    <DataRow("", "Enter a username.")>
    <DataRow("has space", "Use letters, numbers, dots or underscores only.")>
    <DataRow("ñame", "Use letters, numbers, dots or underscores only.")>
    Public Sub CheckUsername(input As String, expected As String)
        Assert.AreEqual(expected, Validators.CheckUsername(input))
    End Sub

    <TestMethod>
    Public Sub NormalizeUsername_TrimsAndLowers()
        Assert.AreEqual("carmela", Validators.NormalizeUsername("  Carmela "))
    End Sub

    <TestMethod>
    <DataRow("lensync26", Nothing)>
    <DataRow("Pass word 1", Nothing)>
    <DataRow("short1", "Use at least 8 characters.")>
    <DataRow("onlyletters", "Add at least one number.")>
    <DataRow("12345678", "Add at least one letter.")>
    <DataRow("", "Enter a password.")>
    Public Sub CheckPassword(input As String, expected As String)
        Assert.AreEqual(expected, Validators.CheckPassword(input))
    End Sub

    <TestMethod>
    Public Sub CheckPassword_RejectsOver72Bytes()
        Assert.AreEqual("That password is too long.", Validators.CheckPassword(New String("a"c, 72) & "1"))
    End Sub

    <TestMethod>
    <DataRow("LS", True)>
    <DataRow("HLPS", True)>
    <DataRow("ls", False)>
    <DataRow("LS1", False)>
    <DataRow("ABCDE", False)>
    <DataRow("", False)>
    Public Sub IsValidRefPrefix(input As String, expected As Boolean)
        Assert.AreEqual(expected, Validators.IsValidRefPrefix(input))
    End Sub

    <TestMethod>
    <DataRow("lensync_sms_db", True)>
    <DataRow("LenSync2", True)>
    <DataRow("lensync-db", False)>
    <DataRow("db`; DROP", False)>
    <DataRow("", False)>
    Public Sub IsValidDatabaseName(input As String, expected As Boolean)
        Assert.AreEqual(expected, Validators.IsValidDatabaseName(input))
    End Sub

    <TestMethod>
    Public Sub IsoWeekday_MondayIsOne_SundayIsSeven()
        Assert.AreEqual(1, BusinessHour.IsoWeekday(New DateTime(2026, 11, 30)))   ' Monday
        Assert.AreEqual(7, BusinessHour.IsoWeekday(New DateTime(2026, 12, 6)))    ' Sunday
        Assert.AreEqual("Monday", BusinessHour.WeekdayName(1))
        Assert.AreEqual("Sunday", BusinessHour.WeekdayName(7))
    End Sub

    <TestMethod>
    Public Sub DefaultHours_MondayClosed_WeekendsLater()
        Dim h = BusinessHour.Defaults()
        Assert.AreEqual(7, h.Count)
        Assert.IsTrue(h(0).IsClosed)
        Assert.AreEqual(New TimeSpan(18, 0, 0), h(1).ClosesAt)
        Assert.AreEqual(New TimeSpan(19, 0, 0), h(6).ClosesAt)
    End Sub

    <TestMethod>
    Public Sub SessionUser_Initials()
        Assert.AreEqual("CV", New SessionUser(1, "Carmela Villanueva", "carmela", UserRole.Owner, False).Initials)
        Assert.AreEqual("N", New SessionUser(2, "Nico", "nico", UserRole.Staff, False).Initials)
        Assert.AreEqual("JC", New SessionUser(3, "Juan Dela Cruz", "juan", UserRole.Staff, False).Initials)
    End Sub

End Class
