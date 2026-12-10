Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models
Imports MySqlConnector

Namespace Data

    ''' <summary>Studio profile, business hours and the first-run setup write.</summary>
    Public NotInheritable Class StudioRepository
        Implements IStudioSettingsRepository, ISetupRepository

        Private ReadOnly _db As Db

        Public Sub New(db As Db)
            _db = db
        End Sub

        Public Function GetProfile() As StudioProfile Implements IStudioRepository.GetProfile
            Const sql As String =
                "SELECT studio_name, address, contact_no, email, ref_prefix, slot_step_min, buffer_min, idle_lock_min, last_backup_at, max_sessions_per_day, terms_text " &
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
                            .LastBackupAt = Db.GetDateTime(r, "last_backup_at"),
                            .MaxSessionsPerDay = Db.GetNullableInt(r, "max_sessions_per_day"),
                            .TermsText = Db.GetString(r, "terms_text")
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

        ' ---------------------------------------------------------------- settings (Sprint 2)
        Public Sub UpdateProfile(p As StudioProfile, audit As AuditEntry) Implements IStudioSettingsRepository.UpdateProfile
            _db.WriteWithAudit(Sub(conn As MySqlConnection, tx As MySqlTransaction) SaveProfile(conn, tx, p), audit)
        End Sub

        Public Function GetLogo() As Byte() Implements IStudioSettingsRepository.GetLogo
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "SELECT logo FROM studio_profile WHERE profile_id = 1")
                    Dim v = cmd.ExecuteScalar()
                    Return If(v Is Nothing OrElse TypeOf v Is DBNull, Nothing, DirectCast(v, Byte()))
                End Using
            End Using
        End Function

        Public Sub SaveLogo(png As Byte(), audit As AuditEntry) Implements IStudioSettingsRepository.SaveLogo
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "UPDATE studio_profile SET logo = @l WHERE profile_id = 1", tx)
                        Db.Param(cmd, "@l", png)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        Public Sub SaveHours(hours As IList(Of BusinessHour), audit As AuditEntry) Implements IStudioSettingsRepository.SaveHours
            _db.WriteWithAudit(Sub(conn As MySqlConnection, tx As MySqlTransaction) SaveHours(conn, tx, hours), audit)
        End Sub

        Public Function ListClosedDates(fromDate As DateTime?) As List(Of ClosedDate) Implements IStudioSettingsRepository.ListClosedDates
            Dim list As New List(Of ClosedDate)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "SELECT closed_date, reason FROM closed_dates WHERE (@f IS NULL OR closed_date >= @f) ORDER BY closed_date")
                    Db.Param(cmd, "@f", If(fromDate.HasValue, CObj(fromDate.Value.Date), Nothing))
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            list.Add(New ClosedDate With {.Date = r.GetDateTime(0), .Reason = Db.GetString(r, "reason")})
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

        Public Function ClosedDateExists(d As DateTime) As Boolean Implements IStudioSettingsRepository.ClosedDateExists
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "SELECT COUNT(*) FROM closed_dates WHERE closed_date = @d")
                    Db.Param(cmd, "@d", d.Date)
                    Return Convert.ToInt32(cmd.ExecuteScalar()) > 0
                End Using
            End Using
        End Function

        Public Sub AddClosedDate(cd As ClosedDate, audit As AuditEntry) Implements IStudioSettingsRepository.AddClosedDate
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "INSERT INTO closed_dates (closed_date, reason) VALUES (@d, @r)", tx)
                        Db.Param(cmd, "@d", cd.Date.Date)
                        Db.Param(cmd, "@r", cd.Reason)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        ''' <summary>Closed dates are calendar settings, not records, so removing one really deletes the row.</summary>
        Public Sub RemoveClosedDate(d As DateTime, audit As AuditEntry) Implements IStudioSettingsRepository.RemoveClosedDate
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "DELETE FROM closed_dates WHERE closed_date = @d", tx)
                        Db.Param(cmd, "@d", d.Date)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        ' ---------------------------------------------------------------- daily limits (v1.6)
        Public Sub SaveMaxSessionsPerDay(max As Integer?, audit As AuditEntry) Implements IStudioSettingsRepository.SaveMaxSessionsPerDay
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "UPDATE studio_profile SET max_sessions_per_day = @m WHERE profile_id = 1", tx)
                        Db.Param(cmd, "@m", If(max.HasValue, CObj(max.Value), Nothing))
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        Public Function ListDayLimits(fromDate As DateTime?) As List(Of DayLimit) Implements IStudioSettingsRepository.ListDayLimits
            Dim list As New List(Of DayLimit)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "SELECT limit_date, max_sessions, note FROM day_limits WHERE (@f IS NULL OR limit_date >= @f) ORDER BY limit_date")
                    Db.Param(cmd, "@f", If(fromDate.HasValue, CObj(fromDate.Value.Date), Nothing))
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            list.Add(New DayLimit With {.Date = r.GetDateTime(0), .MaxSessions = Db.GetInt(r, "max_sessions"), .Note = Db.GetString(r, "note")})
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

        ''' <summary>Adds the date's limit, or replaces the one it already has.</summary>
        Public Sub SaveDayLimit(limit As DayLimit, audit As AuditEntry) Implements IStudioSettingsRepository.SaveDayLimit
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "INSERT INTO day_limits (limit_date, max_sessions, note) VALUES (@d, @m, @n) " &
                                                "ON DUPLICATE KEY UPDATE max_sessions = VALUES(max_sessions), note = VALUES(note)", tx)
                        Db.Param(cmd, "@d", limit.Date.Date)
                        Db.Param(cmd, "@m", limit.MaxSessions)
                        Db.Param(cmd, "@n", limit.Note)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        ''' <summary>Date limits are calendar settings, not records, so removing one really deletes the row.</summary>
        Public Sub RemoveDayLimit(d As DateTime, audit As AuditEntry) Implements IStudioSettingsRepository.RemoveDayLimit
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "DELETE FROM day_limits WHERE limit_date = @d", tx)
                        Db.Param(cmd, "@d", d.Date)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        Public Sub MarkBackup(at As DateTime, audit As AuditEntry) Implements IStudioSettingsRepository.MarkBackup
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "UPDATE studio_profile SET last_backup_at = @at WHERE profile_id = 1", tx)
                        Db.Param(cmd, "@at", at)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        Private Shared Sub SaveProfile(conn As MySqlConnection, tx As MySqlTransaction, p As StudioProfile)
            Const sql As String =
                "INSERT INTO studio_profile (profile_id, studio_name, address, contact_no, email, ref_prefix, slot_step_min, buffer_min, idle_lock_min, terms_text) " &
                "VALUES (1, @n, @a, @c, @e, @p, @s, @b, @i, @t) " &
                "ON DUPLICATE KEY UPDATE studio_name = VALUES(studio_name), address = VALUES(address), contact_no = VALUES(contact_no), " &
                "email = VALUES(email), ref_prefix = VALUES(ref_prefix), slot_step_min = VALUES(slot_step_min), " &
                "buffer_min = VALUES(buffer_min), idle_lock_min = VALUES(idle_lock_min), terms_text = VALUES(terms_text)"
            Using cmd = Db.Command(conn, sql, tx)
                Db.Param(cmd, "@n", p.StudioName)
                Db.Param(cmd, "@a", p.Address)
                Db.Param(cmd, "@c", p.ContactNo)
                Db.Param(cmd, "@e", p.Email)
                Db.Param(cmd, "@p", p.RefPrefix)
                Db.Param(cmd, "@s", p.SlotStepMin)
                Db.Param(cmd, "@b", p.BufferMin)
                Db.Param(cmd, "@i", p.IdleLockMin)
                Db.Param(cmd, "@t", StudioTerms.Normalize(p.TermsText))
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
