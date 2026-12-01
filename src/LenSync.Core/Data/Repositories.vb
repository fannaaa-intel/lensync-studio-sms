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

    ' Every write below takes the audit row to record and saves both in one transaction.
    ' The repository fills AuditEntry.EntityId with the new id on inserts.

    ''' <summary>Client storage used by <see cref="Services.ClientService"/>.</summary>
    Public Interface IClientRepository
        Function Search(text As String, includeArchived As Boolean, limit As Integer) As List(Of ClientListItem)
        Function GetById(clientId As Integer) As Client
        Function GetProfile(clientId As Integer, now As DateTime) As ClientProfile
        ''' <summary>First client (archived or not) with this normalized mobile, other than <paramref name="excludeId"/>.</summary>
        Function FindByMobile(mobileNo As String, excludeId As Integer?) As Client
        Function Insert(c As Client, createdBy As Integer, audit As AuditEntry) As Integer
        Sub Update(c As Client, audit As AuditEntry)
        Sub SetArchived(clientId As Integer, archived As Boolean, audit As AuditEntry)
    End Interface

    ''' <summary>Packages and add-ons used by <see cref="Services.CatalogService"/>.</summary>
    Public Interface ICatalogRepository
        Function ListPackages(includeInactive As Boolean) As List(Of Package)
        Function GetPackage(packageId As Integer) As Package
        Function PackageNameTaken(name As String, excludeId As Integer?) As Boolean
        Function InsertPackage(p As Package, audit As AuditEntry) As Integer
        Sub UpdatePackage(p As Package, audit As AuditEntry)
        Sub SetPackageActive(packageId As Integer, active As Boolean, audit As AuditEntry)

        Function ListAddons(includeInactive As Boolean) As List(Of Addon)
        Function GetAddon(addonId As Integer) As Addon
        Function AddonNameTaken(name As String, excludeId As Integer?) As Boolean
        Function InsertAddon(a As Addon, audit As AuditEntry) As Integer
        Sub UpdateAddon(a As Addon, audit As AuditEntry)
        Sub SetAddonActive(addonId As Integer, active As Boolean, audit As AuditEntry)
    End Interface

    ''' <summary>Studio settings used by <see cref="Services.StudioService"/>.</summary>
    Public Interface IStudioSettingsRepository
        Inherits IStudioRepository
        Sub UpdateProfile(p As StudioProfile, audit As AuditEntry)
        Function GetLogo() As Byte()
        Sub SaveLogo(png As Byte(), audit As AuditEntry)
        Sub SaveHours(hours As IList(Of BusinessHour), audit As AuditEntry)
        Function ListClosedDates(fromDate As DateTime?) As List(Of ClosedDate)
        Function ClosedDateExists(d As DateTime) As Boolean
        Sub AddClosedDate(cd As ClosedDate, audit As AuditEntry)
        Sub RemoveClosedDate(d As DateTime, audit As AuditEntry)
        Function ListPhotographers(includeInactive As Boolean) As List(Of Photographer)
        Function GetPhotographer(photographerId As Integer) As Photographer
        Function InsertPhotographer(p As Photographer, audit As AuditEntry) As Integer
        Sub UpdatePhotographer(p As Photographer, audit As AuditEntry)
        Sub SetPhotographerActive(photographerId As Integer, active As Boolean, audit As AuditEntry)
    End Interface

End Namespace
