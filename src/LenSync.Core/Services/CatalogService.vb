Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>
    ''' Packages and add-ons (PLAN.md §6.3). Everyone can view; only the Owner changes them. Items are
    ''' deactivated, never deleted. Minutes use 5-minute steps so sessions line up with the slot grid.
    ''' </summary>
    Public NotInheritable Class CatalogService

        Public Const MaxPrice As Decimal = 100000D
        Public Const MaxDuration As Integer = 480
        Public Const MaxExtraMinutes As Integer = 240
        Public Const MaxPax As Integer = 50

        Private ReadOnly _repo As ICatalogRepository

        Public Sub New(repo As ICatalogRepository)
            _repo = repo
        End Sub

        Public Function ListPackages(includeInactive As Boolean) As List(Of Package)
            Return _repo.ListPackages(includeInactive)
        End Function

        Public Function ListAddons(includeInactive As Boolean) As List(Of Addon)
            Return _repo.ListAddons(includeInactive)
        End Function

        ' ---------------------------------------------------------------- packages
        Public Const MaxEnhancedPhotos As Integer = 200
        ''' <summary>v1.7: a poster photo may take at most 1 MB once the UI has shrunk it (at most 1200 px a side).</summary>
        Public Const MaxPhotoBytes As Integer = 1024 * 1024
        Public Const MaxPhotoSide As Integer = 1200

        ''' <summary>True for JPEG (FF D8 FF) or PNG (89 50 4E 47) bytes.</summary>
        Public Shared Function IsJpegOrPng(bytes As Byte()) As Boolean
            If bytes Is Nothing OrElse bytes.Length < 8 Then Return False
            If bytes(0) = &HFF AndAlso bytes(1) = &HD8 AndAlso bytes(2) = &HFF Then Return True
            Return bytes(0) = &H89 AndAlso bytes(1) = &H50 AndAlso bytes(2) = &H4E AndAlso bytes(3) = &H47
        End Function

        ''' <summary>Field names: name, category, price, duration, pax, paxMax, backdrops, prints, enhanced, description, photo.</summary>
        Public Shared Function ValidatePackage(p As Package) As Result
            Dim name = If(p.Name, String.Empty).Trim()
            If name.Length = 0 Then Return Result.Fail("Enter the package name.", "name")
            If name.Length > 80 Then Return Result.Fail("Use at most 80 characters.", "name")
            If Not PackageCategories.All.Contains(p.Category) Then Return Result.Fail("Choose a category.", "category")
            If p.BasePrice < 0 OrElse p.BasePrice > MaxPrice Then Return Result.Fail($"Use a price from ₱0 to {Validators.FormatMoney(MaxPrice)}.", "price")
            If p.DurationMin < 5 OrElse p.DurationMin > MaxDuration Then Return Result.Fail($"Use 5 to {MaxDuration} minutes.", "duration")
            If p.DurationMin Mod 5 <> 0 Then Return Result.Fail("Use 5-minute steps (10, 15, 20…).", "duration")
            If p.PaxIncluded < 1 OrElse p.PaxIncluded > MaxPax Then Return Result.Fail($"Use 1 to {MaxPax}.", "pax")
            If p.PaxMax.HasValue AndAlso (p.PaxMax.Value < p.PaxIncluded OrElse p.PaxMax.Value > MaxPax) Then Return Result.Fail($"Use a number from {p.PaxIncluded} to {MaxPax}, or leave it blank.", "paxMax")
            If p.BackdropsIncluded < 0 OrElse p.BackdropsIncluded > MaxPax Then Return Result.Fail($"Use 0 to {MaxPax}.", "backdrops")
            If p.PrintsIncluded < 0 OrElse p.PrintsIncluded > MaxPax Then Return Result.Fail($"Use 0 to {MaxPax}.", "prints")
            If p.EnhancedPhotos < 0 OrElse p.EnhancedPhotos > MaxEnhancedPhotos Then Return Result.Fail($"Use 0 to {MaxEnhancedPhotos}.", "enhanced")
            If Validators.Clean(p.Description) IsNot Nothing AndAlso p.Description.Trim().Length > 1000 Then Return Result.Fail("Keep the description under 1,000 characters.", "description")
            If p.PhotoChanged AndAlso p.Photo IsNot Nothing Then
                If Not IsJpegOrPng(p.Photo) Then Return Result.Fail("Use a PNG or JPG photo.", "photo")
                If p.Photo.Length > MaxPhotoBytes Then Return Result.Fail("The photo is still larger than 1 MB. Choose a smaller photo.", "photo")
            End If
            Return Result.Success()
        End Function

        ''' <summary>One package's poster photo (JPEG or PNG bytes), or Nothing.</summary>
        Public Function GetPackagePhoto(packageId As Integer) As Byte()
            Return _repo.GetPackagePhoto(packageId)
        End Function

        ''' <summary>Every stored poster photo by package id, for the card view and Export all (one query).</summary>
        Public Function ListPackagePhotos() As Dictionary(Of Integer, Byte())
            Return _repo.ListPackagePhotos()
        End Function

        Public Function SavePackage(session As SessionUser, p As Package) As Result(Of Integer)
            Dim allowed = Permissions.Check(session, Permission.ManageServices)
            If Not allowed.Ok Then Return Result(Of Integer).Fail(allowed.Message)
            Dim v = ValidatePackage(p)
            If Not v.Ok Then Return Result(Of Integer).Fail(v.Message, v.Field)
            Dim clean As New Package With {
                .PackageId = p.PackageId, .Name = p.Name.Trim(), .Category = p.Category, .BasePrice = p.BasePrice,
                .DurationMin = p.DurationMin, .PaxIncluded = p.PaxIncluded,
                .PaxMax = If(p.PaxMax.HasValue AndAlso p.PaxMax.Value > p.PaxIncluded, p.PaxMax, CType(Nothing, Integer?)),
                .BackdropsIncluded = p.BackdropsIncluded, .PrintsIncluded = p.PrintsIncluded,
                .EnhancedPhotos = p.EnhancedPhotos, .RawSoftcopy = p.RawSoftcopy,
                .Description = Validators.Clean(p.Description), .IsActive = p.IsActive,
                .PhotoChanged = p.PhotoChanged, .Photo = If(p.PhotoChanged, p.Photo, Nothing)}
            Dim isNew = p.PackageId <= 0
            If _repo.PackageNameTaken(clean.Name, If(isNew, CType(Nothing, Integer?), p.PackageId)) Then
                Return Result(Of Integer).Fail("Another package already has this name.", "name")
            End If
            Dim details = $"{clean.Name} · {Validators.FormatMoney(clean.BasePrice)} · {clean.DurationMin} min" &
                          If(Not clean.PhotoChanged, "", If(clean.Photo Is Nothing, " · photo removed", $" · photo set ({clean.Photo.Length \ 1024} KB)"))
            If isNew Then
                Dim id = _repo.InsertPackage(clean, Entry(session, AuditActions.PackageCreated, "packages", Nothing, details))
                Return Result(Of Integer).Success(id, "Package added.")
            End If
            Dim stored = _repo.GetPackage(p.PackageId)
            If stored Is Nothing Then Return Result(Of Integer).Fail("That package no longer exists. Refresh the list.")
            clean.IsActive = stored.IsActive   ' only SetPackageActive changes it (v1.9)
            _repo.UpdatePackage(clean, Entry(session, AuditActions.PackageUpdated, "packages", p.PackageId, details))
            Return Result(Of Integer).Success(p.PackageId, "Package saved.")
        End Function

        Public Function SetPackageActive(session As SessionUser, packageId As Integer, active As Boolean) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageServices)
            If Not allowed.Ok Then Return allowed
            Dim p = _repo.GetPackage(packageId)
            If p Is Nothing Then Return Result.Fail("That package no longer exists. Refresh the list.")
            If p.IsActive = active Then Return Result.Success()
            _repo.SetPackageActive(packageId, active, Entry(session, If(active, AuditActions.PackageActivated, AuditActions.PackageDeactivated), "packages", packageId, p.Name))
            Return Result.Success(If(active, $"{p.Name} is bookable again.", $"{p.Name} deactivated. It stays in past appointments and reports."))
        End Function

        ' ---------------------------------------------------------------- add-ons
        ''' <summary>Field names: name, unit, price, extraMin.</summary>
        Public Shared Function ValidateAddon(a As Addon) As Result
            Dim name = If(a.Name, String.Empty).Trim()
            If name.Length = 0 Then Return Result.Fail("Enter the add-on name.", "name")
            If name.Length > 80 Then Return Result.Fail("Use at most 80 characters.", "name")
            Dim unit = If(a.UnitLabel, String.Empty).Trim()
            If unit.Length = 0 Then Return Result.Fail("Enter a unit, like each, person or print.", "unit")
            If unit.Length > 20 Then Return Result.Fail("Use at most 20 characters.", "unit")
            If a.Price < 0 OrElse a.Price > MaxPrice Then Return Result.Fail($"Use a price from ₱0 to {Validators.FormatMoney(MaxPrice)}.", "price")
            If a.ExtraMin < 0 OrElse a.ExtraMin > MaxExtraMinutes Then Return Result.Fail($"Use 0 to {MaxExtraMinutes} minutes.", "extraMin")
            If a.ExtraMin Mod 5 <> 0 Then Return Result.Fail("Use 5-minute steps (0, 5, 10…).", "extraMin")
            Return Result.Success()
        End Function

        Public Function SaveAddon(session As SessionUser, a As Addon) As Result(Of Integer)
            Dim allowed = Permissions.Check(session, Permission.ManageServices)
            If Not allowed.Ok Then Return Result(Of Integer).Fail(allowed.Message)
            Dim v = ValidateAddon(a)
            If Not v.Ok Then Return Result(Of Integer).Fail(v.Message, v.Field)
            Dim clean As New Addon With {.AddonId = a.AddonId, .Name = a.Name.Trim(), .UnitLabel = a.UnitLabel.Trim(), .Price = a.Price, .ExtraMin = a.ExtraMin, .IsActive = a.IsActive}
            Dim isNew = a.AddonId <= 0
            If _repo.AddonNameTaken(clean.Name, If(isNew, CType(Nothing, Integer?), a.AddonId)) Then
                Return Result(Of Integer).Fail("Another add-on already has this name.", "name")
            End If
            Dim details = $"{clean.Name} · {Validators.FormatMoney(clean.Price)} · +{clean.ExtraMin} min"
            If isNew Then
                Dim id = _repo.InsertAddon(clean, Entry(session, AuditActions.AddonCreated, "addons", Nothing, details))
                Return Result(Of Integer).Success(id, "Add-on added.")
            End If
            Dim stored = _repo.GetAddon(a.AddonId)
            If stored Is Nothing Then Return Result(Of Integer).Fail("That add-on no longer exists. Refresh the list.")
            clean.IsActive = stored.IsActive   ' only SetAddonActive changes it (v1.9)
            _repo.UpdateAddon(clean, Entry(session, AuditActions.AddonUpdated, "addons", a.AddonId, details))
            Return Result(Of Integer).Success(a.AddonId, "Add-on saved.")
        End Function

        Public Function SetAddonActive(session As SessionUser, addonId As Integer, active As Boolean) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageServices)
            If Not allowed.Ok Then Return allowed
            Dim a = _repo.GetAddon(addonId)
            If a Is Nothing Then Return Result.Fail("That add-on no longer exists. Refresh the list.")
            If a.IsActive = active Then Return Result.Success()
            _repo.SetAddonActive(addonId, active, Entry(session, If(active, AuditActions.AddonActivated, AuditActions.AddonDeactivated), "addons", addonId, a.Name))
            Return Result.Success(If(active, $"{a.Name} is available again.", $"{a.Name} deactivated."))
        End Function

        Friend Shared Function Entry(session As SessionUser, action As String, entity As String, id As Integer?, details As String) As AuditEntry
            Return New AuditEntry With {.UserId = session.UserId, .Action = action, .Entity = entity, .EntityId = id, .Details = details}
        End Function

    End Class

End Namespace
