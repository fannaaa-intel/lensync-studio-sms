Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Data
Imports LenSync.Core.Models
Imports LenSync.Core.Services

''' <summary>In-memory users for AuthService tests.</summary>
Friend NotInheritable Class FakeUserRepository
    Implements IUserRepository

    Public ReadOnly Users As New List(Of AppUser)

    Public Function Add(username As String, password As String, Optional role As UserRole = UserRole.Staff, Optional active As Boolean = True, Optional mustChange As Boolean = False) As AppUser
        Dim u As New AppUser With {
            .UserId = Users.Count + 1,
            .FullName = "Test " & username,
            .Username = username,
            .PasswordHash = PasswordHasher.Hash(password),
            .Role = role,
            .IsActive = active,
            .MustChangePassword = mustChange
        }
        Users.Add(u)
        Return u
    End Function

    Public Function FindByUsername(username As String) As AppUser Implements IUserRepository.FindByUsername
        Return Users.FirstOrDefault(Function(u) String.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase))
    End Function

    Public Function FindById(userId As Integer) As AppUser Implements IUserRepository.FindById
        Return Users.FirstOrDefault(Function(u) u.UserId = userId)
    End Function

    Public Function CountActiveOwners() As Integer Implements IUserRepository.CountActiveOwners
        Return Users.Where(Function(u) u.Role = UserRole.Owner AndAlso u.IsActive).Count()
    End Function

    Public Sub SaveLoginFailure(userId As Integer, failedAttempts As Integer, lockedUntil As DateTime?) Implements IUserRepository.SaveLoginFailure
        Dim u = FindById(userId)
        u.FailedAttempts = failedAttempts
        u.LockedUntil = lockedUntil
    End Sub

    Public Sub SaveLoginSuccess(userId As Integer, at As DateTime) Implements IUserRepository.SaveLoginSuccess
        Dim u = FindById(userId)
        u.FailedAttempts = 0
        u.LockedUntil = Nothing
        u.LastLoginAt = at
    End Sub

    Public Sub UpdatePassword(userId As Integer, passwordHash As String, mustChange As Boolean) Implements IUserRepository.UpdatePassword
        Dim u = FindById(userId)
        u.PasswordHash = passwordHash
        u.MustChangePassword = mustChange
        u.FailedAttempts = 0
        u.LockedUntil = Nothing
    End Sub

    Public ReadOnly Audits As New List(Of AuditEntry)

    Public Function ListAll() As List(Of AppUser) Implements IUserRepository.ListAll
        Return Users.OrderByDescending(Function(u) u.IsActive).ThenBy(Function(u) u.FullName).ToList()
    End Function

    Public Function UsernameTaken(username As String, excludeId As Integer?) As Boolean Implements IUserRepository.UsernameTaken
        Return Users.Any(Function(u) String.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase) AndAlso (Not excludeId.HasValue OrElse u.UserId <> excludeId.Value))
    End Function

    Public Function InsertUser(u As AppUser, audit As AuditEntry) As Integer Implements IUserRepository.InsertUser
        u.UserId = Users.Count + 1
        Users.Add(u)
        If audit IsNot Nothing Then
            audit.EntityId = u.UserId
            Audits.Add(audit)
        End If
        Return u.UserId
    End Function

    Public Sub UpdateAccount(userId As Integer, fullName As String, role As UserRole, email As String, audit As AuditEntry) Implements IUserRepository.UpdateAccount
        Dim u = FindById(userId)
        u.FullName = fullName
        u.Role = role
        u.Email = email
        Audits.Add(audit)
    End Sub

    Public Sub UpdateEmail(userId As Integer, email As String, audit As AuditEntry) Implements IUserRepository.UpdateEmail
        FindById(userId).Email = email
        Audits.Add(audit)
    End Sub

    Public Sub SetActive(userId As Integer, active As Boolean, audit As AuditEntry) Implements IUserRepository.SetActive
        Dim u = FindById(userId)
        u.IsActive = active
        u.FailedAttempts = 0
        u.LockedUntil = Nothing
        Audits.Add(audit)
    End Sub

    Public Sub ResetPassword(userId As Integer, passwordHash As String, audit As AuditEntry) Implements IUserRepository.ResetPassword
        Dim u = FindById(userId)
        u.PasswordHash = passwordHash
        u.MustChangePassword = True
        u.FailedAttempts = 0
        u.LockedUntil = Nothing
        Audits.Add(audit)
    End Sub

End Class

''' <summary>Records audit calls so tests can check them.</summary>
Friend NotInheritable Class FakeAudit
    Implements IAuditService

    Public ReadOnly Entries As New List(Of AuditEntry)

    Public Sub Record(userId As Integer?, action As String, entity As String, Optional entityId As Integer? = Nothing, Optional details As String = Nothing) Implements IAuditService.Record
        Entries.Add(New AuditEntry With {.UserId = userId, .Action = action, .Entity = entity, .EntityId = entityId, .Details = details})
    End Sub

    Public Function CountOf(action As String) As Integer
        Return Entries.Where(Function(e) e.Action = action).Count()
    End Function

End Class

''' <summary>Captures what the setup wizard would write.</summary>
Friend NotInheritable Class FakeSetupRepository
    Implements ISetupRepository

    Public OwnerExists As Boolean
    Public SavedProfile As StudioProfile
    Public SavedHours As IList(Of BusinessHour)
    Public SavedOwner As AppUser
    Public Calls As Integer

    Public Function HasActiveOwner() As Boolean Implements ISetupRepository.HasActiveOwner
        Return OwnerExists
    End Function

    Public Function CompleteSetup(profile As StudioProfile, hours As IList(Of BusinessHour), owner As AppUser) As Integer Implements ISetupRepository.CompleteSetup
        Calls += 1
        SavedProfile = profile
        SavedHours = hours
        SavedOwner = owner
        OwnerExists = True
        Return 1
    End Function

End Class
