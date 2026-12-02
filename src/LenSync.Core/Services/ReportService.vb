Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>
    ''' The six reports of PLAN.md §6.6. Everyone may run them except the Activity Log (Owner only, checked here,
    ''' not just hidden in the UI). Builders are pure functions over the repository rows so they are unit-tested
    ''' without a database. No money appears in any report: billing is out of scope, and the Quoted Value Summary
    ''' waits for the client's answer to Q1.
    ''' </summary>
    Public NotInheritable Class ReportService

        Public Const MaxRangeDays As Integer = 366 * 3
        Public Const ActivityLimit As Integer = 5000

        ''' <summary>Statuses that are (or were) a real session: the ones a schedule, demand or directory counts.</summary>
        Public Shared ReadOnly SessionStatuses As AppointmentStatus() = FrontDeskService.SessionStatuses

        Private Shared ReadOnly En As CultureInfo = CultureInfo.GetCultureInfo("en-US")

        Private ReadOnly _repo As IReportRepository
        Private ReadOnly _studio As IStudioSettingsRepository
        Private ReadOnly _clock As IClock

        Public Sub New(repo As IReportRepository, studio As IStudioSettingsRepository, Optional timeSource As IClock = Nothing)
            _repo = repo
            _studio = studio
            _clock = If(timeSource, Common.Clock.Current)
        End Sub

        Public Shared Function TitleOf(kind As ReportKind) As String
            Select Case kind
                Case ReportKind.DailySchedule : Return "Daily Schedule Sheet"
                Case ReportKind.AppointmentSummary : Return "Appointment Summary"
                Case ReportKind.ServiceDemand : Return "Service Demand"
                Case ReportKind.Cancellations : Return "Cancellations"
                Case ReportKind.ClientDirectory : Return "Client Directory & History"
                Case Else : Return "Activity Log"
            End Select
        End Function

        Public Shared Function DescriptionOf(kind As ReportKind) As String
            Select Case kind
                Case ReportKind.DailySchedule : Return "One day's sessions by time, to print each morning."
                Case ReportKind.AppointmentSummary : Return "Every appointment in a date range, with totals by status."
                Case ReportKind.ServiceDemand : Return "Bookings per package and add-on, and the busiest days and hours."
                Case ReportKind.Cancellations : Return "Cancelled appointments with their reasons and the cancellation rate."
                Case ReportKind.ClientDirectory : Return "Clients with their contact details and visits, or one client's full history."
                Case Else : Return "Who did what, and when: sign-ins, bookings, changes and backups (Owner only)."
            End Select
        End Function

        ''' <summary>Which reports a user can open (PLAN.md §4: Staff see all but the Activity Log).</summary>
        Public Shared Function Available(session As SessionUser) As List(Of ReportKind)
            Dim all = [Enum].GetValues(GetType(ReportKind)).Cast(Of ReportKind)().ToList()
            If Not Permissions.Allows(session, Permission.ViewActivityLog) Then all.Remove(ReportKind.ActivityLog)
            Return all
        End Function

        ' ---------------------------------------------------------------- build
        Public Function Build(session As SessionUser, request As ReportRequest) As Result(Of ReportData)
            If session Is Nothing Then Return Result(Of ReportData).Fail("Sign in first.")
            If request Is Nothing Then Return Result(Of ReportData).Fail("Choose a report.")
            If request.Kind = ReportKind.ActivityLog Then
                Dim allowed = Permissions.Check(session, Permission.ViewActivityLog)
                If Not allowed.Ok Then Return Result(Of ReportData).Fail(allowed.Message)
            End If
            Dim fromDate = request.FromDate.Date
            Dim toDate = request.ToDate.Date
            If request.Kind = ReportKind.DailySchedule Then toDate = fromDate
            If request.Kind <> ReportKind.ClientDirectory Then
                If toDate < fromDate Then Return Result(Of ReportData).Fail("The end date is before the start date.", "range")
                If (toDate - fromDate).TotalDays > MaxRangeDays Then Return Result(Of ReportData).Fail("Choose a range of three years or less.", "range")
            End If
            Dim untilExclusive = toDate.AddDays(1)
            Dim profile = _studio.GetProfile()
            Dim data As ReportData
            Select Case request.Kind
                Case ReportKind.DailySchedule
                    Dim snap As New ScheduleSnapshot()
                    snap.Hours.AddRange(_studio.GetHours())
                    snap.ClosedDates.AddRange(_studio.ListClosedDates(fromDate).Where(Function(c) c.Date.Date = fromDate))
                    data = BuildDailySchedule(fromDate, _repo.Appointments(fromDate, untilExclusive, Nothing), _repo.AddonLines(fromDate, untilExclusive, Nothing), snap)
                Case ReportKind.AppointmentSummary
                    data = BuildSummary(fromDate, toDate, request.Statuses, _repo.Appointments(fromDate, untilExclusive, Nothing))
                Case ReportKind.ServiceDemand
                    data = BuildDemand(fromDate, toDate, _repo.Appointments(fromDate, untilExclusive, Nothing), _repo.AddonLines(fromDate, untilExclusive, Nothing))
                Case ReportKind.Cancellations
                    data = BuildCancellations(fromDate, toDate, _repo.Appointments(fromDate, untilExclusive, Nothing))
                Case ReportKind.ClientDirectory
                    Dim clients = _repo.Clients(request.IncludeArchived, request.ClientId)
                    If request.ClientId.HasValue AndAlso clients.Count = 0 Then Return Result(Of ReportData).Fail("That client no longer exists.")
                    Dim history = If(request.ClientId.HasValue, _repo.Appointments(Nothing, Nothing, request.ClientId), New List(Of ReportAppointment))
                    data = BuildDirectory(clients, history, request.ClientId.HasValue, request.IncludeArchived)
                Case Else
                    Dim rows = _repo.Activity(fromDate, untilExclusive, request.UserId, ActivityLimit + 1)
                    data = BuildActivity(fromDate, toDate, rows, request.UserId.HasValue)
            End Select
            data.StudioName = If(profile Is Nothing OrElse String.IsNullOrWhiteSpace(profile.StudioName), "Photo studio", profile.StudioName)
            data.PrintedText = $"Printed {_clock.Now.ToString("MMM d, yyyy", En)}, {_clock.Now.ToString("h:mm tt", En)} by {session.FullName}"
            Return Result(Of ReportData).Success(data)
        End Function

        ' ---------------------------------------------------------------- 1. Daily schedule
        Public Shared Function BuildDailySchedule(day As DateTime, appts As IEnumerable(Of ReportAppointment), lines As IEnumerable(Of ReportAddonLine), snap As ScheduleSnapshot) As ReportData
            Dim all = appts.Where(Function(a) a.StartAt.Date = day.Date).ToList()
            Dim sessions = all.Where(Function(a) SessionStatuses.Contains(a.Status)).OrderBy(Function(a) a.StartAt).ToList()
            Dim byAppt = lines.GroupBy(Function(l) l.AppointmentId).ToDictionary(Function(g) g.Key, Function(g) g.ToList())
            Dim rows = sessions.Select(Function(a)
                                           Dim pkg = a.PackageName
                                           Dim ls As List(Of ReportAddonLine) = Nothing
                                           If byAppt.TryGetValue(a.AppointmentId, ls) Then pkg &= Environment.NewLine & String.Join(Environment.NewLine, ls.Select(Function(l) $"+ {l.AddonName} × {l.Qty}"))
                                           If Not String.IsNullOrWhiteSpace(a.Notes) Then pkg &= Environment.NewLine & "Note: " & a.Notes.Trim()
                                           Return New ScheduleRow With {
                                               .TimeText = $"{a.StartAt.ToString("h:mm", En)} – {a.EndAt.ToString("h:mm tt", En)}",
                                               .RefCode = a.RefCode,
                                               .ClientText = a.ClientName & Environment.NewLine & Validators.FormatMobile(a.MobileNo),
                                               .PackageText = pkg,
                                               .PaxText = a.PaxCount.ToString(),
                                               .Photographer = If(String.IsNullOrWhiteSpace(a.PhotographerName), "–", a.PhotographerName),
                                               .StatusText = StatusCodes.Display(a.Status)}
                                       End Function).ToList()
            Dim reason = ScheduleRules.ClosedReason(snap, day)
            Dim hours As String
            If reason IsNot Nothing Then
                hours = "Closed: " & reason
            Else
                Dim h = ScheduleRules.HoursFor(snap, day)
                hours = $"Open {day.Date.Add(h.OpensAt).ToString("h:mm tt", En)} – {day.Date.Add(h.ClosesAt).ToString("h:mm tt", En)}"
            End If
            Dim pending = sessions.Where(Function(a) a.Status = AppointmentStatus.Pending).Count()
            Dim cancelled = all.Where(Function(a) a.Status = AppointmentStatus.Cancelled).Count()
            Dim parts As New List(Of String) From {Plural(sessions.Count, "session"), hours}
            If pending > 0 Then parts.Insert(1, $"{pending} not confirmed yet")
            If cancelled > 0 Then parts.Add($"{cancelled} cancelled (not listed)")
            Dim d As New ReportData With {
                .Kind = ReportKind.DailySchedule,
                .Title = TitleOf(ReportKind.DailySchedule),
                .Subtitle = day.ToString("dddd, MMM d, yyyy", En),
                .SummaryText = String.Join("  ·  ", parts),
                .FileStem = $"Daily Schedule {day:yyyy-MM-dd}"}
            d.DataSets("Rows") = rows
            Return d
        End Function

        ' ---------------------------------------------------------------- 2. Appointment summary
        Public Shared Function BuildSummary(fromDate As DateTime, toDate As DateTime, statuses As IEnumerable(Of AppointmentStatus), appts As IEnumerable(Of ReportAppointment)) As ReportData
            Dim filter = If(statuses, Enumerable.Empty(Of AppointmentStatus)()).Distinct().ToList()
            Dim list = appts.Where(Function(a) filter.Count = 0 OrElse filter.Contains(a.Status)).OrderBy(Function(a) a.StartAt).ToList()
            Dim rows = list.Select(Function(a) New SummaryRow With {
                .DateText = a.StartAt.ToString("ddd, MMM d, yyyy", En),
                .TimeText = $"{a.StartAt.ToString("h:mm", En)} – {a.EndAt.ToString("h:mm tt", En)}",
                .RefCode = a.RefCode, .ClientName = a.ClientName, .PackageName = a.PackageName,
                .StatusText = StatusCodes.Display(a.Status)}).ToList()
            Dim order = [Enum].GetValues(GetType(AppointmentStatus)).Cast(Of AppointmentStatus)().ToList()
            Dim totals = list.GroupBy(Function(a) a.Status).OrderBy(Function(g) order.IndexOf(g.Key)).
                Select(Function(g) New CountRow With {.Label = StatusCodes.Display(g.Key), .Count = g.Count(), .ShareText = Share(g.Count(), list.Count)}).ToList()
            Dim filterText = If(filter.Count = 0, "All statuses", String.Join(", ", filter.Select(Function(s) StatusCodes.Display(s))))
            Dim d As New ReportData With {
                .Kind = ReportKind.AppointmentSummary,
                .Title = TitleOf(ReportKind.AppointmentSummary),
                .Subtitle = RangeText(fromDate, toDate) & "  ·  " & filterText,
                .SummaryText = Plural(list.Count, "appointment") & If(totals.Count > 0, "  ·  " & String.Join("  ·  ", totals.Select(Function(t) $"{t.Count} {t.Label.ToLowerInvariant()}")), ""),
                .FileStem = $"Appointment Summary {fromDate:yyyy-MM-dd} to {toDate:yyyy-MM-dd}"}
            d.DataSets("Totals") = totals
            d.DataSets("Rows") = rows
            Return d
        End Function

        ' ---------------------------------------------------------------- 3. Service demand
        Public Shared Function BuildDemand(fromDate As DateTime, toDate As DateTime, appts As IEnumerable(Of ReportAppointment), lines As IEnumerable(Of ReportAddonLine)) As ReportData
            Dim sessions = appts.Where(Function(a) SessionStatuses.Contains(a.Status)).ToList()
            Dim ids As New HashSet(Of Integer)(sessions.Select(Function(a) a.AppointmentId))
            Dim total = sessions.Count
            Dim packages = sessions.GroupBy(Function(a) a.PackageName).
                Select(Function(g) New CountRow With {
                    .Label = g.Key, .Count = g.Count(), .ShareText = Share(g.Count(), total),
                    .ExtraText = Duration(g.Sum(Function(a) CInt((a.EndAt - a.StartAt).TotalMinutes)))}).
                OrderByDescending(Function(r) r.Count).ThenBy(Function(r) r.Label).ToList()
            Dim addonLines = lines.Where(Function(l) ids.Contains(l.AppointmentId)).ToList()
            Dim addons = addonLines.GroupBy(Function(l) l.AddonName).
                Select(Function(g) New CountRow With {
                    .Label = g.Key, .Count = g.Select(Function(l) l.AppointmentId).Distinct().Count(),
                    .ShareText = Share(g.Select(Function(l) l.AppointmentId).Distinct().Count(), total),
                    .ExtraText = g.Sum(Function(l) l.Qty).ToString()}).
                OrderByDescending(Function(r) r.Count).ThenBy(Function(r) r.Label).ToList()
            ' Every weekday, Monday first, even when it's zero, so quiet days show too.
            Dim days = Enumerable.Range(1, 7).Select(Function(iso)
                                                         Dim n = sessions.Where(Function(a) BusinessHour.IsoWeekday(a.StartAt) = iso).Count()
                                                         Return New CountRow With {.Label = BusinessHour.WeekdayName(iso), .Count = n, .ShareText = Share(n, total)}
                                                     End Function).ToList()
            Dim hours = sessions.GroupBy(Function(a) a.StartAt.Hour).OrderBy(Function(g) g.Key).
                Select(Function(g) New CountRow With {.Label = HourLabel(g.Key), .Count = g.Count(), .ShareText = Share(g.Count(), total)}).ToList()
            Dim parts As New List(Of String) From {Plural(total, "session")}
            If total > 0 Then
                Dim topDay = days.OrderByDescending(Function(x) x.Count).First()
                Dim topHour = hours.OrderByDescending(Function(x) x.Count).First()
                Dim topPkg = packages.First()
                parts.Add($"Most booked: {topPkg.Label} ({topPkg.Count})")
                parts.Add($"Busiest day: {topDay.Label} ({topDay.Count})")
                parts.Add($"Busiest hour: {topHour.Label} ({topHour.Count})")
            End If
            Dim d As New ReportData With {
                .Kind = ReportKind.ServiceDemand,
                .Title = TitleOf(ReportKind.ServiceDemand),
                .Subtitle = RangeText(fromDate, toDate) & "  ·  Sessions that happened or are still booked (cancelled and rescheduled left out)",
                .SummaryText = String.Join("  ·  ", parts),
                .FileStem = $"Service Demand {fromDate:yyyy-MM-dd} to {toDate:yyyy-MM-dd}"}
            d.DataSets("Packages") = packages
            d.DataSets("Addons") = addons
            d.DataSets("Days") = days
            d.DataSets("Hours") = hours
            Return d
        End Function

        ' ---------------------------------------------------------------- 4. Cancellations
        ''' <summary>
        ''' Cancelled appointments due in the range, with reasons. The rate is cancelled ÷ all appointments due in
        ''' the range except Rescheduled ones (the booking that replaced them is counted), as on the Today board.
        ''' </summary>
        Public Shared Function BuildCancellations(fromDate As DateTime, toDate As DateTime, appts As IEnumerable(Of ReportAppointment)) As ReportData
            Dim all = appts.Where(Function(a) a.Status <> AppointmentStatus.Rescheduled).ToList()
            Dim cancelled = all.Where(Function(a) a.Status = AppointmentStatus.Cancelled).OrderBy(Function(a) a.StartAt).ToList()
            Dim rows = cancelled.Select(Function(a) New CancellationRow With {
                .DateText = a.StartAt.ToString("ddd, MMM d, yyyy", En) & Environment.NewLine & a.StartAt.ToString("h:mm tt", En),
                .RefCode = a.RefCode, .ClientName = a.ClientName, .PackageName = a.PackageName,
                .Reason = If(String.IsNullOrWhiteSpace(a.CancelReason), "(no reason recorded)", a.CancelReason.Trim()),
                .CancelledText = If(a.CancelledAt.HasValue, a.CancelledAt.Value.ToString("MMM d, h:mm tt", En), "") &
                                 If(String.IsNullOrWhiteSpace(a.CancelledBy), "", Environment.NewLine & "by " & a.CancelledBy)}).ToList()
            Dim reasons = cancelled.GroupBy(Function(a) If(String.IsNullOrWhiteSpace(a.CancelReason), "(no reason recorded)", a.CancelReason.Trim()), StringComparer.OrdinalIgnoreCase).
                Select(Function(g) New CountRow With {.Label = g.Key, .Count = g.Count(), .ShareText = Share(g.Count(), cancelled.Count)}).
                OrderByDescending(Function(r) r.Count).ThenBy(Function(r) r.Label).ToList()
            Dim d As New ReportData With {
                .Kind = ReportKind.Cancellations,
                .Title = TitleOf(ReportKind.Cancellations),
                .Subtitle = RangeText(fromDate, toDate),
                .SummaryText = $"{Plural(cancelled.Count, "cancellation")} out of {Plural(all.Count, "booking")}  ·  Cancellation rate {If(all.Count = 0, "–", Share(cancelled.Count, all.Count))}",
                .FileStem = $"Cancellations {fromDate:yyyy-MM-dd} to {toDate:yyyy-MM-dd}"}
            d.DataSets("Reasons") = reasons
            d.DataSets("Rows") = rows
            Return d
        End Function

        ' ---------------------------------------------------------------- 5. Client directory and history
        Public Shared Function BuildDirectory(clients As IEnumerable(Of ReportClient), history As IEnumerable(Of ReportAppointment), oneClient As Boolean, includeArchived As Boolean) As ReportData
            Dim list = clients.ToList()
            Dim rows = list.Select(Function(c) New DirectoryRow With {
                .ClientName = c.FullName & If(c.IsArchived, " (archived)", ""),
                .Mobile = Validators.FormatMobile(c.MobileNo),
                .Email = If(c.Email, ""), .Messenger = If(c.SocialHandle, ""),
                .Booked = c.Booked, .Completed = c.Completed, .Cancelled = c.Cancelled,
                .LastVisitText = If(c.LastVisit.HasValue, c.LastVisit.Value.ToString("MMM d, yyyy", En), "–")}).ToList()
            Dim hist = history.OrderByDescending(Function(a) a.StartAt).Select(Function(a) New HistoryRow With {
                .DateText = a.StartAt.ToString("ddd, MMM d, yyyy", En),
                .TimeText = $"{a.StartAt.ToString("h:mm", En)} – {a.EndAt.ToString("h:mm tt", En)}",
                .RefCode = a.RefCode, .PackageName = a.PackageName, .StatusText = StatusCodes.Display(a.Status),
                .NoteText = If(a.Status = AppointmentStatus.Cancelled AndAlso Not String.IsNullOrWhiteSpace(a.CancelReason), "Cancelled: " & a.CancelReason.Trim(),
                               If(String.IsNullOrWhiteSpace(a.Notes), "", a.Notes.Trim()))}).ToList()
            Dim d As New ReportData With {.Kind = ReportKind.ClientDirectory, .Title = TitleOf(ReportKind.ClientDirectory)}
            If oneClient AndAlso list.Count > 0 Then
                Dim c = list(0)
                d.Subtitle = $"{c.FullName}  ·  {Validators.FormatMobile(c.MobileNo)}" & If(String.IsNullOrWhiteSpace(c.Email), "", "  ·  " & c.Email)
                d.SummaryText = $"{Plural(c.Booked, "session")} booked  ·  {c.Completed} completed  ·  {c.Cancelled} cancelled  ·  Last visit {If(c.LastVisit.HasValue, c.LastVisit.Value.ToString("MMM d, yyyy", En), "none yet")}"
                d.FileStem = "Client History " & SafeName(c.FullName)
            Else
                d.Subtitle = If(includeArchived, "All clients, archived ones included", "Active clients")
                d.SummaryText = $"{Plural(list.Count, "client")}  ·  {list.Where(Function(c) c.Completed > 0).Count()} with at least one completed session"
                d.FileStem = "Client Directory"
            End If
            d.DataSets("Rows") = rows
            d.DataSets("History") = hist
            d.ExtraParameters("ShowHistory") = If(oneClient, "1", "0")
            Return d
        End Function

        ' ---------------------------------------------------------------- 6. Activity log
        Public Shared Function BuildActivity(fromDate As DateTime, toDate As DateTime, entries As IEnumerable(Of ReportActivity), oneUser As Boolean) As ReportData
            Dim list = entries.ToList()
            Dim truncated = list.Count > ActivityLimit
            If truncated Then list = list.Take(ActivityLimit).ToList()
            Dim rows = list.Select(Function(e) New ActivityRow With {
                .WhenText = e.CreatedAt.ToString("MMM d, yyyy", En) & Environment.NewLine & e.CreatedAt.ToString("h:mm:ss tt", En),
                .UserName = If(String.IsNullOrWhiteSpace(e.UserName), "(no account)", e.UserName),
                .ActionText = AuditActions.Describe(e.Action),
                .EntityText = If(e.EntityId.HasValue, $"{e.Entity} #{e.EntityId.Value}", e.Entity),
                .Details = If(e.Details, "")}).ToList()
            Dim people = list.Where(Function(e) Not String.IsNullOrWhiteSpace(e.UserName)).Select(Function(e) e.UserName).Distinct().Count()
            Dim d As New ReportData With {
                .Kind = ReportKind.ActivityLog,
                .Title = TitleOf(ReportKind.ActivityLog),
                .Subtitle = RangeText(fromDate, toDate) & "  ·  " & If(Not oneUser, "Everyone", If(list.Count > 0 AndAlso list(0).UserName IsNot Nothing, list(0).UserName, "One account")),
                .SummaryText = $"{Plural(list.Count, "entry", "entries")}  ·  {Plural(people, "person", "people")}" &
                               If(truncated, $"  ·  Only the first {ActivityLimit:N0} are shown; choose a shorter range", ""),
                .FileStem = $"Activity Log {fromDate:yyyy-MM-dd} to {toDate:yyyy-MM-dd}"}
            d.DataSets("Rows") = rows
            Return d
        End Function

        ' ---------------------------------------------------------------- text helpers
        Public Shared Function Share(part As Integer, whole As Integer) As String
            If whole <= 0 Then Return "–"
            Return CInt(Math.Round(100.0 * part / whole, MidpointRounding.AwayFromZero)).ToString() & "%"
        End Function

        Public Shared Function Duration(minutes As Integer) As String
            Dim h = minutes \ 60, m = minutes Mod 60
            If h = 0 Then Return $"{m} min"
            Return If(m = 0, $"{h} h", $"{h} h {m} min")
        End Function

        Public Shared Function HourLabel(hour As Integer) As String
            Dim t = New DateTime(2000, 1, 1, hour, 0, 0)
            Return $"{t.ToString("h tt", En)} – {t.AddHours(1).ToString("h tt", En)}"
        End Function

        Public Shared Function RangeText(fromDate As DateTime, toDate As DateTime) As String
            If fromDate.Date = toDate.Date Then Return fromDate.ToString("ddd, MMM d, yyyy", En)
            Return $"{fromDate.ToString("MMM d, yyyy", En)} – {toDate.ToString("MMM d, yyyy", En)}"
        End Function

        Private Shared Function Plural(n As Integer, one As String, Optional many As String = Nothing) As String
            Return $"{n:N0} {If(n = 1, one, If(many, one & "s"))}"
        End Function

        Private Shared Function SafeName(s As String) As String
            Dim bad = IO.Path.GetInvalidFileNameChars()
            Return New String(s.Select(Function(ch) If(bad.Contains(ch), "-"c, ch)).ToArray()).Trim()
        End Function

    End Class

End Namespace
