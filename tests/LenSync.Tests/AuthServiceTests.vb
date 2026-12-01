Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.VisualStudio.TestTools.UnitTesting

<TestClass>
Public Class AuthServiceTests

    Private _users As FakeUserRepository
    Private _audit As FakeAudit
    Private _clock As FixedClock
    Private _auth As AuthService

    <TestInitialize>
    Public Sub Setup()
        _users = New FakeUserRepository()
        _audit = New FakeAudit()
        _clock = New FixedClock(New DateTime(2026, 12, 1, 10, 0, 0))
        _auth = New AuthService(_users, _audit, _clock)
        _users.Add("carmela", "lensync26", UserRole.Owner)
    End Sub

    Private Sub FailTimes(n As Integer)
        For i = 1 To n
            Dim r = _auth.Login("carmela", "wrong-pass1")
            Assert.AreNotEqual(LoginOutcome.Success, r.Outcome)
        Next
    End Sub

    <TestMethod>
    Public Sub Login_CorrectPassword_Succeeds_AndRecordsTime()
        Dim r = _auth.Login("Carmela ", "lensync26")
        Assert.AreEqual(LoginOutcome.Success, r.Outcome)
        Assert.AreEqual("carmela", r.User.Username)
        Assert.IsTrue(r.User.IsOwner)
        Assert.AreEqual(_clock.Now, _users.Users(0).LastLoginAt)
        Assert.AreEqual(1, _audit.CountOf(AuditActions.LoginSuccess))
    End Sub

    <TestMethod>
    Public Sub Login_WrongPassword_CountsAttempts()
        Dim r = _auth.Login("carmela", "nope12345")
        Assert.AreEqual(LoginOutcome.InvalidCredentials, r.Outcome)
        Assert.AreEqual(4, r.AttemptsLeft)
        Assert.AreEqual(1, _users.Users(0).FailedAttempts)
        Assert.IsNull(_users.Users(0).LockedUntil)
    End Sub

    <TestMethod>
    Public Sub Login_UnknownUser_SameMessage_NoCounter_Audited()
        Dim wrongPw = _auth.Login("carmela", "nope12345")
        Dim unknown = _auth.Login("ghost", "nope12345")
        Assert.AreEqual(LoginOutcome.InvalidCredentials, unknown.Outcome)
        Assert.AreEqual(wrongPw.Message, unknown.Message, "Unknown usernames must not be distinguishable from wrong passwords.")
        Assert.IsNull(unknown.AttemptsLeft)
        Dim entry = _audit.Entries.Last()
        Assert.AreEqual(AuditActions.LoginFailed, entry.Action)
        Assert.IsNull(entry.UserId)
    End Sub

    <TestMethod>
    Public Sub Login_FifthWrongPassword_LocksForFiveMinutes()
        FailTimes(4)
        Dim r = _auth.Login("carmela", "wrong-pass1")
        Assert.AreEqual(LoginOutcome.LockedOut, r.Outcome)
        Assert.AreEqual(_clock.Now.AddMinutes(5), r.LockedUntil)
        Assert.AreEqual(1, _audit.CountOf(AuditActions.LoginLocked))
        StringAssert.Contains(r.Message, "10:05 AM")
    End Sub

    <TestMethod>
    Public Sub Login_WhileLocked_RejectsEvenCorrectPassword()
        FailTimes(5)
        _clock.Advance(TimeSpan.FromMinutes(4))
        Dim r = _auth.Login("carmela", "lensync26")
        Assert.AreEqual(LoginOutcome.LockedOut, r.Outcome)
        Assert.AreEqual(1, _audit.CountOf(AuditActions.LoginBlocked))
    End Sub

    <TestMethod>
    Public Sub Login_AfterLockExpires_CorrectPasswordWorks_AndResets()
        FailTimes(5)
        _clock.Advance(TimeSpan.FromMinutes(5).Add(TimeSpan.FromSeconds(1)))
        Dim r = _auth.Login("carmela", "lensync26")
        Assert.AreEqual(LoginOutcome.Success, r.Outcome)
        Assert.AreEqual(0, _users.Users(0).FailedAttempts)
        Assert.IsNull(_users.Users(0).LockedUntil)
    End Sub

    <TestMethod>
    Public Sub Login_AfterLockExpires_CountStartsAgain()
        FailTimes(5)
        _clock.Advance(TimeSpan.FromMinutes(6))
        Dim r = _auth.Login("carmela", "wrong-pass1")
        Assert.AreEqual(LoginOutcome.InvalidCredentials, r.Outcome)
        Assert.AreEqual(4, r.AttemptsLeft)
    End Sub

    <TestMethod>
    Public Sub Login_LastTwoTries_MessageWarns()
        FailTimes(2)
        Dim r = _auth.Login("carmela", "wrong-pass1")
        Assert.AreEqual(2, r.AttemptsLeft)
        StringAssert.Contains(r.Message, "2 tries left")
    End Sub

    <TestMethod>
    Public Sub Login_SuccessResetsFailedCount()
        FailTimes(3)
        Assert.AreEqual(LoginOutcome.Success, _auth.Login("carmela", "lensync26").Outcome)
        Assert.AreEqual(0, _users.Users(0).FailedAttempts)
    End Sub

    <TestMethod>
    Public Sub Login_DeactivatedAccount_RevealedOnlyWithRightPassword()
        _users.Add("jessa", "lensync26", active:=False)
        Assert.AreEqual(LoginOutcome.InvalidCredentials, _auth.Login("jessa", "wrong-pass1").Outcome)
        Assert.AreEqual(LoginOutcome.Inactive, _auth.Login("jessa", "lensync26").Outcome)
    End Sub

    <TestMethod>
    Public Sub Login_EmptyFields_DoNotTouchRepository()
        Assert.AreEqual(LoginOutcome.InvalidCredentials, _auth.Login("", "x").Outcome)
        Assert.AreEqual(LoginOutcome.InvalidCredentials, _auth.Login("carmela", "").Outcome)
        Assert.AreEqual(0, _users.Users(0).FailedAttempts)
        Assert.AreEqual(0, _audit.Entries.Count)
    End Sub

    <TestMethod>
    Public Sub Login_MustChangeFlag_IsPassedToSession()
        _users.Add("ronel", "temp1234", mustChange:=True)
        Dim r = _auth.Login("ronel", "temp1234")
        Assert.AreEqual(LoginOutcome.Success, r.Outcome)
        Assert.IsTrue(r.User.MustChangePassword)
    End Sub

    <TestMethod>
    Public Sub ChangePassword_Valid_UpdatesHash_ClearsFlag()
        Dim ronel = _users.Add("ronel", "temp1234", mustChange:=True)
        Dim session = _auth.Login("ronel", "temp1234").User
        Dim r = _auth.ChangePassword(session, "temp1234", "myown2026", "myown2026")
        Assert.IsTrue(r.Ok, r.Message)
        Assert.IsFalse(ronel.MustChangePassword)
        Assert.IsFalse(session.MustChangePassword)
        Assert.IsTrue(PasswordHasher.Verify("myown2026", ronel.PasswordHash))
        Assert.AreEqual(LoginOutcome.Success, _auth.Login("ronel", "myown2026").Outcome)
        Assert.AreEqual(1, _audit.CountOf(AuditActions.PasswordChanged))
    End Sub

    <TestMethod>
    Public Sub ChangePassword_Rules()
        Dim session = _auth.Login("carmela", "lensync26").User
        Assert.AreEqual("current", _auth.ChangePassword(session, "wrong-pass1", "newpass26", "newpass26").Field)
        Assert.AreEqual("new", _auth.ChangePassword(session, "lensync26", "short1", "short1").Field)
        Assert.AreEqual("confirm", _auth.ChangePassword(session, "lensync26", "newpass26", "newpass27").Field)
        Assert.AreEqual("new", _auth.ChangePassword(session, "lensync26", "lensync26", "lensync26").Field)
        Assert.IsTrue(PasswordHasher.Verify("lensync26", _users.Users(0).PasswordHash), "Failed changes must not touch the hash.")
    End Sub

    <TestMethod>
    Public Sub Logout_IsAudited()
        Dim session = _auth.Login("carmela", "lensync26").User
        _auth.Logout(session)
        Assert.AreEqual(1, _audit.CountOf(AuditActions.Logout))
    End Sub

    <TestMethod>
    Public Sub PasswordHasher_UsesCost11_AndRejectsGarbage()
        Dim h = PasswordHasher.Hash("lensync26")
        StringAssert.Contains(h, "$11$")
        Assert.AreEqual(60, h.Length)
        Assert.IsTrue(PasswordHasher.Verify("lensync26", h))
        Assert.IsFalse(PasswordHasher.Verify("lensync27", h))
        Assert.IsFalse(PasswordHasher.Verify("lensync26", "not-a-hash"))
        Assert.IsFalse(PasswordHasher.Verify("", h))
    End Sub

End Class
