Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models
Imports MySqlConnector

Namespace Data

    ''' <summary>Studio profile, business hours and the first-run setup write.</summary>
    Public NotInheritable Class StudioRepository
        Implements IStudioRepository, ISetupRepository

        Private ReadOnly _db As Db

        Public Sub New(db As Db)
            _db = db
        End Sub

        Public Function GetProfile() As StudioProfile Implements IStudioRepository.GetProfile
            Const sql As String =
                "SELECT studio_name, address, contact_no, email, ref_prefix, slot_step_min, buffer_min, idle_lock_min, last_backup_at " &
                "FROM studio_profile WHERE profile_id = 1"
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, sql)
                    Using r = cmd.ExecuteReader()
                        If Not r.Read() Then Return Nothing
                        Return New StudioProfile With {
                            .StudioName = Db.GetString(r, "studio_name"),
                            .Address = Db.GetString(r, "address"),
                            .ContactNo = Db.GetString(r, "contact_no"),
                            .Email = Db.GetString(r, "email"),
                            .RefPrefix = Db.GetString(r, "ref_prefix"),
                            .SlotStepMin = Db.GetInt(r, "slot_step_min"),
                            .BufferMin = Db.GetInt(r, "buffer_min"),
                            .IdleLockMin = Db.GetInt(r, "idle_lock_min"),
                            .LastBackupAt = Db.GetDateTime(r, "last_backup_at")
                        }
                    End Using
                End Using
            End Using
        End Function

        Public Function GetHours() As List(Of BusinessHour) Implements IStudioRepository.GetHours
            Dim list As New List(Of BusinessHour)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "SELECT weekday, opens_at, closes_at, is_closed FROM business_hours ORDER BY weekday")
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            list.Add(New BusinessHour(
                                Db.GetInt(r, "weekday"),
                                Db.GetTime(r, "opens_at").GetValueOrDefault(),
                                Db.GetTime(r, "closes_at").GetValueOrDefault(),
                                Db.GetBool(r, "is_closed")))
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

        Public Function HasActiveOwner() As Boolean Implements ISetupRepository.HasActiveOwner
            Using conn = _db.Open()
                Return UserRepository.CountActiveOwners(conn, Nothing) > 0
            End Using
        End Function

        Public Function CompleteSetup(profile As StudioProfile, hours As IList(Of BusinessHour), owner As AppUser) As Integer Implements ISetupRepository.CompleteSetup
            Return _db.InTransaction(
                Function(conn, tx)
                    ' Lock the users table's owner rows so two PCs running the wizard at once can't both create an Owner.
                    Using lockCmd = Db.Command(conn, "SELECT user_id FROM users WHERE role = 'OWNER' FOR UPDATE", tx)
                        Using r = lockCmd.ExecuteReader()
                            While r.Read()
                            End While
                        End Using
                    End Using
                    If UserRepository.CountActiveOwners(conn, tx) > 0 Then
                        Throw New InvalidOperationException("Setup has already been completed on another PC.")
                    End If

                    SaveProfile(conn, tx, profile)
                    SaveHours(conn, tx, hours)
                    Dim ownerId = UserRepository.Insert(conn, tx, owner)
                    AuditRepository.Insert(conn, tx, New AuditEntry With {
                        .UserId = ownerId,
                        .Action = AuditActions.SetupCompleted,
                        .Entity = "studio_profile",
                        .EntityId = 1,
                        .Details = "Studio '" & profile.StudioName & "' set up; Owner account '" & owner.Username & "' created."
                    })
                    Return ownerId
                End Function)
        End Function

        Private Shared Sub SaveProfile(conn As MySqlConnection, tx As MySqlTransaction, p As StudioProfile)
            Const sql As String =
                "INSERT INTO studio_profile (profile_id, studio_name, address, contact_no, email, ref_prefix, slot_step_min, buffer_min, idle_lock_min) " &
                "VALUES (1, @n, @a, @c, @e, @p, @s, @b, @i) " &
                "ON DUPLICATE KEY UPDATE studio_name = VALUES(studio_name), address = VALUES(address), contact_no = VALUES(contact_no), " &
                "email = VALUES(email), ref_prefix = VALUES(ref_prefix), slot_step_min = VALUES(slot_step_min), " &
                "buffer_min = VALUES(buffer_min), idle_lock_min = VALUES(idle_lock_min)"
            Using cmd = Db.Command(conn, sql, tx)
                Db.Param(cmd, "@n", p.StudioName)
                Db.Param(cmd, "@a", p.Address)
                Db.Param(cmd, "@c", p.ContactNo)
                Db.Param(cmd, "@e", p.Email)
                Db.Param(cmd, "@p", p.RefPrefix)
                Db.Param(cmd, "@s", p.SlotStepMin)
                Db.Param(cmd, "@b", p.BufferMin)
                Db.Param(cmd, "@i", p.IdleLockMin)
                cmd.ExecuteNonQuery()
            End Using
        End Sub

        Private Shared Sub SaveHours(conn As MySqlConnection, tx As MySqlTransaction, hours As IList(Of BusinessHour))
            Const sql As String =
                "INSERT INTO business_hours (weekday, opens_at, closes_at, is_closed) VALUES (@w, @o, @c, @x) " &
                "ON DUPLICATE KEY UPDATE opens_at = VALUES(opens_at), closes_at = VALUES(closes_at), is_closed = VALUES(is_closed)"
            For Each h In hours
                Using cmd = Db.Command(conn, sql, tx)
                    Db.Param(cmd, "@w", h.Weekday)
                    Db.Param(cmd, "@o", If(h.IsClosed, Nothing, CObj(h.OpensAt)))
                    Db.Param(cmd, "@c", If(h.IsClosed, Nothing, CObj(h.ClosesAt)))
                    Db.Param(cmd, "@x", h.IsClosed)
                    cmd.ExecuteNonQuery()
                End Using
            Next
        End Sub

    End Class

End Namespace
