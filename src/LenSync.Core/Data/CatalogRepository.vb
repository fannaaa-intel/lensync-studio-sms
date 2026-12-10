Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models
Imports MySqlConnector

Namespace Data

    ''' <summary>Packages and add-ons. Deactivated, never deleted (CLAUDE.md).</summary>
    Public NotInheritable Class CatalogRepository
        Implements ICatalogRepository

        Private ReadOnly _db As Db

        Public Sub New(db As Db)
            _db = db
        End Sub

        ' The photo itself never comes with a list (up to 1 MB each); has_photo says whether one is stored.
        Private Const PackageColumns As String =
            "SELECT package_id, name, category, base_price, duration_min, pax_included, pax_max, backdrops_included, prints_included, " &
            "enhanced_photos, raw_softcopy, description, is_active, (photo IS NOT NULL) AS has_photo FROM packages "

        Private Const AddonColumns As String =
            "SELECT addon_id, name, unit_label, price, extra_min, is_active FROM addons "

        ' ---------------------------------------------------------------- packages
        Public Function ListPackages(includeInactive As Boolean) As List(Of Package) Implements ICatalogRepository.ListPackages
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, PackageColumns & "WHERE (@all = 1 OR is_active = 1) ORDER BY is_active DESC, base_price, name")
                    Db.Param(cmd, "@all", If(includeInactive, 1, 0))
                    Return ReadPackages(cmd)
                End Using
            End Using
        End Function

        Public Function GetPackage(packageId As Integer) As Package Implements ICatalogRepository.GetPackage
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, PackageColumns & "WHERE package_id = @id")
                    Db.Param(cmd, "@id", packageId)
                    Return ReadPackages(cmd).FirstOrDefault()
                End Using
            End Using
        End Function

        Public Function PackageNameTaken(name As String, excludeId As Integer?) As Boolean Implements ICatalogRepository.PackageNameTaken
            Return NameTaken("packages", "package_id", name, excludeId)
        End Function

        Public Function InsertPackage(p As Package, audit As AuditEntry) As Integer Implements ICatalogRepository.InsertPackage
            Dim newId = 0
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Const sql As String =
                        "INSERT INTO packages (name, category, base_price, duration_min, pax_included, pax_max, backdrops_included, prints_included, " &
                        "enhanced_photos, raw_softcopy, description, is_active, photo) " &
                        "VALUES (@n, @c, @p, @d, @x, @mx, @b, @pr, @en, @raw, @ds, @a, @ph)"
                    Using cmd = Db.Command(conn, sql, tx)
                        AddPackage(cmd, p)
                        Db.Param(cmd, "@ph", If(p.PhotoChanged, p.Photo, Nothing))
                        cmd.ExecuteNonQuery()
                        newId = CInt(cmd.LastInsertedId)
                    End Using
                    If audit IsNot Nothing Then audit.EntityId = newId
                End Sub, audit)
            Return newId
        End Function

        Public Sub UpdatePackage(p As Package, audit As AuditEntry) Implements ICatalogRepository.UpdatePackage
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    ' The photo column is written only when the photo was chosen or removed in this edit.
                    Dim sql As String =
                        "UPDATE packages SET name = @n, category = @c, base_price = @p, duration_min = @d, pax_included = @x, pax_max = @mx, " &
                        "backdrops_included = @b, prints_included = @pr, enhanced_photos = @en, raw_softcopy = @raw, description = @ds, is_active = @a" &
                        If(p.PhotoChanged, ", photo = @ph", "") & " WHERE package_id = @id"
                    Using cmd = Db.Command(conn, sql, tx)
                        AddPackage(cmd, p)
                        If p.PhotoChanged Then Db.Param(cmd, "@ph", p.Photo)
                        Db.Param(cmd, "@id", p.PackageId)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        Public Sub SetPackageActive(packageId As Integer, active As Boolean, audit As AuditEntry) Implements ICatalogRepository.SetPackageActive
            SetActive("packages", "package_id", packageId, active, audit)
        End Sub

        Private Shared Sub AddPackage(cmd As MySqlCommand, p As Package)
            Db.Param(cmd, "@n", p.Name)
            Db.Param(cmd, "@c", p.Category)
            Db.Param(cmd, "@p", p.BasePrice)
            Db.Param(cmd, "@d", p.DurationMin)
            Db.Param(cmd, "@x", p.PaxIncluded)
            Db.Param(cmd, "@mx", If(p.PaxMax.HasValue, CObj(p.PaxMax.Value), Nothing))
            Db.Param(cmd, "@b", p.BackdropsIncluded)
            Db.Param(cmd, "@pr", p.PrintsIncluded)
            Db.Param(cmd, "@en", p.EnhancedPhotos)
            Db.Param(cmd, "@raw", p.RawSoftcopy)
            Db.Param(cmd, "@ds", p.Description)
            Db.Param(cmd, "@a", p.IsActive)
        End Sub

        Public Function GetPackagePhoto(packageId As Integer) As Byte() Implements ICatalogRepository.GetPackagePhoto
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "SELECT photo FROM packages WHERE package_id = @id")
                    Db.Param(cmd, "@id", packageId)
                    Return TryCast(cmd.ExecuteScalar(), Byte())
                End Using
            End Using
        End Function

        Public Function ListPackagePhotos() As Dictionary(Of Integer, Byte()) Implements ICatalogRepository.ListPackagePhotos
            Dim map As New Dictionary(Of Integer, Byte())
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "SELECT package_id, photo FROM packages WHERE photo IS NOT NULL")
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            map(Db.GetInt(r, "package_id")) = DirectCast(r.GetValue(1), Byte())
                        End While
                    End Using
                End Using
            End Using
            Return map
        End Function

        Private Shared Function ReadPackages(cmd As MySqlCommand) As List(Of Package)
            Dim list As New List(Of Package)
            Using r = cmd.ExecuteReader()
                While r.Read()
                    Dim mx = r.GetOrdinal("pax_max")
                    list.Add(New Package With {
                        .PackageId = Db.GetInt(r, "package_id"),
                        .Name = Db.GetString(r, "name"),
                        .Category = Db.GetString(r, "category"),
                        .BasePrice = r.GetDecimal(r.GetOrdinal("base_price")),
                        .DurationMin = Db.GetInt(r, "duration_min"),
                        .PaxIncluded = Db.GetInt(r, "pax_included"),
                        .PaxMax = If(r.IsDBNull(mx), CType(Nothing, Integer?), Convert.ToInt32(r.GetValue(mx))),
                        .BackdropsIncluded = Db.GetInt(r, "backdrops_included"),
                        .PrintsIncluded = Db.GetInt(r, "prints_included"),
                        .EnhancedPhotos = Db.GetInt(r, "enhanced_photos"),
                        .RawSoftcopy = Db.GetBool(r, "raw_softcopy"),
                        .Description = Db.GetString(r, "description"),
                        .IsActive = Db.GetBool(r, "is_active"),
                        .HasPhoto = Db.GetBool(r, "has_photo")
                    })
                End While
            End Using
            Return list
        End Function

        ' ---------------------------------------------------------------- add-ons
        Public Function ListAddons(includeInactive As Boolean) As List(Of Addon) Implements ICatalogRepository.ListAddons
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, AddonColumns & "WHERE (@all = 1 OR is_active = 1) ORDER BY is_active DESC, name")
                    Db.Param(cmd, "@all", If(includeInactive, 1, 0))
                    Return ReadAddons(cmd)
                End Using
            End Using
        End Function

        Public Function GetAddon(addonId As Integer) As Addon Implements ICatalogRepository.GetAddon
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, AddonColumns & "WHERE addon_id = @id")
                    Db.Param(cmd, "@id", addonId)
                    Return ReadAddons(cmd).FirstOrDefault()
                End Using
            End Using
        End Function

        Public Function AddonNameTaken(name As String, excludeId As Integer?) As Boolean Implements ICatalogRepository.AddonNameTaken
            Return NameTaken("addons", "addon_id", name, excludeId)
        End Function

        Public Function InsertAddon(a As Addon, audit As AuditEntry) As Integer Implements ICatalogRepository.InsertAddon
            Dim newId = 0
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "INSERT INTO addons (name, unit_label, price, extra_min, is_active) VALUES (@n, @u, @p, @m, @a)", tx)
                        AddAddon(cmd, a)
                        cmd.ExecuteNonQuery()
                        newId = CInt(cmd.LastInsertedId)
                    End Using
                    If audit IsNot Nothing Then audit.EntityId = newId
                End Sub, audit)
            Return newId
        End Function

        Public Sub UpdateAddon(a As Addon, audit As AuditEntry) Implements ICatalogRepository.UpdateAddon
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "UPDATE addons SET name = @n, unit_label = @u, price = @p, extra_min = @m, is_active = @a WHERE addon_id = @id", tx)
                        AddAddon(cmd, a)
                        Db.Param(cmd, "@id", a.AddonId)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        Public Sub SetAddonActive(addonId As Integer, active As Boolean, audit As AuditEntry) Implements ICatalogRepository.SetAddonActive
            SetActive("addons", "addon_id", addonId, active, audit)
        End Sub

        Private Shared Sub AddAddon(cmd As MySqlCommand, a As Addon)
            Db.Param(cmd, "@n", a.Name)
            Db.Param(cmd, "@u", a.UnitLabel)
            Db.Param(cmd, "@p", a.Price)
            Db.Param(cmd, "@m", a.ExtraMin)
            Db.Param(cmd, "@a", a.IsActive)
        End Sub

        Private Shared Function ReadAddons(cmd As MySqlCommand) As List(Of Addon)
            Dim list As New List(Of Addon)
            Using r = cmd.ExecuteReader()
                While r.Read()
                    list.Add(New Addon With {
                        .AddonId = Db.GetInt(r, "addon_id"),
                        .Name = Db.GetString(r, "name"),
                        .UnitLabel = Db.GetString(r, "unit_label"),
                        .Price = r.GetDecimal(r.GetOrdinal("price")),
                        .ExtraMin = Db.GetInt(r, "extra_min"),
                        .IsActive = Db.GetBool(r, "is_active")
                    })
                End While
            End Using
            Return list
        End Function

        ' ---------------------------------------------------------------- shared
        ' Table and key names below are fixed strings from this class, never user input.
        Private Function NameTaken(table As String, key As String, name As String, excludeId As Integer?) As Boolean
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, $"SELECT COUNT(*) FROM {table} WHERE name = @n AND (@x IS NULL OR {key} <> @x)")
                    Db.Param(cmd, "@n", name)
                    Db.Param(cmd, "@x", If(excludeId.HasValue, CObj(excludeId.Value), Nothing))
                    Return Convert.ToInt32(cmd.ExecuteScalar()) > 0
                End Using
            End Using
        End Function

        Private Sub SetActive(table As String, key As String, id As Integer, active As Boolean, audit As AuditEntry)
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, $"UPDATE {table} SET is_active = @a WHERE {key} = @id", tx)
                        Db.Param(cmd, "@a", active)
                        Db.Param(cmd, "@id", id)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

    End Class

End Namespace
