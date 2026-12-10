Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models
Imports MySqlConnector

Namespace Data

    Public NotInheritable Class ClientRepository
        Implements IClientRepository

        Private ReadOnly _db As Db

        Public Sub New(db As Db)
            _db = db
        End Sub

        ''' <summary>
        ''' Live search by name, Messenger name or mobile digits. Counts come from one grouped subquery
        ''' (ONLY_FULL_GROUP_BY-safe): sessions = completed, cancelled, last visit = latest completed.
        ''' </summary>
        Public Function Search(text As String, includeArchived As Boolean, limit As Integer) As List(Of ClientListItem) Implements IClientRepository.Search
            Dim q = If(text, String.Empty).Trim()
            Dim digits = New String(q.Where(Function(ch) Char.IsDigit(ch)).ToArray())
            ' "0917 555" and "+63 917" both search the stored 09… form.
            If digits.StartsWith("63", StringComparison.Ordinal) AndAlso q.TrimStart().StartsWith("+", StringComparison.Ordinal) Then digits = "0" & digits.Substring(2)
            Dim sql =
                "SELECT c.client_id, c.full_name, c.mobile_no, c.social_handle, c.is_archived, " &
                "       COALESCE(s.sessions, 0) AS sessions, COALESCE(s.cancelled, 0) AS cancelled, s.last_visit " &
                "FROM clients c " &
                "LEFT JOIN (SELECT client_id, " &
                "                  SUM(status IN ('PENDING','COMPLETED')) AS sessions, " &
                "                  SUM(status = 'CANCELLED') AS cancelled, " &
                "                  MAX(CASE WHEN status = 'COMPLETED' THEN start_at END) AS last_visit " &
                "           FROM appointments GROUP BY client_id) s ON s.client_id = c.client_id " &
                "WHERE (@all = 1 OR c.is_archived = 0) "
            If q.Length > 0 Then
                sql &= "AND (c.full_name LIKE @q OR c.social_handle LIKE @q" & If(digits.Length >= 3, " OR c.mobile_no LIKE @m", "") & ") "
            End If
            sql &= "ORDER BY c.is_archived, c.full_name LIMIT @n"
            Dim list As New List(Of ClientListItem)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, sql)
                    Db.Param(cmd, "@all", If(includeArchived, 1, 0))
                    Db.Param(cmd, "@q", Db.LikeContains(q))
                    Db.Param(cmd, "@m", Db.LikeContains(digits))
                    Db.Param(cmd, "@n", Math.Max(1, limit))
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            list.Add(New ClientListItem With {
                                .ClientId = Db.GetInt(r, "client_id"),
                                .FullName = Db.GetString(r, "full_name"),
                                .MobileNo = Db.GetString(r, "mobile_no"),
                                .SocialHandle = Db.GetString(r, "social_handle"),
                                .IsArchived = Db.GetBool(r, "is_archived"),
                                .Sessions = Db.GetInt(r, "sessions"),
                                .Cancelled = Db.GetInt(r, "cancelled"),
                                .LastVisit = Db.GetDateTime(r, "last_visit")
                            })
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

        Public Function GetById(clientId As Integer) As Client Implements IClientRepository.GetById
            Using conn = _db.Open()
                Return ReadClient(conn, "WHERE client_id = @id", Sub(cmd) Db.Param(cmd, "@id", clientId))
            End Using
        End Function

        Public Function FindByMobile(mobileNo As String, excludeId As Integer?) As Client Implements IClientRepository.FindByMobile
            Using conn = _db.Open()
                Return ReadClient(conn, "WHERE mobile_no = @m AND (@x IS NULL OR client_id <> @x) ORDER BY is_archived, client_id",
                                  Sub(cmd)
                                      Db.Param(cmd, "@m", mobileNo)
                                      Db.Param(cmd, "@x", If(excludeId.HasValue, CObj(excludeId.Value), Nothing))
                                  End Sub)
            End Using
        End Function

        Private Shared Sub ReadHistory(conn As MySqlConnection, sql As String, clientId As Integer, into As List(Of ClientHistoryItem))
            Using cmd = Db.Command(conn, sql)
                Db.Param(cmd, "@id", clientId)
                Using r = cmd.ExecuteReader()
                    While r.Read()
                        into.Add(New ClientHistoryItem With {
                            .AppointmentId = Db.GetInt(r, "appointment_id"),
                            .RefCode = Db.GetString(r, "ref_code"),
                            .PackageName = Db.GetString(r, "package_name"),
                            .StartAt = Db.GetDateTime(r, "start_at").GetValueOrDefault(),
                            .EndAt = Db.GetDateTime(r, "end_at").GetValueOrDefault(),
                            .Status = StatusCodes.FromDb(Db.GetString(r, "status"))
                        })
                    End While
                End Using
            End Using
        End Sub

        Public Function GetProfile(clientId As Integer, now As DateTime) As ClientProfile Implements IClientRepository.GetProfile
            Using conn = _db.Open()
                Dim c = ReadClient(conn, "WHERE client_id = @id", Sub(cmd) Db.Param(cmd, "@id", clientId))
                If c Is Nothing Then Return Nothing
                Dim p As New ClientProfile With {.Client = c}
                Const histSql As String =
                    "SELECT a.appointment_id, a.ref_code, a.start_at, a.end_at, a.status, pk.name AS package_name " &
                    "FROM appointments a JOIN packages pk ON pk.package_id = a.package_id " &
                    "WHERE a.client_id = @id ORDER BY a.start_at DESC LIMIT 50"
                ReadHistory(conn, histSql, clientId, p.History)
                ' Every day the client actually came (v1.7 "Visits"); the cap only guards against a runaway list.
                Const visitSql As String =
                    "SELECT a.appointment_id, a.ref_code, a.start_at, a.end_at, a.status, pk.name AS package_name " &
                    "FROM appointments a JOIN packages pk ON pk.package_id = a.package_id " &
                    "WHERE a.client_id = @id AND a.status = 'COMPLETED' ORDER BY a.start_at DESC LIMIT 500"
                ReadHistory(conn, visitSql, clientId, p.Visits)
                ' v1.7 fix: "sessions" used to count Completed only, so a new booking (Pending) showed 0 sessions.
                ' Real sessions are Pending + Completed; Cancelled and Rescheduled rows are not sessions.
                Const statSql As String =
                    "SELECT COALESCE(SUM(status IN ('PENDING','COMPLETED')), 0) AS sessions, " &
                    "       COALESCE(SUM(status = 'COMPLETED'), 0) AS completed, " &
                    "       COALESCE(SUM(status = 'CANCELLED'), 0) AS cancelled, " &
                    "       COALESCE(SUM(status = 'PENDING' AND start_at >= @now), 0) AS upcoming " &
                    "FROM appointments WHERE client_id = @id"
                Using cmd = Db.Command(conn, statSql)
                    Db.Param(cmd, "@id", clientId)
                    Db.Param(cmd, "@now", now)
                    Using r = cmd.ExecuteReader()
                        If r.Read() Then
                            p.Sessions = Db.GetInt(r, "sessions")
                            p.Completed = Db.GetInt(r, "completed")
                            p.Cancelled = Db.GetInt(r, "cancelled")
                            p.Upcoming = Db.GetInt(r, "upcoming")
                        End If
                    End Using
                End Using
                Return p
            End Using
        End Function

        Public Function Insert(c As Client, createdBy As Integer, audit As AuditEntry) As Integer Implements IClientRepository.Insert
            Dim newId = 0
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "INSERT INTO clients (full_name, mobile_no, email, social_handle, notes, created_by) VALUES (@n, @m, @e, @s, @o, @by)", tx)
                        AddFields(cmd, c)
                        Db.Param(cmd, "@by", createdBy)
                        cmd.ExecuteNonQuery()
                        newId = CInt(cmd.LastInsertedId)
                    End Using
                    If audit IsNot Nothing Then audit.EntityId = newId
                End Sub, audit)
            Return newId
        End Function

        Public Sub Update(c As Client, audit As AuditEntry) Implements IClientRepository.Update
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "UPDATE clients SET full_name = @n, mobile_no = @m, email = @e, social_handle = @s, notes = @o WHERE client_id = @id", tx)
                        AddFields(cmd, c)
                        Db.Param(cmd, "@id", c.ClientId)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        Public Sub SetArchived(clientId As Integer, archived As Boolean, audit As AuditEntry) Implements IClientRepository.SetArchived
            _db.WriteWithAudit(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "UPDATE clients SET is_archived = @a WHERE client_id = @id", tx)
                        Db.Param(cmd, "@a", archived)
                        Db.Param(cmd, "@id", clientId)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        Private Shared Sub AddFields(cmd As MySqlCommand, c As Client)
            Db.Param(cmd, "@n", c.FullName)
            Db.Param(cmd, "@m", c.MobileNo)
            Db.Param(cmd, "@e", c.Email)
            Db.Param(cmd, "@s", c.SocialHandle)
            Db.Param(cmd, "@o", c.Notes)
        End Sub

        Private Shared Function ReadClient(conn As MySqlConnection, where As String, bind As Action(Of MySqlCommand)) As Client
            Using cmd = Db.Command(conn, "SELECT client_id, full_name, mobile_no, email, social_handle, notes, is_archived, created_at FROM clients " & where & " LIMIT 1")
                bind(cmd)
                Using r = cmd.ExecuteReader()
                    If Not r.Read() Then Return Nothing
                    Return New Client With {
                        .ClientId = Db.GetInt(r, "client_id"),
                        .FullName = Db.GetString(r, "full_name"),
                        .MobileNo = Db.GetString(r, "mobile_no"),
                        .Email = Db.GetString(r, "email"),
                        .SocialHandle = Db.GetString(r, "social_handle"),
                        .Notes = Db.GetString(r, "notes"),
                        .IsArchived = Db.GetBool(r, "is_archived"),
                        .CreatedAt = Db.GetDateTime(r, "created_at").GetValueOrDefault()
                    }
                End Using
            End Using
        End Function

    End Class

End Namespace
