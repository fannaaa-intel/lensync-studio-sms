Option Strict On
Option Explicit On
Option Infer On

Imports System.IO
Imports System.Text.RegularExpressions
Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>In-memory password_resets.</summary>
Friend NotInheritable Class FakeResetRepository
    Implements IPasswordResetRepository

    Public ReadOnly Rows As New List(Of PasswordResetCode)
    Public ReadOnly Audits As New List(Of AuditEntry)
    Private ReadOnly _users As FakeUserRepository

    Public Sub New(users As FakeUserRepository)
        _users = users
    End Sub

    Public Function RequestTimes(userId As Integer, since As DateTime) As List(Of DateTime) Implements IPasswordResetRepository.RequestTimes
        Return Rows.Where(Function(r) r.UserId = userId AndAlso r.CreatedAt >= since).Select(Function(r) r.CreatedAt).OrderByDescending(Function(d) d).ToList()
    End Function

    Public Function Insert(userId As Integer, codeHash As String, createdAt As DateTime, expiresAt As DateTime) As Integer Implements IPasswordResetRepository.Insert
        For Each r In Rows.Where(Function(x) x.UserId = userId AndAlso Not x.UsedAt.HasValue)
            r.UsedAt = createdAt
        Next
        Dim row As New PasswordResetCode With {.ResetId = Rows.Count + 1, .UserId = userId, .CodeHash = codeHash, .CreatedAt = createdAt, .ExpiresAt = expiresAt}
        Rows.Add(row)
        Return row.ResetId
    End Function

    Public Sub Discard(resetId As Integer) Implements IPasswordResetRepository.Discard
        Rows.RemoveAll(Function(r) r.ResetId = resetId AndAlso Not r.UsedAt.HasValue)
    End Sub

    Public Function FindActive(userId As Integer, now As DateTime) As PasswordResetCode Implements IPasswordResetRepository.FindActive
        Return Rows.Where(Function(r) r.UserId = userId AndAlso Not r.UsedAt.HasValue AndAlso r.ExpiresAt > now).
                    OrderByDescending(Function(r) r.CreatedAt).ThenByDescending(Function(r) r.ResetId).FirstOrDefault()
    End Function

    Public Sub AddAttempt(resetId As Integer) Implements IPasswordResetRepository.AddAttempt
        Rows.First(Function(r) r.ResetId = resetId).Attempts += 1
    End Sub

    Public Sub CompleteReset(userId As Integer, passwordHash As String, at As DateTime, audit As AuditEntry) Implements IPasswordResetRepository.CompleteReset
        For Each r In Rows.Where(Function(x) x.UserId = userId AndAlso Not x.UsedAt.HasValue)
            r.UsedAt = at
        Next
        Dim u = _users.FindById(userId)
        u.PasswordHash = passwordHash
        u.MustChangePassword = False
        u.FailedAttempts = 0
        u.LockedUntil = Nothing
        Audits.Add(audit)
    End Sub
End Class

''' <summary>Captures sent mail instead of talking to Gmail.</summary>
Friend NotInheritable Class FakeMailer
    Implements IMailSender

    Public ReadOnly Sent As New List(Of (ToAddress As String, Subject As String, Body As String))
    Public FailWith As String

    Public Function Send(settings As EmailSettings, toAddress As String, toName As String, subject As String, body As String) As Result Implements IMailSender.Send
        If FailWith IsNot Nothing Then Return Result.Fail(FailWith)
        Sent.Add((toAddress, subject, body))
        Return Result.Success()
    End Function

    ''' <summary>The 6-digit code in the last email ("123 456" in the body).</summary>
    Public Function LastCode() As String
        Dim m = Regex.Match(Sent.Last().Body, "\b(\d{3}) (\d{3})\b")
        Return m.Groups(1).Value & m.Groups(2).Value
    End Function
End Class

Friend NotInheritable Class FakeEmailStore
    Implements IEmailSettingsStore

    Public Settings As New EmailSettings()

    Public Function LoadEmailSettings() As EmailSettings Implements IEmailSettingsStore.LoadEmailSettings
        Return Settings.Clone()
    End Function

    Public Sub SaveEmailSettings(s As EmailSettings) Implements IEmailSettingsStore.SaveEmailSettings
        Settings = s.Clone()
    End Sub
End Class

<TestClass>
Public Class PasswordResetServiceTests

    Private _users As FakeUserRepository
    Private _resets As FakeResetRepository
    Private _store As FakeEmailStore
    Private _mailer As FakeMailer
    Private _audit As FakeAudit
    Private _clock As FixedClock
    Private _svc As PasswordResetService
    Private _maria As AppUser

    <TestInitialize>
    Public Sub Setup()
        _users = New FakeUserRepository()
        _resets = New FakeResetRepository(_users)
        _store = New FakeEmailStore()
        _store.Settings = New EmailSettings With {.SenderAddress = "studio@gmail.com", .SenderName = "Studio", .AppPassword = "abcdefghijklmnop"}
        _mailer = New FakeMailer()
        _audit = New FakeAudit()
        _clock = New FixedClock(New DateTime(2026, 12, 7, 9, 0, 0))
        _svc = New PasswordResetService(_users, _resets, _store, _mailer, _audit, _clock)
        _maria = _users.Add("maria", "OldPass123", UserRole.Owner)
        _maria.Email = "maria.santos@gmail.com"
    End Sub

    <TestMethod>
    Public Sub RequestCode_EmailsSixDigits_AndStoresOnlyAHash()
        Dim r = _svc.RequestCode("Maria", "LenSync Photo Studio")
        Assert.IsTrue(r.Ok, r.Message)
        Assert.AreEqual("ma•••@gmail.com", r.Value.MaskedEmail)
        Assert.AreEqual(1, _mailer.Sent.Count)
        Assert.AreEqual("maria.santos@gmail.com", _mailer.Sent(0).ToAddress)
        Dim code = _mailer.LastCode()
        Assert.AreEqual(6, code.Length)
        Assert.AreEqual(1, _resets.Rows.Count)
        Assert.AreNotEqual(code, _resets.Rows(0).CodeHash)
        Assert.IsTrue(PasswordHasher.Verify(code, _resets.Rows(0).CodeHash))
        Assert.AreEqual(_clock.Now.AddMinutes(10), _resets.Rows(0).ExpiresAt)
        Assert.IsFalse(_audit.Entries.Any(Function(e) If(e.Details, "").Contains(code)), "The code must never be audited.")
    End Sub

    <TestMethod>
    Public Sub UnknownUser_NoEmail_AndTurnedOff_GetTheSameMessage_AndNoMail()
        Dim noEmail = _users.Add("ana", "Pass12345")
        Dim off = _users.Add("ben", "Pass12345", active:=False)
        off.Email = "ben@gmail.com"
        For Each name In {"nobody", "ana", "ben"}
            Dim r = _svc.RequestCode(name, Nothing)
            Assert.IsFalse(r.Ok, name)
            Assert.AreEqual(PasswordResetService.CantSendMessage, r.Message, name)
        Next
        Assert.AreEqual(0, _mailer.Sent.Count)
        Assert.AreEqual(0, _resets.Rows.Count)
    End Sub

    <TestMethod>
    Public Sub NotConfigured_SendsNothing()
        _store.Settings = New EmailSettings()
        Dim r = _svc.RequestCode("maria", Nothing)
        Assert.IsFalse(r.Ok)
        StringAssert.Contains(r.Message, "aren't set up")
        Assert.AreEqual(0, _mailer.Sent.Count)
    End Sub

    <TestMethod>
    Public Sub RightCode_SetsPassword_UnlocksAccount_AndWorksOnlyOnce()
        _maria.MustChangePassword = True
        _maria.FailedAttempts = 5
        _maria.LockedUntil = _clock.Now.AddMinutes(4)
        _svc.RequestCode("maria", Nothing)
        Dim code = _mailer.LastCode()
        Dim r = _svc.ResetWithCode("maria", code.Substring(0, 3) & " " & code.Substring(3), "NewPass456", "NewPass456")
        Assert.IsTrue(r.Ok, r.Message)
        Assert.IsTrue(PasswordHasher.Verify("NewPass456", _maria.PasswordHash))
        Assert.IsFalse(_maria.MustChangePassword)
        Assert.IsNull(_maria.LockedUntil)
        Assert.AreEqual(0, _maria.FailedAttempts)
        Assert.AreEqual(AuditActions.PasswordResetByEmail, _resets.Audits.Single().Action)
        Dim again = _svc.ResetWithCode("maria", code, "Another789", "Another789")
        Assert.IsFalse(again.Ok)
        Assert.AreEqual("code", again.Field)
    End Sub

    <TestMethod>
    Public Sub ExpiredCode_IsRefused()
        _svc.RequestCode("maria", Nothing)
        Dim code = _mailer.LastCode()
        _clock.Advance(TimeSpan.FromMinutes(10.5))
        Dim r = _svc.ResetWithCode("maria", code, "NewPass456", "NewPass456")
        Assert.IsFalse(r.Ok)
        StringAssert.Contains(r.Message, "expired")
        Assert.IsTrue(PasswordHasher.Verify("OldPass123", _maria.PasswordHash))
    End Sub

    <TestMethod>
    Public Sub FiveWrongCodes_BlockTheCode_EvenForTheRightOne()
        _svc.RequestCode("maria", Nothing)
        Dim code = _mailer.LastCode()
        Dim wrong = If(code = "000000", "111111", "000000")
        For i = 1 To PasswordResetService.MaxCodeAttempts
            Dim r = _svc.ResetWithCode("maria", wrong, "NewPass456", "NewPass456")
            Assert.IsFalse(r.Ok)
            Assert.AreEqual("code", r.Field)
        Next
        StringAssert.Contains(_svc.ResetWithCode("maria", code, "NewPass456", "NewPass456").Message, "Too many wrong codes")
        Assert.IsTrue(PasswordHasher.Verify("OldPass123", _maria.PasswordHash))
        Assert.AreEqual(PasswordResetService.MaxCodeAttempts, _audit.CountOf(AuditActions.ResetCodeWrong))
    End Sub

    <TestMethod>
    Public Sub WeakPassword_IsCheckedFirst_AndDoesNotUseATry()
        _svc.RequestCode("maria", Nothing)
        Dim code = _mailer.LastCode()
        Dim r = _svc.ResetWithCode("maria", "999999", "short", "short")
        Assert.AreEqual("new", r.Field)
        Assert.AreEqual("confirm", _svc.ResetWithCode("maria", code, "NewPass456", "NewPass457").Field)
        Assert.AreEqual(0, _resets.Rows.Single().Attempts)
    End Sub

    <TestMethod>
    Public Sub NewerCode_ReplacesTheOlderOne()
        _svc.RequestCode("maria", Nothing)
        Dim first = _mailer.LastCode()
        _clock.Advance(TimeSpan.FromSeconds(61))
        Assert.IsTrue(_svc.RequestCode("maria", Nothing).Ok)
        Dim second = _mailer.LastCode()
        If first <> second Then
            Assert.IsFalse(_svc.ResetWithCode("maria", first, "NewPass456", "NewPass456").Ok, "An older code must stop working.")
        End If
        Assert.IsTrue(_svc.ResetWithCode("maria", second, "NewPass456", "NewPass456").Ok)
    End Sub

    <TestMethod>
    Public Sub OneCodePerMinute_AndFivePerHour()
        Assert.IsTrue(_svc.RequestCode("maria", Nothing).Ok)
        Dim tooSoon = _svc.RequestCode("maria", Nothing)
        Assert.IsFalse(tooSoon.Ok)
        StringAssert.Contains(tooSoon.Message, "Wait")
        For i = 2 To PasswordResetService.MaxCodesPerHour
            _clock.Advance(TimeSpan.FromSeconds(61))
            Assert.IsTrue(_svc.RequestCode("maria", Nothing).Ok, "Request " & i)
        Next
        _clock.Advance(TimeSpan.FromSeconds(61))
        StringAssert.Contains(_svc.RequestCode("maria", Nothing).Message, "last hour")
        _clock.Advance(TimeSpan.FromHours(1))
        Assert.IsTrue(_svc.RequestCode("maria", Nothing).Ok)
    End Sub

    <TestMethod>
    Public Sub FailedSend_LeavesNoCode_AndDoesNotCountTowardTheLimit()
        _mailer.FailWith = "Gmail refused the sign-in."
        Dim r = _svc.RequestCode("maria", Nothing)
        Assert.IsFalse(r.Ok)
        StringAssert.Contains(r.Message, "Gmail refused")
        Assert.AreEqual(0, _resets.Rows.Count)
        _mailer.FailWith = Nothing
        Assert.IsTrue(_svc.RequestCode("maria", Nothing).Ok, "A failed send must not start the one-minute wait.")
    End Sub

    <TestMethod>
    Public Sub GenerateCode_IsAlwaysSixDigits()
        For i = 1 To 200
            Assert.IsTrue(Regex.IsMatch(PasswordResetService.GenerateCode(), "^\d{6}$"))
        Next
    End Sub

    <TestMethod>
    Public Sub MaskEmail_HidesMostOfTheName()
        Assert.AreEqual("ma•••@gmail.com", PasswordResetService.MaskEmail("maria.santos@gmail.com"))
        Assert.AreEqual("j•••@x.ph", PasswordResetService.MaskEmail("jo@x.ph"))
        Assert.AreEqual("•••", PasswordResetService.MaskEmail("not-an-email"))
    End Sub

End Class

<TestClass>
Public Class EmailServiceTests

    Private ReadOnly _owner As New SessionUser(1, "Maria Santos", "maria", UserRole.Owner, False)
    Private ReadOnly _staff As New SessionUser(2, "Ana Cruz", "ana", UserRole.Staff, False)

    Private Function Make(store As FakeEmailStore, mailer As FakeMailer) As EmailService
        Return New EmailService(store, mailer, New FakeAudit())
    End Function

    <TestMethod>
    Public Sub Save_NormalizesTheAppPassword_AndChecksItsLength()
        Dim store As New FakeEmailStore()
        Dim svc = Make(store, New FakeMailer())
        Assert.AreEqual("password", svc.Save(_owner, "studio@gmail.com", "Studio", "abcd efgh ijkl").Field)
        Assert.AreEqual("sender", svc.Save(_owner, "not an email", "Studio", "abcd efgh ijkl mnop").Field)
        Assert.IsTrue(svc.Save(_owner, " studio@gmail.com ", "Studio", "abcd efgh ijkl mnop").Ok)
        Assert.AreEqual("abcdefghijklmnop", store.Settings.AppPassword)
        Assert.AreEqual("studio@gmail.com", store.Settings.SenderAddress)
        Assert.AreEqual("smtp.gmail.com", store.Settings.Host)
        Assert.AreEqual(587, store.Settings.Port)
    End Sub

    <TestMethod>
    Public Sub BlankPassword_KeepsTheSavedOne_AndLoadNeverReturnsIt()
        Dim store As New FakeEmailStore()
        Dim svc = Make(store, New FakeMailer())
        svc.Save(_owner, "studio@gmail.com", "Studio", "abcdefghijklmnop")
        Assert.IsTrue(svc.Save(_owner, "studio@gmail.com", "New name", "").Ok)
        Assert.AreEqual("abcdefghijklmnop", store.Settings.AppPassword)
        Dim view = svc.Load(_owner).Value
        Assert.IsTrue(view.HasPassword)
        Assert.AreEqual("New name", view.SenderName)
        Assert.IsTrue(svc.IsConfigured())
        Assert.IsTrue(svc.Clear(_owner).Ok)
        Assert.IsFalse(svc.IsConfigured())
    End Sub

    <TestMethod>
    Public Sub StaffCannotChangeOrTest()
        Dim store As New FakeEmailStore()
        Dim mailer As New FakeMailer()
        Dim svc = Make(store, mailer)
        Assert.IsFalse(svc.Save(_staff, "studio@gmail.com", "S", "abcdefghijklmnop").Ok)
        Assert.IsFalse(svc.SendTest(_staff, "studio@gmail.com", "S", "abcdefghijklmnop", Nothing).Ok)
        Assert.IsFalse(svc.Load(_staff).Ok)
        Assert.AreEqual(0, mailer.Sent.Count)
        Assert.IsFalse(store.Settings.IsComplete)
    End Sub

    <TestMethod>
    Public Sub SendTest_GoesToTheSender_WithoutSaving()
        Dim store As New FakeEmailStore()
        Dim mailer As New FakeMailer()
        Dim svc = Make(store, mailer)
        Dim r = svc.SendTest(_owner, "studio@gmail.com", "Studio", "abcd efgh ijkl mnop", Nothing)
        Assert.IsTrue(r.Ok, r.Message)
        Assert.AreEqual("studio@gmail.com", mailer.Sent.Single().ToAddress)
        Assert.IsFalse(store.Settings.IsComplete, "A test must not save the settings.")
    End Sub

End Class

<TestClass>
Public Class EmailConfigStoreTests

    Private _folder As String

    <TestInitialize>
    Public Sub Setup()
        _folder = Path.Combine(Path.GetTempPath(), "lensync-test-" & Guid.NewGuid().ToString("N"))
    End Sub

    <TestCleanup>
    Public Sub Cleanup()
        If Directory.Exists(_folder) Then Directory.Delete(_folder, True)
    End Sub

    <TestMethod>
    Public Sub EmailSettings_RoundTrip_Encrypted_AndSurviveAConnectionSave()
        Dim store As New ConfigStore(_folder)
        store.Save(New ConnectionSettings With {.Host = "localhost", .Password = ""})
        store.SaveEmailSettings(New EmailSettings With {.SenderAddress = "studio@gmail.com", .SenderName = "Studio", .AppPassword = "qwertyuiopasdfgh"})
        Assert.IsFalse(File.ReadAllText(store.FilePath).Contains("qwertyuiopasdfgh"), "The app password must be DPAPI-encrypted on disk.")
        ' Saving the connection again must keep the email section.
        store.Save(New ConnectionSettings With {.Host = "192.168.1.5", .Password = ""})
        Dim back = store.LoadEmailSettings()
        Assert.AreEqual("studio@gmail.com", back.SenderAddress)
        Assert.AreEqual("Studio", back.SenderName)
        Assert.AreEqual("qwertyuiopasdfgh", back.AppPassword)
        Assert.AreEqual("192.168.1.5", store.Load().Host)
    End Sub

    <TestMethod>
    Public Sub NoEmailSection_IsNotConfigured()
        Assert.IsFalse(New ConfigStore(_folder).LoadEmailSettings().IsComplete)
    End Sub

End Class

<TestClass>
Public Class StaffEmailTests

    <TestMethod>
    Public Sub StaffEmail_IsOptional_ButMustBeValid()
        Dim users As New FakeUserRepository()
        users.Add("owner", "Pass12345", UserRole.Owner)
        Dim owner As New SessionUser(1, "Test owner", "owner", UserRole.Owner, False)
        Dim svc As New StaffService(users)
        Dim bad = svc.Create(owner, New StaffInput With {.FullName = "Ana Cruz", .Username = "ana", .Email = "ana@"})
        Assert.AreEqual("email", bad.Field)
        Dim ok = svc.Create(owner, New StaffInput With {.FullName = "Ana Cruz", .Username = "ana", .Email = " ana@gmail.com "})
        Assert.IsTrue(ok.Ok, ok.Message)
        Assert.AreEqual("ana@gmail.com", users.FindByUsername("ana").Email)
        Assert.IsTrue(svc.Create(owner, New StaffInput With {.FullName = "Ben Reyes", .Username = "ben", .Email = ""}).Ok)
        Assert.IsNull(users.FindByUsername("ben").Email)
    End Sub

    <TestMethod>
    Public Sub AnyoneCanSetTheirOwnEmail()
        Dim users As New FakeUserRepository()
        Dim ana = users.Add("ana", "Pass12345")
        Dim session As New SessionUser(ana.UserId, ana.FullName, "ana", UserRole.Staff, False)
        Dim svc As New StaffService(users)
        Assert.AreEqual("email", svc.UpdateOwnEmail(session, "nope").Field)
        Assert.IsTrue(svc.UpdateOwnEmail(session, "ana@gmail.com").Ok)
        Assert.AreEqual("ana@gmail.com", ana.Email)
        Assert.AreEqual(AuditActions.AccountEmailChanged, users.Audits.Last().Action)
        Assert.IsFalse(users.Audits.Last().Details.Contains("ana@gmail.com"), "The log shows a masked address.")
    End Sub

    <TestMethod>
    Public Sub Schema_HasTheV14Additions()
        Dim schema = SqlScripts.ReadResource(SqlScripts.SchemaResource)
        StringAssert.Contains(schema, "CREATE TABLE IF NOT EXISTS password_resets (")
        Assert.IsTrue(Regex.IsMatch(schema, "email\s+VARCHAR\(120\)\s+NULL"))
        CollectionAssert.Contains(SqlScripts.RequiredTables, "password_resets")
        Assert.IsTrue(SqlScripts.UpgradeColumns.Any(Function(c) c.Table = "users" AndAlso c.Column = "email"))
    End Sub

    <TestMethod>
    Public Sub OnlyTheV14Gaps_AreUpgradedInPlace()
        Dim info As New SchemaInfo With {.DatabaseExists = True}
        Assert.IsFalse(info.OnlyNeedsUpgrade, "Nothing missing: nothing to upgrade.")
        info.MissingColumns.Add("users.email")
        Assert.IsTrue(info.OnlyNeedsUpgrade)
        info.MissingTables.Add("password_resets")
        Assert.IsTrue(info.OnlyNeedsUpgrade)
        info.MissingTables.Add("clients")
        Assert.IsFalse(info.OnlyNeedsUpgrade, "A real gap goes to the connection screen.")
        Dim foreign As New SchemaInfo With {.DatabaseExists = True}
        foreign.MissingTables.Add("password_resets")
        foreign.ForeignTables.Add("bookings")
        Assert.IsFalse(foreign.OnlyNeedsUpgrade, "Never touch another app's database.")
    End Sub

End Class
