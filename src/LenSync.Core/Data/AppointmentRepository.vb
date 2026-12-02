Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports MySqlConnector

Namespace Data

    ''' <summary>
    ''' Appointments in MariaDB/MySQL. Booking runs in one transaction that first locks the single
    ''' <c>studio_profile</c> row, so two PCs on the LAN can't book the same time at the same moment (PLAN.md §6.4).
    ''' </summary>
    Public NotInheritable Class AppointmentRepository
        Implements IAppointmentRepository

        Private Const ActiveStatuses As String = "('PENDING','CONFIRMED','CHECKED_IN')"
        Private ReadOnly _db As Db

        Public Sub New(db As Db)
            _db = db
        End Sub

        ' ---------------------------------------------------------------- schedule
        Public Function LoadSchedule(fromDate As DateTime, toDate As DateTime) As ScheduleSnapshot Implements IAppointmentRepository.LoadSchedule
            Using conn = _db.Open()
                Dim snap As New ScheduleSnapshot()
                Using cmd = Db.Command(conn, "SELECT slot_step_min, buffer_min FROM studio_profile WHERE profile_id = 1")
                    Using r = cmd.ExecuteReader()
                        If r.Read() Then
                            snap.SlotStepMin = Db.GetInt(r, "slot_step_min")
                            snap.BufferMin = Db.GetInt(r, "buffer_min")
                        End If
                    End Using
                End Using
                FillSchedule(conn, Nothing, snap, fromDate, toDate)
                Return snap
            End Using
        End Function

        ''' <summary>Hours, closed dates and active appointments for [from, to). The appointments are one query.</summary>
        Private Shared Sub FillSchedule(conn As MySqlConnection, tx As MySqlTransaction, snap As ScheduleSnapshot, fromDate As DateTime, toDate As DateTime)
            Using cmd = Db.Command(conn, "SELECT weekday, opens_at, closes_at, is_closed FROM business_hours ORDER BY weekday", tx)
                Using r = cmd.ExecuteReader()
                    While r.Read()
                        snap.Hours.Add(New BusinessHour(Db.GetInt(r, "weekday"), Db.GetTime(r, "opens_at").GetValueOrDefault(),
                                                        Db.GetTime(r, "closes_at").GetValueOrDefault(), Db.GetBool(r, "is_closed")))
                    End While
                End Using
            End Using
            Using cmd = Db.Command(conn, "SELECT closed_date, reason FROM closed_dates WHERE closed_date >= @f AND closed_date < @t ORDER BY closed_date", tx)
                Db.Param(cmd, "@f", fromDate.Date)
                Db.Param(cmd, "@t", toDate.Date)
                Using r = cmd.ExecuteReader()
                    While r.Read()
                        snap.ClosedDates.Add(New ClosedDate With {.Date = r.GetDateTime(0), .Reason = Db.GetString(r, "reason")})
                    End While
                End Using
            End Using
            Const busySql As String =
                "SELECT a.appointment_id, a.ref_code, c.full_name, a.start_at, a.end_at " &
                "FROM appointments a JOIN clients c ON c.client_id = a.client_id " &
                "WHERE a.status IN " & ActiveStatuses & " AND a.start_at < @t AND a.end_at > @f " &
                "ORDER BY a.start_at"
            Using cmd = Db.Command(conn, busySql, tx)
                Db.Param(cmd, "@f", fromDate)
                Db.Param(cmd, "@t", toDate)
                Using r = cmd.ExecuteReader()
                    While r.Read()
                        snap.Busy.Add(New BusyBlock With {
                            .AppointmentId = Db.GetInt(r, "appointment_id"),
                            .RefCode = Db.GetString(r, "ref_code"),
                            .ClientName = Db.GetString(r, "full_name"),
                            .StartAt = Db.GetDateTime(r, "start_at").GetValueOrDefault(),
                            .EndAt = Db.GetDateTime(r, "end_at").GetValueOrDefault()})
                    End While
                End Using
            End Using
        End Sub

        ' ---------------------------------------------------------------- booking
        Public Function Book(write As BookingWrite, validate As Func(Of ScheduleSnapshot, Result)) As Result(Of BookingOutcome) Implements IAppointmentRepository.Book
            Dim failure As Result = Nothing
            Dim outcome As BookingOutcome = Nothing
            Try
                _db.InTransaction(
                    Sub(conn As MySqlConnection, tx As MySqlTransaction)
                        ' 1. Lock the single studio row first. Every booking PC queues here, and the reads below see
                        '    everything committed by whoever held the lock before us.
                        Dim snap As New ScheduleSnapshot()
                        Dim prefix = "LS"
                        Using cmd = Db.Command(conn, "SELECT ref_prefix, slot_step_min, buffer_min FROM studio_profile WHERE profile_id = 1 FOR UPDATE", tx)
                            Using r = cmd.ExecuteReader()
                                If Not r.Read() Then Throw New InvalidOperationException("The studio profile is missing. Run the setup wizard.")
                                prefix = Db.GetString(r, "ref_prefix")
                                snap.SlotStepMin = Db.GetInt(r, "slot_step_min")
                                snap.BufferMin = Db.GetInt(r, "buffer_min")
                            End Using
                        End Using

                        ' 2. The row being edited or rescheduled must still be Pending or Confirmed.
                        Dim ownId = If(write.UpdateId, write.RescheduleFromId)
                        Dim ownStatus = AppointmentStatus.Pending
                        If ownId.HasValue Then
                            Using cmd = Db.Command(conn, "SELECT status FROM appointments WHERE appointment_id = @id FOR UPDATE", tx)
                                Db.Param(cmd, "@id", ownId.Value)
                                Dim st = TryCast(cmd.ExecuteScalar(), String)
                                If st Is Nothing Then
                                    failure = Result.Fail("That appointment no longer exists. Refresh the list.")
                                    Throw New RollbackSignal()
                                End If
                                Dim s = StatusCodes.FromDb(st)
                                If s <> AppointmentStatus.Pending AndAlso s <> AppointmentStatus.Confirmed Then
                                    failure = Result.Fail($"That appointment is now {StatusCodes.Display(s)}, so it can't be changed. Refresh the list.")
                                    Throw New RollbackSignal()
                                End If
                                ownStatus = s
                            End Using
                        End If

                        ' 3. Same rule as the availability calendar, on fresh data.
                        Dim day = write.StartAt.Date
                        FillSchedule(conn, tx, snap, day.AddDays(-1), day.AddDays(2))
                        Dim v = validate(snap)
                        If Not v.Ok Then
                            failure = v
                            Throw New RollbackSignal()
                        End If

                        If write.UpdateId.HasValue Then
                            outcome = UpdateRow(conn, tx, write)
                        Else
                            outcome = InsertRow(conn, tx, write, prefix, ownStatus)
                        End If
                        If write.Audit IsNot Nothing Then
                            write.Audit.EntityId = outcome.AppointmentId
                            If write.Audit.Details IsNot Nothing Then write.Audit.Details = write.Audit.Details.Replace("{ref}", outcome.RefCode)
                            AuditRepository.Insert(conn, tx, write.Audit)
                        End If
                    End Sub)
            Catch ex As RollbackSignal
                Return Result(Of BookingOutcome).Fail(failure.Message, failure.Field)
            End Try
            Return Result(Of BookingOutcome).Success(outcome)
        End Function

        ''' <summary>Thrown inside the transaction to roll back on a rule failure (not an error).</summary>
        Private NotInheritable Class RollbackSignal
            Inherits Exception
        End Class

        Private Shared Function InsertRow(conn As MySqlConnection, tx As MySqlTransaction, w As BookingWrite, prefix As String, oldStatus As AppointmentStatus) As BookingOutcome
            ' Next number for this month. LAST_INSERT_ID(expr) makes the new value readable on this connection;
            ' the studio row lock above already keeps two PCs from drawing the same number.
            Dim yymm = w.CreatedAt.ToString("yyMM")
            Using cmd = Db.Command(conn, "INSERT INTO ref_counters (yymm, last_no) VALUES (@ym, LAST_INSERT_ID(1)) ON DUPLICATE KEY UPDATE last_no = LAST_INSERT_ID(last_no + 1)", tx)
                Db.Param(cmd, "@ym", yymm)
                cmd.ExecuteNonQuery()
            End Using
            Dim n As Long
            Using cmd = Db.Command(conn, "SELECT LAST_INSERT_ID()", tx)
                n = Convert.ToInt64(cmd.ExecuteScalar())
            End Using
            Dim refCode = Services.RefCodes.Format(prefix, yymm, CInt(n))

            Const insertSql As String =
                "INSERT INTO appointments (ref_code, client_id, package_id, photographer_id, pax_count, start_at, end_at, status, " &
                "quoted_total, notes, rescheduled_from_id, created_by) " &
                "VALUES (@ref, @c, @p, @ph, @pax, @s, @e, 'PENDING', @q, @n, @from, @by)"
            Dim newId As Integer
            Using cmd = Db.Command(conn, insertSql, tx)
                Db.Param(cmd, "@ref", refCode)
                Db.Param(cmd, "@c", w.ClientId)
                Db.Param(cmd, "@p", w.PackageId)
                Db.Param(cmd, "@ph", If(w.PhotographerId.HasValue, CObj(w.PhotographerId.Value), Nothing))
                Db.Param(cmd, "@pax", w.PaxCount)
                Db.Param(cmd, "@s", w.StartAt)
                Db.Param(cmd, "@e", w.EndAt)
                Db.Param(cmd, "@q", w.QuotedTotal)
                Db.Param(cmd, "@n", w.Notes)
                Db.Param(cmd, "@from", If(w.RescheduleFromId.HasValue, CObj(w.RescheduleFromId.Value), Nothing))
                Db.Param(cmd, "@by", w.CreatedBy)
                cmd.ExecuteNonQuery()
                newId = CInt(cmd.LastInsertedId)
            End Using
            InsertLines(conn, tx, newId, w.Lines)
            InsertLog(conn, tx, newId, Nothing, AppointmentStatus.Pending, w.Remark, w.CreatedBy)

            If w.RescheduleFromId.HasValue Then
                Using cmd = Db.Command(conn, "UPDATE appointments SET status = 'RESCHEDULED' WHERE appointment_id = @id", tx)
                    Db.Param(cmd, "@id", w.RescheduleFromId.Value)
                    cmd.ExecuteNonQuery()
                End Using
                InsertLog(conn, tx, w.RescheduleFromId.Value, oldStatus, AppointmentStatus.Rescheduled, "Moved to " & refCode, w.CreatedBy)
            End If
            Return New BookingOutcome With {.AppointmentId = newId, .RefCode = refCode, .StartAt = w.StartAt, .EndAt = w.EndAt}
        End Function

        Private Shared Function UpdateRow(conn As MySqlConnection, tx As MySqlTransaction, w As BookingWrite) As BookingOutcome
            Const sql As String =
                "UPDATE appointments SET client_id = @c, package_id = @p, photographer_id = @ph, pax_count = @pax, end_at = @e, " &
                "quoted_total = @q, notes = @n WHERE appointment_id = @id"
            Using cmd = Db.Command(conn, sql, tx)
                Db.Param(cmd, "@c", w.ClientId)
                Db.Param(cmd, "@p", w.PackageId)
                Db.Param(cmd, "@ph", If(w.PhotographerId.HasValue, CObj(w.PhotographerId.Value), Nothing))
                Db.Param(cmd, "@pax", w.PaxCount)
                Db.Param(cmd, "@e", w.EndAt)
                Db.Param(cmd, "@q", w.QuotedTotal)
                Db.Param(cmd, "@n", w.Notes)
                Db.Param(cmd, "@id", w.UpdateId.Value)
                cmd.ExecuteNonQuery()
            End Using
            ' The add-on lines are part of the appointment row; replacing them is an edit, not a deleted record.
            Using cmd = Db.Command(conn, "DELETE FROM appointment_addons WHERE appointment_id = @id", tx)
                Db.Param(cmd, "@id", w.UpdateId.Value)
                cmd.ExecuteNonQuery()
            End Using
            InsertLines(conn, tx, w.UpdateId.Value, w.Lines)
            Dim refCode As String
            Using cmd = Db.Command(conn, "SELECT ref_code FROM appointments WHERE appointment_id = @id", tx)
                Db.Param(cmd, "@id", w.UpdateId.Value)
                refCode = CStr(cmd.ExecuteScalar())
            End Using
            Return New BookingOutcome With {.AppointmentId = w.UpdateId.Value, .RefCode = refCode, .StartAt = w.StartAt, .EndAt = w.EndAt}
        End Function

        Private Shared Sub InsertLines(conn As MySqlConnection, tx As MySqlTransaction, appointmentId As Integer, lines As IEnumerable(Of AddonLine))
            For Each l In lines
                Using cmd = Db.Command(conn, "INSERT INTO appointment_addons (appointment_id, addon_id, qty, unit_price, extra_min) VALUES (@a, @ad, @q, @u, @m)", tx)
                    Db.Param(cmd, "@a", appointmentId)
                    Db.Param(cmd, "@ad", l.AddonId)
                    Db.Param(cmd, "@q", l.Qty)
                    Db.Param(cmd, "@u", l.UnitPrice)
                    Db.Param(cmd, "@m", l.ExtraMin)
                    cmd.ExecuteNonQuery()
                End Using
            Next
        End Sub

        Private Shared Sub InsertLog(conn As MySqlConnection, tx As MySqlTransaction, appointmentId As Integer, fromStatus As AppointmentStatus?,
                                     toStatus As AppointmentStatus, remark As String, userId As Integer)
            Using cmd = Db.Command(conn, "INSERT INTO appointment_status_log (appointment_id, from_status, to_status, remark, changed_by) VALUES (@a, @f, @t, @r, @u)", tx)
                Db.Param(cmd, "@a", appointmentId)
                Db.Param(cmd, "@f", If(fromStatus.HasValue, StatusCodes.ToDb(fromStatus.Value), Nothing))
                Db.Param(cmd, "@t", StatusCodes.ToDb(toStatus))
                Db.Param(cmd, "@r", Validators.Clean(remark))
                Db.Param(cmd, "@u", userId)
                cmd.ExecuteNonQuery()
            End Using
        End Sub

        ' ---------------------------------------------------------------- status
        Public Function ChangeStatus(appointmentId As Integer, expectedFrom As AppointmentStatus, toStatus As AppointmentStatus,
                                     remark As String, cancelReason As String, userId As Integer, audit As AuditEntry) As Boolean Implements IAppointmentRepository.ChangeStatus
            Dim changed = False
            _db.InTransaction(
                Sub(conn As MySqlConnection, tx As MySqlTransaction)
                    Using cmd = Db.Command(conn, "UPDATE appointments SET status = @to, cancel_reason = COALESCE(@why, cancel_reason) WHERE appointment_id = @id AND status = @from", tx)
                        Db.Param(cmd, "@to", StatusCodes.ToDb(toStatus))
                        Db.Param(cmd, "@why", Validators.Clean(cancelReason))
                        Db.Param(cmd, "@id", appointmentId)
                        Db.Param(cmd, "@from", StatusCodes.ToDb(expectedFrom))
                        changed = cmd.ExecuteNonQuery() = 1
                    End Using
                    If Not changed Then Return
                    InsertLog(conn, tx, appointmentId, expectedFrom, toStatus, remark, userId)
                    If audit IsNot Nothing Then AuditRepository.Insert(conn, tx, audit)
                End Sub)
            Return changed
        End Function

        ' ---------------------------------------------------------------- reads
        Public Function DayTotals(fromDate As DateTime, toDate As DateTime) As List(Of DayStatusTotal) Implements IAppointmentRepository.DayTotals
            ' GROUP BY-safe on MySQL 8 (ONLY_FULL_GROUP_BY): every selected column is grouped or aggregated.
            Const sql As String =
                "SELECT DATE(start_at) AS d, status, COUNT(*) AS n, " &
                "       COALESCE(SUM(TIMESTAMPDIFF(MINUTE, start_at, end_at)), 0) AS mins " &
                "FROM appointments WHERE start_at >= @f AND start_at < @t " &
                "GROUP BY DATE(start_at), status ORDER BY DATE(start_at)"
            Dim list As New List(Of DayStatusTotal)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, sql)
                    Db.Param(cmd, "@f", fromDate)
                    Db.Param(cmd, "@t", toDate)
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            list.Add(New DayStatusTotal With {
                                .Day = r.GetDateTime(r.GetOrdinal("d")).Date,
                                .Status = StatusCodes.FromDb(Db.GetString(r, "status")),
                                .Count = Convert.ToInt32(r.GetValue(r.GetOrdinal("n"))),
                                .Minutes = Convert.ToInt32(r.GetValue(r.GetOrdinal("mins")))})
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

        Public Function Search(filter As AppointmentFilter) As List(Of AppointmentListItem) Implements IAppointmentRepository.Search
            Dim q = If(filter.Text, String.Empty).Trim()
            Dim digits = New String(q.Where(Function(ch) Char.IsDigit(ch)).ToArray())
            If digits.StartsWith("63", StringComparison.Ordinal) AndAlso q.StartsWith("+", StringComparison.Ordinal) Then digits = "0" & digits.Substring(2)
            Dim sql =
                "SELECT a.appointment_id, a.ref_code, a.client_id, c.full_name, c.mobile_no, pk.name AS package_name, " &
                "       ph.full_name AS photographer_name, a.start_at, a.end_at, a.status, a.quoted_total " &
                "FROM appointments a " &
                "JOIN clients c ON c.client_id = a.client_id " &
                "JOIN packages pk ON pk.package_id = a.package_id " &
                "LEFT JOIN photographers ph ON ph.photographer_id = a.photographer_id " &
                "WHERE (@from IS NULL OR a.start_at >= @from) AND (@to IS NULL OR a.start_at < @to) "
            Dim statuses = filter.Statuses.Distinct().ToList()
            If statuses.Count > 0 Then
                sql &= "AND a.status IN (" & String.Join(", ", statuses.Select(Function(s, i) "@s" & i)) & ") "
            End If
            If q.Length > 0 Then
                sql &= "AND (a.ref_code LIKE @q OR c.full_name LIKE @q OR c.social_handle LIKE @q" & If(digits.Length >= 3, " OR c.mobile_no LIKE @m", "") & ") "
            End If
            sql &= If(filter.NewestFirst, "ORDER BY a.start_at DESC, a.appointment_id DESC ", "ORDER BY a.start_at, a.appointment_id ") & "LIMIT @n"
            Dim list As New List(Of AppointmentListItem)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, sql)
                    Db.Param(cmd, "@from", If(filter.FromDate.HasValue, CObj(filter.FromDate.Value), Nothing))
                    Db.Param(cmd, "@to", If(filter.ToDate.HasValue, CObj(filter.ToDate.Value), Nothing))
                    For i = 0 To statuses.Count - 1
                        Db.Param(cmd, "@s" & i, StatusCodes.ToDb(statuses(i)))
                    Next
                    Db.Param(cmd, "@q", Db.LikeContains(q))
                    Db.Param(cmd, "@m", Db.LikeContains(digits))
                    Db.Param(cmd, "@n", Math.Max(1, filter.Limit))
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            list.Add(New AppointmentListItem With {
                                .AppointmentId = Db.GetInt(r, "appointment_id"),
                                .RefCode = Db.GetString(r, "ref_code"),
                                .ClientId = Db.GetInt(r, "client_id"),
                                .ClientName = Db.GetString(r, "full_name"),
                                .MobileNo = Db.GetString(r, "mobile_no"),
                                .PackageName = Db.GetString(r, "package_name"),
                                .PhotographerName = Db.GetString(r, "photographer_name"),
                                .StartAt = Db.GetDateTime(r, "start_at").GetValueOrDefault(),
                                .EndAt = Db.GetDateTime(r, "end_at").GetValueOrDefault(),
                                .Status = StatusCodes.FromDb(Db.GetString(r, "status")),
                                .QuotedTotal = r.GetDecimal(r.GetOrdinal("quoted_total"))})
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

        Public Function GetDetail(appointmentId As Integer) As AppointmentDetail Implements IAppointmentRepository.GetDetail
            Const sql As String =
                "SELECT a.*, c.full_name AS client_name, c.mobile_no, pk.name AS package_name, ph.full_name AS photographer_name, " &
                "       u.full_name AS created_by_name, prev.ref_code AS from_ref, " &
                "       (SELECT n.appointment_id FROM appointments n WHERE n.rescheduled_from_id = a.appointment_id ORDER BY n.appointment_id LIMIT 1) AS to_id, " &
                "       (SELECT n.ref_code FROM appointments n WHERE n.rescheduled_from_id = a.appointment_id ORDER BY n.appointment_id LIMIT 1) AS to_ref " &
                "FROM appointments a " &
                "JOIN clients c ON c.client_id = a.client_id " &
                "JOIN packages pk ON pk.package_id = a.package_id " &
                "JOIN users u ON u.user_id = a.created_by " &
                "LEFT JOIN photographers ph ON ph.photographer_id = a.photographer_id " &
                "LEFT JOIN appointments prev ON prev.appointment_id = a.rescheduled_from_id " &
                "WHERE a.appointment_id = @id"
            Using conn = _db.Open()
                Dim d As AppointmentDetail
                Using cmd = Db.Command(conn, sql)
                    Db.Param(cmd, "@id", appointmentId)
                    Using r = cmd.ExecuteReader()
                        If Not r.Read() Then Return Nothing
                        Dim fromId = Db.GetInt(r, "rescheduled_from_id")
                        Dim toId = Db.GetInt(r, "to_id")
                        Dim photogId = Db.GetInt(r, "photographer_id")
                        d = New AppointmentDetail With {
                            .AppointmentId = Db.GetInt(r, "appointment_id"),
                            .RefCode = Db.GetString(r, "ref_code"),
                            .ClientId = Db.GetInt(r, "client_id"),
                            .ClientName = Db.GetString(r, "client_name"),
                            .MobileNo = Db.GetString(r, "mobile_no"),
                            .PackageId = Db.GetInt(r, "package_id"),
                            .PackageName = Db.GetString(r, "package_name"),
                            .PhotographerId = If(photogId > 0, photogId, CType(Nothing, Integer?)),
                            .PhotographerName = Db.GetString(r, "photographer_name"),
                            .PaxCount = Db.GetInt(r, "pax_count"),
                            .StartAt = Db.GetDateTime(r, "start_at").GetValueOrDefault(),
                            .EndAt = Db.GetDateTime(r, "end_at").GetValueOrDefault(),
                            .Status = StatusCodes.FromDb(Db.GetString(r, "status")),
                            .QuotedTotal = r.GetDecimal(r.GetOrdinal("quoted_total")),
                            .Notes = Db.GetString(r, "notes"),
                            .CancelReason = Db.GetString(r, "cancel_reason"),
                            .RescheduledFromId = If(fromId > 0, fromId, CType(Nothing, Integer?)),
                            .RescheduledFromRef = Db.GetString(r, "from_ref"),
                            .RescheduledToId = If(toId > 0, toId, CType(Nothing, Integer?)),
                            .RescheduledToRef = Db.GetString(r, "to_ref"),
                            .CreatedByName = Db.GetString(r, "created_by_name"),
                            .CreatedAt = Db.GetDateTime(r, "created_at").GetValueOrDefault()}
                    End Using
                End Using
                Using cmd = Db.Command(conn, "SELECT aa.addon_id, ad.name, aa.qty, aa.unit_price, aa.extra_min FROM appointment_addons aa JOIN addons ad ON ad.addon_id = aa.addon_id WHERE aa.appointment_id = @id ORDER BY ad.name")
                    Db.Param(cmd, "@id", appointmentId)
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            d.Lines.Add(New AddonLine With {
                                .AddonId = Db.GetInt(r, "addon_id"), .Name = Db.GetString(r, "name"), .Qty = Db.GetInt(r, "qty"),
                                .UnitPrice = r.GetDecimal(r.GetOrdinal("unit_price")), .ExtraMin = Db.GetInt(r, "extra_min")})
                        End While
                    End Using
                End Using
                Using cmd = Db.Command(conn, "SELECT l.from_status, l.to_status, l.remark, l.changed_at, u.full_name FROM appointment_status_log l JOIN users u ON u.user_id = l.changed_by WHERE l.appointment_id = @id ORDER BY l.log_id")
                    Db.Param(cmd, "@id", appointmentId)
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            Dim f = Db.GetString(r, "from_status")
                            d.Log.Add(New StatusLogEntry With {
                                .FromStatus = If(f Is Nothing, CType(Nothing, AppointmentStatus?), StatusCodes.FromDb(f)),
                                .ToStatus = StatusCodes.FromDb(Db.GetString(r, "to_status")),
                                .Remark = Db.GetString(r, "remark"),
                                .ChangedAt = Db.GetDateTime(r, "changed_at").GetValueOrDefault(),
                                .ChangedByName = Db.GetString(r, "full_name")})
                        End While
                    End Using
                End Using
                Return d
            End Using
        End Function

    End Class

End Namespace
