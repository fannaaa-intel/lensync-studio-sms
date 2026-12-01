Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models

Namespace Data

    ''' <summary>User storage used by <see cref="Services.AuthService"/>. Faked in unit tests.</summary>
    Public Interface IUserRepository
        Function FindByUsername(username As String) As AppUser
        Function FindById(userId As Integer) As AppUser
        Function CountActiveOwners() As Integer
        Sub SaveLoginFailure(userId As Integer, failedAttempts As Integer, lockedUntil As DateTime?)
        Sub SaveLoginSuccess(userId As Integer, at As DateTime)
        Sub UpdatePassword(userId As Integer, passwordHash As String, mustChange As Boolean)
    End Interface

    ''' <summary>Audit storage used by <see cref="Services.AuditService"/>.</summary>
    Public Interface IAuditRepository
        Sub Insert(entry As AuditEntry)
        Function Recent(limit As Integer) As List(Of AuditEntry)
    End Interface

    ''' <summary>First-run setup storage used by <see cref="Services.SetupService"/>.</summary>
    Public Interface ISetupRepository
        Function HasActiveOwner() As Boolean
        ''' <summary>Writes the profile, all 7 weekdays, the Owner and an audit row in one transaction. Returns the new user id.</summary>
        Function CompleteSetup(profile As StudioProfile, hours As IList(Of BusinessHour), owner As AppUser) As Integer
    End Interface

    ''' <summary>Studio profile reads used by the shell header and later sprints.</summary>
    Public Interface IStudioRepository
        Function GetProfile() As StudioProfile
        Function GetHours() As List(Of BusinessHour)
    End Interface

End Namespace
