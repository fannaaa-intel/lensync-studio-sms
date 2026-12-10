Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models
Imports LenSync.Core.Services

''' <summary>One appointment row held by <see cref="FakeAppointmentRepository"/>.</summary>
Friend NotInheritable Class FakeAppointment
    Public Id As Integer
    Public RefCode As String = String.Empty
    Public ClientId As Integer
    Public PackageId As Integer
    Public PaxCount As Integer = 1
    Public StartAt As DateTime
    Public EndAt As DateTime
    Public Status As AppointmentStatus = AppointmentStatus.Pending
    Public QuotedTotal As Decimal
    Public Notes As String
    Public CancelReason As String
    Public FromId As Integer?
    Public CreatedBy As Integer
    Public ReadOnly Lines As New List(Of AddonLine)
    Public ReadOnly Log As New List(Of StatusLogEntry)
End Class

''' <summary>
''' In-memory appointments with the same contract as the MySQL repository: <see cref="Book"/> reloads the day and
''' calls the validator before writing, so tests exercise exactly the service's rule.
''' </summary>
Friend NotInheritable Class FakeAppointmentRepository
    Implements IAppointmentRepository

    Public Prefix As String = "LS"
    Public SlotStepMin As Integer = 5
    Public BufferMin As Integer = 5
    Public Hours As List(Of BusinessHour) = BusinessHour.Defaults()
    Public ReadOnly Closed As New List(Of ClosedDate)
    Public MaxSessionsPerDay As Integer?
    Public ReadOnly DayLimits As New List(Of DayLimit)
    Public ReadOnly Rows As New List(Of FakeAppointment)
    Public ReadOnly Audits As New List(Of AuditEntry)
    Public ReadOnly Counters As New Dictionary(Of String, Integer)
    Public Clients As FakeClientRepository
    Public Catalog As FakeCatalogRepository
    Public LoadCount As Integer
    Private _nextId As Integer = 1

    ''' <summary>Adds a row directly, as if another PC had booked it.</summary>
    Public Function Seed(startAt As DateTime, minutes As Integer, Optional status As AppointmentStatus = AppointmentStatus.Confirmed,
                         Optional clientId As Integer = 1, Optional refCode As String = Nothing) As FakeAppointment
        Dim a As New FakeAppointment With {
            .Id = _nextId, .RefCode = If(refCode, $"LS-SEED-{_nextId:D4}"), .ClientId = clientId, .PackageId = 1,
            .StartAt = startAt, .EndAt = startAt.AddMinutes(minutes), .Status = status}
        _nextId += 1
        Rows.Add(a)
        Return a
    End Function

    Public Sub Remove(id As Integer)
        Rows.RemoveAll(Function(r) r.Id = id)
    End Sub

    Public Function Find(id As Integer) As FakeAppointment
        Return Rows.FirstOrDefault(Function(r) r.Id = id)
    End Function

    Private Function ClientName(id As Integer) As String
        If Clients Is Nothing Then Return "Client " & id
        Dim c = Clients.GetById(id)
        Return If(c Is Nothing, "Client " & id, c.FullName)
    End Function

    Private Shared Function IsActive(s As AppointmentStatus) As Boolean
        Return StatusCodes.Active.Contains(s)
    End Function

    Public Function LoadSchedule(fromDate As DateTime, toDate As DateTime) As ScheduleSnapshot Implements IAppointmentRepository.LoadSchedule
        LoadCount += 1
        Dim snap As New ScheduleSnapshot With {.SlotStepMin = SlotStepMin, .BufferMin = BufferMin, .MaxSessionsPerDay = MaxSessionsPerDay}
        snap.DayLimits.AddRange(DayLimits.Where(Function(l) l.Date >= fromDate.Date AndAlso l.Date < toDate.Date))
        snap.Hours.AddRange(Hours.Select(Function(h) New BusinessHour(h.Weekday, h.OpensAt, h.ClosesAt, h.IsClosed)))
        snap.ClosedDates.AddRange(Closed.Where(Function(c) c.Date >= fromDate.Date AndAlso c.Date < toDate.Date))
        snap.Busy.AddRange(Rows.Where(Function(r) IsActive(r.Status) AndAlso r.StartAt < toDate AndAlso r.EndAt > fromDate).
                           OrderBy(Function(r) r.StartAt).
                           Select(Function(r) New BusyBlock With {.AppointmentId = r.Id, .RefCode = r.RefCode, .ClientName = ClientName(r.ClientId), .StartAt = r.StartAt, .EndAt = r.EndAt}))
        Return snap
    End Function

    Public Function Book(write As BookingWrite, validate As Func(Of ScheduleSnapshot, Result)) As Result(Of BookingOutcome) Implements IAppointmentRepository.Book
        Dim ownId = If(write.UpdateId, write.RescheduleFromId)
        Dim own As FakeAppointment = Nothing
        If ownId.HasValue Then
            own = Find(ownId.Value)
            If own Is Nothing Then Return Result(Of BookingOutcome).Fail("That appointment no longer exists. Refresh the list.")
            If own.Status <> AppointmentStatus.Pending AndAlso own.Status <> AppointmentStatus.Confirmed Then
                Return Result(Of BookingOutcome).Fail($"That appointment is now {StatusCodes.Display(own.Status)}, so it can't be changed.")
            End If
        End If
        Dim day = write.StartAt.Date
        Dim v = validate(LoadSchedule(day.AddDays(-1), day.AddDays(2)))
        If Not v.Ok Then Return Result(Of BookingOutcome).Fail(v.Message, v.Field)

        Dim outcome As BookingOutcome
        If write.UpdateId.HasValue Then
            own.ClientId = write.ClientId : own.PackageId = write.PackageId
            own.PaxCount = write.PaxCount : own.EndAt = write.EndAt : own.QuotedTotal = write.QuotedTotal : own.Notes = write.Notes
            own.Lines.Clear()
            own.Lines.AddRange(write.Lines)
            outcome = New BookingOutcome With {.AppointmentId = own.Id, .RefCode = own.RefCode, .StartAt = own.StartAt, .EndAt = own.EndAt}
        Else
            Dim yymm = write.CreatedAt.ToString("yyMM")
            Dim n = 0
            Counters.TryGetValue(yymm, n)
            n += 1
            Counters(yymm) = n
            Dim a As New FakeAppointment With {
                .Id = _nextId, .RefCode = RefCodes.Format(Prefix, yymm, n), .ClientId = write.ClientId, .PackageId = write.PackageId,
                .PaxCount = write.PaxCount, .StartAt = write.StartAt, .EndAt = write.EndAt,
                .QuotedTotal = write.QuotedTotal, .Notes = write.Notes, .FromId = write.RescheduleFromId, .CreatedBy = write.CreatedBy}
            _nextId += 1
            a.Lines.AddRange(write.Lines)
            a.Log.Add(New StatusLogEntry With {.ToStatus = AppointmentStatus.Pending, .Remark = write.Remark})
            Rows.Add(a)
            If own IsNot Nothing Then
                own.Log.Add(New StatusLogEntry With {.FromStatus = own.Status, .ToStatus = AppointmentStatus.Rescheduled, .Remark = "Moved to " & a.RefCode})
                own.Status = AppointmentStatus.Rescheduled
            End If
            outcome = New BookingOutcome With {.AppointmentId = a.Id, .RefCode = a.RefCode, .StartAt = a.StartAt, .EndAt = a.EndAt}
        End If
        If write.Audit IsNot Nothing Then
            write.Audit.EntityId = outcome.AppointmentId
            If write.Audit.Details IsNot Nothing Then write.Audit.Details = write.Audit.Details.Replace("{ref}", outcome.RefCode)
            Audits.Add(write.Audit)
        End If
        Return Result(Of BookingOutcome).Success(outcome)
    End Function

    Public Function Search(filter As AppointmentFilter) As List(Of AppointmentListItem) Implements IAppointmentRepository.Search
        Dim q = Rows.Where(Function(r) (Not filter.FromDate.HasValue OrElse r.StartAt >= filter.FromDate.Value) AndAlso
                                       (Not filter.ToDate.HasValue OrElse r.StartAt < filter.ToDate.Value) AndAlso
                                       (filter.Statuses.Count = 0 OrElse filter.Statuses.Contains(r.Status)) AndAlso
                                       (String.IsNullOrWhiteSpace(filter.Text) OrElse r.RefCode.IndexOf(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0 OrElse
                                        ClientName(r.ClientId).IndexOf(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase) >= 0))
        q = If(filter.NewestFirst, q.OrderByDescending(Function(r) r.StartAt), q.OrderBy(Function(r) r.StartAt))
        Return q.Take(filter.Limit).Select(Function(r) New AppointmentListItem With {
            .AppointmentId = r.Id, .RefCode = r.RefCode, .ClientId = r.ClientId, .ClientName = ClientName(r.ClientId),
            .PackageName = If(Catalog Is Nothing OrElse Catalog.GetPackage(r.PackageId) Is Nothing, "", Catalog.GetPackage(r.PackageId).Name),
            .StartAt = r.StartAt, .EndAt = r.EndAt, .Status = r.Status, .QuotedTotal = r.QuotedTotal}).ToList()
    End Function

    Public Function DayTotals(fromDate As DateTime, toDate As DateTime) As List(Of DayStatusTotal) Implements IAppointmentRepository.DayTotals
        Return Rows.Where(Function(r) r.StartAt >= fromDate AndAlso r.StartAt < toDate).
            GroupBy(Function(r) New With {Key .Day = r.StartAt.Date, Key .Status = r.Status}).
            Select(Function(g) New DayStatusTotal With {
                .Day = g.Key.Day, .Status = g.Key.Status, .Count = g.Count(),
                .Minutes = g.Sum(Function(r) CInt((r.EndAt - r.StartAt).TotalMinutes))}).
            OrderBy(Function(t) t.Day).ToList()
    End Function

    Public Function GetDetail(appointmentId As Integer) As AppointmentDetail Implements IAppointmentRepository.GetDetail
        Dim r = Find(appointmentId)
        If r Is Nothing Then Return Nothing
        Dim nextOne = Rows.FirstOrDefault(Function(x) x.FromId.HasValue AndAlso x.FromId.Value = r.Id)
        Dim prev = If(r.FromId.HasValue, Find(r.FromId.Value), Nothing)
        Dim pkg = If(Catalog Is Nothing, Nothing, Catalog.GetPackage(r.PackageId))
        Dim d As New AppointmentDetail With {
            .AppointmentId = r.Id, .RefCode = r.RefCode, .ClientId = r.ClientId, .ClientName = ClientName(r.ClientId),
            .PackageId = r.PackageId, .PackageName = If(pkg Is Nothing, "", pkg.Name),
            .PaxCount = r.PaxCount, .StartAt = r.StartAt, .EndAt = r.EndAt, .Status = r.Status, .QuotedTotal = r.QuotedTotal,
            .Notes = r.Notes, .CancelReason = r.CancelReason, .RescheduledFromId = r.FromId,
            .RescheduledFromRef = If(prev Is Nothing, Nothing, prev.RefCode),
            .RescheduledToId = If(nextOne Is Nothing, CType(Nothing, Integer?), nextOne.Id),
            .RescheduledToRef = If(nextOne Is Nothing, Nothing, nextOne.RefCode)}
        d.Lines.AddRange(r.Lines)
        d.Log.AddRange(r.Log)
        Return d
    End Function

    Public Function ChangeStatus(appointmentId As Integer, expectedFrom As AppointmentStatus, toStatus As AppointmentStatus,
                                 remark As String, cancelReason As String, userId As Integer, audit As AuditEntry) As Boolean Implements IAppointmentRepository.ChangeStatus
        Dim r = Find(appointmentId)
        If r Is Nothing OrElse r.Status <> expectedFrom Then Return False
        r.Status = toStatus
        If cancelReason IsNot Nothing Then r.CancelReason = cancelReason
        r.Log.Add(New StatusLogEntry With {.FromStatus = expectedFrom, .ToStatus = toStatus, .Remark = remark})
        If audit IsNot Nothing Then Audits.Add(audit)
        Return True
    End Function

End Class
