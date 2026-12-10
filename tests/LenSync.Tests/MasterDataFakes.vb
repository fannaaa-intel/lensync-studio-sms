Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Data
Imports LenSync.Core.Models

''' <summary>In-memory clients. Records audit rows so tests can check them.</summary>
Friend NotInheritable Class FakeClientRepository
    Implements IClientRepository

    Public ReadOnly Clients As New List(Of Client)
    Public ReadOnly Audits As New List(Of AuditEntry)

    Public Function Search(text As String, includeArchived As Boolean, limit As Integer) As List(Of ClientListItem) Implements IClientRepository.Search
        Return Clients.Where(Function(c) includeArchived OrElse Not c.IsArchived).
            Where(Function(c) String.IsNullOrEmpty(text) OrElse c.FullName.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0).
            Select(Function(c) New ClientListItem With {.ClientId = c.ClientId, .FullName = c.FullName, .MobileNo = c.MobileNo, .IsArchived = c.IsArchived}).
            Take(limit).ToList()
    End Function

    Public Function GetById(clientId As Integer) As Client Implements IClientRepository.GetById
        Return Clients.FirstOrDefault(Function(c) c.ClientId = clientId)
    End Function

    Public Function GetProfile(clientId As Integer, now As DateTime) As ClientProfile Implements IClientRepository.GetProfile
        Dim c = GetById(clientId)
        Return If(c Is Nothing, Nothing, New ClientProfile With {.Client = c})
    End Function

    Public Function FindByMobile(mobileNo As String, excludeId As Integer?) As Client Implements IClientRepository.FindByMobile
        Return Clients.FirstOrDefault(Function(c) c.MobileNo = mobileNo AndAlso (Not excludeId.HasValue OrElse c.ClientId <> excludeId.Value))
    End Function

    Public Function Insert(c As Client, createdBy As Integer, audit As AuditEntry) As Integer Implements IClientRepository.Insert
        c.ClientId = Clients.Count + 1
        Clients.Add(c)
        audit.EntityId = c.ClientId
        Audits.Add(audit)
        Return c.ClientId
    End Function

    Public Sub Update(c As Client, audit As AuditEntry) Implements IClientRepository.Update
        Dim i = Clients.FindIndex(Function(x) x.ClientId = c.ClientId)
        c.IsArchived = Clients(i).IsArchived
        Clients(i) = c
        Audits.Add(audit)
    End Sub

    Public Sub SetArchived(clientId As Integer, archived As Boolean, audit As AuditEntry) Implements IClientRepository.SetArchived
        GetById(clientId).IsArchived = archived
        Audits.Add(audit)
    End Sub

End Class

''' <summary>In-memory packages and add-ons.</summary>
Friend NotInheritable Class FakeCatalogRepository
    Implements ICatalogRepository

    Public ReadOnly Packages As New List(Of Package)
    Public ReadOnly Addons As New List(Of Addon)
    Public ReadOnly Audits As New List(Of AuditEntry)

    Public Function ListPackages(includeInactive As Boolean) As List(Of Package) Implements ICatalogRepository.ListPackages
        Return Packages.Where(Function(p) includeInactive OrElse p.IsActive).ToList()
    End Function

    Public Function GetPackage(packageId As Integer) As Package Implements ICatalogRepository.GetPackage
        Return Packages.FirstOrDefault(Function(p) p.PackageId = packageId)
    End Function

    Public Function PackageNameTaken(name As String, excludeId As Integer?) As Boolean Implements ICatalogRepository.PackageNameTaken
        Return Packages.Any(Function(p) String.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase) AndAlso (Not excludeId.HasValue OrElse p.PackageId <> excludeId.Value))
    End Function

    ''' <summary>Stored poster photos, like the photo column (lists carry HasPhoto only).</summary>
    Public ReadOnly Photos As New Dictionary(Of Integer, Byte())

    Public Function InsertPackage(p As Package, audit As AuditEntry) As Integer Implements ICatalogRepository.InsertPackage
        p.PackageId = Packages.Count + 1
        StorePhoto(p)
        Packages.Add(p)
        Audits.Add(audit)
        Return p.PackageId
    End Function

    Public Sub UpdatePackage(p As Package, audit As AuditEntry) Implements ICatalogRepository.UpdatePackage
        StorePhoto(p)
        Packages(Packages.FindIndex(Function(x) x.PackageId = p.PackageId)) = p
        Audits.Add(audit)
    End Sub

    Private Sub StorePhoto(p As Package)
        If p.PhotoChanged Then
            If p.Photo Is Nothing Then Photos.Remove(p.PackageId) Else Photos(p.PackageId) = p.Photo
        End If
        p.HasPhoto = Photos.ContainsKey(p.PackageId)
        p.Photo = Nothing
        p.PhotoChanged = False
    End Sub

    Public Function GetPackagePhoto(packageId As Integer) As Byte() Implements ICatalogRepository.GetPackagePhoto
        Dim b As Byte() = Nothing
        Return If(Photos.TryGetValue(packageId, b), b, Nothing)
    End Function

    Public Function ListPackagePhotos() As Dictionary(Of Integer, Byte()) Implements ICatalogRepository.ListPackagePhotos
        Return New Dictionary(Of Integer, Byte())(Photos)
    End Function

    Public Sub SetPackageActive(packageId As Integer, active As Boolean, audit As AuditEntry) Implements ICatalogRepository.SetPackageActive
        GetPackage(packageId).IsActive = active
        Audits.Add(audit)
    End Sub

    Public Function ListAddons(includeInactive As Boolean) As List(Of Addon) Implements ICatalogRepository.ListAddons
        Return Addons.Where(Function(a) includeInactive OrElse a.IsActive).ToList()
    End Function

    Public Function GetAddon(addonId As Integer) As Addon Implements ICatalogRepository.GetAddon
        Return Addons.FirstOrDefault(Function(a) a.AddonId = addonId)
    End Function

    Public Function AddonNameTaken(name As String, excludeId As Integer?) As Boolean Implements ICatalogRepository.AddonNameTaken
        Return Addons.Any(Function(a) String.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase) AndAlso (Not excludeId.HasValue OrElse a.AddonId <> excludeId.Value))
    End Function

    Public Function InsertAddon(a As Addon, audit As AuditEntry) As Integer Implements ICatalogRepository.InsertAddon
        a.AddonId = Addons.Count + 1
        Addons.Add(a)
        Audits.Add(audit)
        Return a.AddonId
    End Function

    Public Sub UpdateAddon(a As Addon, audit As AuditEntry) Implements ICatalogRepository.UpdateAddon
        Addons(Addons.FindIndex(Function(x) x.AddonId = a.AddonId)) = a
        Audits.Add(audit)
    End Sub

    Public Sub SetAddonActive(addonId As Integer, active As Boolean, audit As AuditEntry) Implements ICatalogRepository.SetAddonActive
        GetAddon(addonId).IsActive = active
        Audits.Add(audit)
    End Sub

End Class

''' <summary>In-memory studio settings.</summary>
Friend NotInheritable Class FakeStudioSettingsRepository
    Implements IStudioSettingsRepository

    Public Profile As New StudioProfile With {.StudioName = "Test Studio", .RefPrefix = "LS"}
    Public Hours As List(Of BusinessHour) = BusinessHour.Defaults()
    Public Logo As Byte()
    Public ReadOnly Closed As New List(Of ClosedDate)
    Public ReadOnly DayLimits As New List(Of DayLimit)
    Public ReadOnly Audits As New List(Of AuditEntry)

    Public Function GetProfile() As StudioProfile Implements IStudioRepository.GetProfile
        Return Profile
    End Function

    Public Function GetHours() As List(Of BusinessHour) Implements IStudioRepository.GetHours
        Return Hours.ToList()
    End Function

    Public Sub UpdateProfile(p As StudioProfile, audit As AuditEntry) Implements IStudioSettingsRepository.UpdateProfile
        Profile = p
        Audits.Add(audit)
    End Sub

    Public Sub MarkBackup(at As DateTime, audit As AuditEntry) Implements IStudioSettingsRepository.MarkBackup
        Profile.LastBackupAt = at
        Audits.Add(audit)
    End Sub

    Public Function GetLogo() As Byte() Implements IStudioSettingsRepository.GetLogo
        Return Logo
    End Function

    Public Sub SaveLogo(png As Byte(), audit As AuditEntry) Implements IStudioSettingsRepository.SaveLogo
        Logo = png
        Audits.Add(audit)
    End Sub

    Public Sub SaveHours(hours As IList(Of BusinessHour), audit As AuditEntry) Implements IStudioSettingsRepository.SaveHours
        Me.Hours = hours.ToList()
        Audits.Add(audit)
    End Sub

    Public Function ListClosedDates(fromDate As DateTime?) As List(Of ClosedDate) Implements IStudioSettingsRepository.ListClosedDates
        Return Closed.Where(Function(c) Not fromDate.HasValue OrElse c.Date >= fromDate.Value).OrderBy(Function(c) c.Date).ToList()
    End Function

    Public Function ClosedDateExists(d As DateTime) As Boolean Implements IStudioSettingsRepository.ClosedDateExists
        Return Closed.Any(Function(c) c.Date = d.Date)
    End Function

    Public Sub AddClosedDate(cd As ClosedDate, audit As AuditEntry) Implements IStudioSettingsRepository.AddClosedDate
        Closed.Add(cd)
        Audits.Add(audit)
    End Sub

    Public Sub RemoveClosedDate(d As DateTime, audit As AuditEntry) Implements IStudioSettingsRepository.RemoveClosedDate
        Closed.RemoveAll(Function(c) c.Date = d.Date)
        Audits.Add(audit)
    End Sub

    Public Sub SaveMaxSessionsPerDay(max As Integer?, audit As AuditEntry) Implements IStudioSettingsRepository.SaveMaxSessionsPerDay
        Profile.MaxSessionsPerDay = max
        Audits.Add(audit)
    End Sub

    Public Function ListDayLimits(fromDate As DateTime?) As List(Of DayLimit) Implements IStudioSettingsRepository.ListDayLimits
        Return DayLimits.Where(Function(l) Not fromDate.HasValue OrElse l.Date >= fromDate.Value).OrderBy(Function(l) l.Date).ToList()
    End Function

    Public Sub SaveDayLimit(limit As DayLimit, audit As AuditEntry) Implements IStudioSettingsRepository.SaveDayLimit
        DayLimits.RemoveAll(Function(l) l.Date = limit.Date.Date)
        DayLimits.Add(limit)
        Audits.Add(audit)
    End Sub

    Public Sub RemoveDayLimit(d As DateTime, audit As AuditEntry) Implements IStudioSettingsRepository.RemoveDayLimit
        DayLimits.RemoveAll(Function(l) l.Date = d.Date)
        Audits.Add(audit)
    End Sub

End Class
