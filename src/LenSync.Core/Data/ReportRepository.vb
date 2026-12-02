Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models
Imports MySqlConnector

Namespace Data

    ''' <summary>
    ''' Read-only queries behind the six reports (PLAN.md §6.6). Parameterized, and GROUP BY-safe for MySQL 8's
    ''' ONLY_FULL_GROUP_BY. Ranges are [from, to); a Nothing bound is open.
    ''' </summary>
    Public NotInheritable Class ReportRepository
        Implements IReportRepository

        Private ReadOnly _db As Db

        Public Sub New(db As Db)
            _db = db
        End Sub

        Private Shared Sub RangeParams(cmd As MySqlCommand, fromDate As DateTime?, toDate As DateTime?, clientId As Integer?)
            Db.Param(cmd, "@f", If(fromDate.HasValue, CObj(fromDate.Value), Nothing))
            Db.Param(cmd, "@t", If(toDate.HasValue, CObj(toDate.Value), Nothing))
            Db.Param(cmd, "@c", If(clientId.HasValue, CObj(clientId.Value), Nothing))
        End Sub

        Public Function Appointments(fromDate As DateTime?, toDate As DateTime?, clientId As Integer?) As List(Of ReportAppointment) Implements IReportRepository.Appointments
            ' The latest move to Cancelled says when and by whom (two small correlated lookups on an indexed column).
            Const sql As String =
                "SELECT a.appointment_id, a.ref_code, a.client_id, c.full_name AS client_name, c.mobile_no, pk.name AS package_name, " &
                "       ph.full_name AS photographer_name, a.pax_count, a.start_at, a.end_at, a.status, a.notes, a.cancel_reason, " &
                "       (SELECT l.changed_at FROM appointment_status_log l WHERE l.appointment_id = a.appointment_id AND l.to_status = 'CANCELLED' ORDER BY l.log_id DESC LIMIT 1) AS cancelled_at, " &
                "       (SELECT u.full_name FROM appointment_status_log l JOIN users u ON u.user_id = l.changed_by " &
                "         WHERE l.appointment_id = a.appointment_id AND l.to_status = 'CANCELLED' ORDER BY l.log_id DESC LIMIT 1) AS cancelled_by " &
                "FROM appointments a " &
                "JOIN clients c ON c.client_id = a.client_id " &
                "JOIN packages pk ON pk.package_id = a.package_id " &
                "LEFT JOIN photographers ph ON ph.photographer_id = a.photographer_id " &
                "WHERE (@f IS NULL OR a.start_at >= @f) AND (@t IS NULL OR a.start_at < @t) AND (@c IS NULL OR a.client_id = @c) " &
                "ORDER BY a.start_at, a.appointment_id"
            Dim list As New List(Of ReportAppointment)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, sql)
                    RangeParams(cmd, fromDate, toDate, clientId)
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            list.Add(New ReportAppointment With {
                                .AppointmentId = Db.GetInt(r, "appointment_id"),
                                .RefCode = Db.GetString(r, "ref_code"),
                                .ClientId = Db.GetInt(r, "client_id"),
                                .ClientName = Db.GetString(r, "client_name"),
                                .MobileNo = Db.GetString(r, "mobile_no"),
                                .PackageName = Db.GetString(r, "package_name"),
                                .PhotographerName = Db.GetString(r, "photographer_name"),
                                .PaxCount = Db.GetInt(r, "pax_count"),
                                .StartAt = Db.GetDateTime(r, "start_at").GetValueOrDefault(),
                                .EndAt = Db.GetDateTime(r, "end_at").GetValueOrDefault(),
                                .Status = StatusCodes.FromDb(Db.GetString(r, "status")),
                                .Notes = Db.GetString(r, "notes"),
                                .CancelReason = Db.GetString(r, "cancel_reason"),
                                .CancelledAt = Db.GetDateTime(r, "cancelled_at"),
                                .CancelledBy = Db.GetString(r, "cancelled_by")})
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

        Public Function AddonLines(fromDate As DateTime?, toDate As DateTime?, clientId As Integer?) As List(Of ReportAddonLine) Implements IReportRepository.AddonLines
            Const sql As String =
                "SELECT aa.appointment_id, ad.name, aa.qty " &
                "FROM appointment_addons aa " &
                "JOIN appointments a ON a.appointment_id = aa.appointment_id " &
                "JOIN addons ad ON ad.addon_id = aa.addon_id " &
                "WHERE (@f IS NULL OR a.start_at >= @f) AND (@t IS NULL OR a.start_at < @t) AND (@c IS NULL OR a.client_id = @c) " &
                "ORDER BY aa.appointment_id, ad.name"
            Dim list As New List(Of ReportAddonLine)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, sql)
                    RangeParams(cmd, fromDate, toDate, clientId)
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            list.Add(New ReportAddonLine With {
                                .AppointmentId = Db.GetInt(r, "appointment_id"),
                                .AddonName = Db.GetString(r, "name"),
                                .Qty = Db.GetInt(r, "qty")})
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

        Public Function Clients(includeArchived As Boolean, clientId As Integer?) As List(Of ReportClient) Implements IReportRepository.Clients
            Const sql As String =
                "SELECT c.client_id, c.full_name, c.mobile_no, c.email, c.social_handle, c.is_archived, " &
                "       COALESCE(s.booked, 0) AS booked, COALESCE(s.completed, 0) AS completed, COALESCE(s.cancelled, 0) AS cancelled, s.last_visit " &
                "FROM clients c " &
                "LEFT JOIN (SELECT client_id, " &
                "                  SUM(CASE WHEN status IN ('PENDING','CONFIRMED','CHECKED_IN','COMPLETED') THEN 1 ELSE 0 END) AS booked, " &
                "                  SUM(CASE WHEN status = 'COMPLETED' THEN 1 ELSE 0 END) AS completed, " &
                "                  SUM(CASE WHEN status = 'CANCELLED' THEN 1 ELSE 0 END) AS cancelled, " &
                "                  MAX(CASE WHEN status = 'COMPLETED' THEN start_at END) AS last_visit " &
                "           FROM appointments GROUP BY client_id) s ON s.client_id = c.client_id " &
                "WHERE (@all = 1 OR c.is_archived = 0 OR c.client_id = @c) AND (@c IS NULL OR c.client_id = @c) " &
                "ORDER BY c.full_name, c.client_id"
            Dim list As New List(Of ReportClient)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, sql)
                    Db.Param(cmd, "@all", If(includeArchived, 1, 0))
                    Db.Param(cmd, "@c", If(clientId.HasValue, CObj(clientId.Value), Nothing))
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            list.Add(New ReportClient With {
                                .ClientId = Db.GetInt(r, "client_id"),
                                .FullName = Db.GetString(r, "full_name"),
                                .MobileNo = Db.GetString(r, "mobile_no"),
                                .Email = Db.GetString(r, "email"),
                                .SocialHandle = Db.GetString(r, "social_handle"),
                                .IsArchived = Db.GetBool(r, "is_archived"),
                                .Booked = Db.GetInt(r, "booked"),
                                .Completed = Db.GetInt(r, "completed"),
                                .Cancelled = Db.GetInt(r, "cancelled"),
                                .LastVisit = Db.GetDateTime(r, "last_visit")})
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

        Public Function Activity(fromDate As DateTime, toDate As DateTime, userId As Integer?, limit As Integer) As List(Of ReportActivity) Implements IReportRepository.Activity
            Const sql As String =
                "SELECT al.created_at, u.full_name, al.action, al.entity, al.entity_id, al.details " &
                "FROM audit_log al LEFT JOIN users u ON u.user_id = al.user_id " &
                "WHERE al.created_at >= @f AND al.created_at < @t AND (@u IS NULL OR al.user_id = @u) " &
                "ORDER BY al.created_at, al.audit_id LIMIT @n"
            Dim list As New List(Of ReportActivity)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, sql)
                    Db.Param(cmd, "@f", fromDate)
                    Db.Param(cmd, "@t", toDate)
                    Db.Param(cmd, "@u", If(userId.HasValue, CObj(userId.Value), Nothing))
                    Db.Param(cmd, "@n", Math.Max(1, limit))
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            Dim eid = r.GetOrdinal("entity_id")
                            list.Add(New ReportActivity With {
                                .CreatedAt = Db.GetDateTime(r, "created_at").GetValueOrDefault(),
                                .UserName = Db.GetString(r, "full_name"),
                                .Action = Db.GetString(r, "action"),
                                .Entity = Db.GetString(r, "entity"),
                                .EntityId = If(r.IsDBNull(eid), CType(Nothing, Integer?), Convert.ToInt32(r.GetValue(eid))),
                                .Details = Db.GetString(r, "details")})
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

    End Class

End Namespace
