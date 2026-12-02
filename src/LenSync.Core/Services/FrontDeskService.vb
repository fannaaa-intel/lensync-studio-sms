Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>
    ''' The front desk's reads (PLAN.md §6.4–§6.5, Sprint 4): Today's KPI cards, day and week timelines, the
    ''' bookings calendar, the "Needs confirmation" list with its ready-to-paste message, and the appointment slip.
    ''' Hours and closed dates come from the same <see cref="ScheduleRules"/> the availability calendar uses.
    ''' Everything here is read-only; status changes go through <see cref="AppointmentService"/>.
    ''' </summary>
    Public NotInheritable Class FrontDeskService

        ''' <summary>Statuses shown on timelines and counted as sessions: they hold (or held) studio time.</summary>
        Public Shared ReadOnly SessionStatuses As AppointmentStatus() = {
            AppointmentStatus.Pending, AppointmentStatus.Confirmed, AppointmentStatus.CheckedIn, AppointmentStatus.Completed}

        ''' <summary>Printed under "Reminders" on every slip.</summary>
        Public Shared ReadOnly SlipReminders As String() = {
            "Please arrive 10 minutes before your time.",
            "A late start shortens the session, because the next client's time can't move.",
            "To reschedule, message us at least one day ahead and quote your reference code."}

        Private Const TimelineLimit As Integer = 1000
        Private Shared ReadOnly En As CultureInfo = CultureInfo.GetCultureInfo("en-US")

        Private ReadOnly _repo As IAppointmentRepository
        Private ReadOnly _studio As IStudioSettingsRepository
        Private ReadOnly _clock As IClock

        Public Sub New(repo As IAppointmentRepository, studio As IStudioSettingsRepository, Optional timeSource As IClock = Nothing)
            _repo = repo
            _studio = studio
            _clock = If(timeSource, Common.Clock.Current)
        End Sub

        Public ReadOnly Property Now As DateTime
            Get
                Return _clock.Now
            End Get
        End Property

        ' ---------------------------------------------------------------- dates
        ''' <summary>Monday of the ISO week that contains <paramref name="d"/>.</summary>
        Public Shared Function WeekStart(d As DateTime) As DateTime
            Return d.Date.AddDays(1 - BusinessHour.IsoWeekday(d))
        End Function

        ' ---------------------------------------------------------------- KPIs
        Public Function GetKpis() As FrontDeskKpis
            Dim today = _clock.Now.Date
            Dim monday = WeekStart(today)
            Dim fromDate = If(today.AddDays(-29) < monday, today.AddDays(-29), monday)
            Dim toDate = If(today.AddDays(2) > monday.AddDays(7), today.AddDays(2), monday.AddDays(7))
            Return BuildKpis(_repo.DayTotals(fromDate, toDate), today)
        End Function

        ''' <summary>
        ''' Today's sessions; Pending today and tomorrow; sessions this ISO week; and the cancellation rate of
        ''' appointments due in the last 30 days (today included). Rescheduled rows are left out of the rate because
        ''' the booking that replaced them is counted instead.
        ''' </summary>
        Public Shared Function BuildKpis(totals As IEnumerable(Of DayStatusTotal), today As DateTime) As FrontDeskKpis
            Dim k As New FrontDeskKpis()
            Dim monday = WeekStart(today)
            Dim rateFrom = today.Date.AddDays(-29)
            For Each t In totals
                Dim d = t.Day.Date
                Dim isSession = SessionStatuses.Contains(t.Status)
                If isSession AndAlso d = today.Date Then k.TodaySessions += t.Count
                If isSession AndAlso d >= monday AndAlso d < monday.AddDays(7) Then k.WeekSessions += t.Count
                If t.Status = AppointmentStatus.Pending AndAlso d >= today.Date AndAlso d <= today.Date.AddDays(1) Then k.PendingConfirmations += t.Count
                If d >= rateFrom AndAlso d <= today.Date AndAlso t.Status <> AppointmentStatus.Rescheduled Then
                    k.BookedLast30 += t.Count
                    If t.Status = AppointmentStatus.Cancelled Then k.CancelledLast30 += t.Count
                End If
            Next
            Return k
        End Function

        ' ---------------------------------------------------------------- timelines
        ''' <summary>One day's column: hours, closed reason and the sessions that hold time.</summary>
        Public Function GetDay(d As DateTime) As ScheduleDay
            Return GetDays(d.Date, 1)(0)
        End Function

        ''' <summary>Monday to Sunday of the week that contains <paramref name="anyDay"/>.</summary>
        Public Function GetWeek(anyDay As DateTime) As List(Of ScheduleDay)
            Return GetDays(WeekStart(anyDay), 7)
        End Function

        Private Function GetDays(first As DateTime, count As Integer) As List(Of ScheduleDay)
            Dim last = first.AddDays(count)
            Dim snap = _repo.LoadSchedule(first, last)
            Dim f As New AppointmentFilter With {.FromDate = first, .ToDate = last, .Limit = TimelineLimit}
            f.Statuses.AddRange(SessionStatuses)
            Return BuildDays(snap, _repo.Search(f), first, count)
        End Function

        Public Shared Function BuildDays(snap As ScheduleSnapshot, items As IEnumerable(Of AppointmentListItem), first As DateTime, count As Integer) As List(Of ScheduleDay)
            Dim list As New List(Of ScheduleDay)
            For i = 0 To count - 1
                Dim d = first.Date.AddDays(i)
                Dim day As New ScheduleDay With {.Date = d, .ClosedReason = ScheduleRules.ClosedReason(snap, d)}
                Dim h = ScheduleRules.HoursFor(snap, d)
                If day.ClosedReason Is Nothing AndAlso h IsNot Nothing Then
                    day.OpensAt = h.OpensAt
                    day.ClosesAt = h.ClosesAt
                End If
                day.Items.AddRange(items.Where(Function(a) a.StartAt.Date = d AndAlso SessionStatuses.Contains(a.Status)).OrderBy(Function(a) a.StartAt))
                list.Add(day)
            Next
            Return list
        End Function

        ' ---------------------------------------------------------------- calendar
        Public Function GetMonth(month As DateTime) As CalendarMonth
            Dim first = New DateTime(month.Year, month.Month, 1)
            Dim nextMonth = first.AddMonths(1)
            Return BuildMonth(first, _repo.DayTotals(first, nextMonth), _repo.LoadSchedule(first, nextMonth))
        End Function

        Public Shared Function BuildMonth(month As DateTime, totals As IEnumerable(Of DayStatusTotal), snap As ScheduleSnapshot) As CalendarMonth
            Dim first = New DateTime(month.Year, month.Month, 1)
            Dim m As New CalendarMonth With {.Month = first}
            Dim byDay = totals.GroupBy(Function(t) t.Day.Date).ToDictionary(Function(g) g.Key, Function(g) g.ToList())
            Dim d = first
            While d.Month = first.Month
                Dim cd As New CalendarDay With {.Date = d, .ClosedReason = ScheduleRules.ClosedReason(snap, d)}
                If cd.ClosedReason Is Nothing Then
                    Dim h = ScheduleRules.HoursFor(snap, d)
                    cd.OpenMinutes = CInt((h.ClosesAt - h.OpensAt).TotalMinutes)
                End If
                Dim rows As List(Of DayStatusTotal) = Nothing
                If byDay.TryGetValue(d, rows) Then
                    For Each t In rows
                        If SessionStatuses.Contains(t.Status) Then
                            cd.Sessions += t.Count
                            cd.BookedMinutes += t.Minutes
                        End If
                        If t.Status = AppointmentStatus.Pending Then cd.Pending += t.Count
                        If t.Status = AppointmentStatus.Cancelled Then cd.Cancelled += t.Count
                    Next
                End If
                cd.BusyLevel = BusyLevel(cd.Sessions, cd.BookedMinutes, cd.OpenMinutes)
                m.Days.Add(cd)
                d = d.AddDays(1)
            End While
            Return m
        End Function

        ''' <summary>
        ''' 0 when there are no sessions; otherwise 1–4 by the share of the open time that is booked: under 25 %,
        ''' under 50 %, under 75 %, then 75 % or more. Sessions on a day without hours (closed later) count as 4.
        ''' </summary>
        Public Shared Function BusyLevel(sessions As Integer, bookedMinutes As Integer, openMinutes As Integer) As Integer
            If sessions <= 0 Then Return 0
            If openMinutes <= 0 Then Return 4
            Dim share = bookedMinutes / CDbl(openMinutes)
            If share < 0.25 Then Return 1
            If share < 0.5 Then Return 2
            If share < 0.75 Then Return 3
            Return 4
        End Function

        ' ---------------------------------------------------------------- confirmations
        ''' <summary>Pending appointments for today and tomorrow, earliest first (PLAN.md §6.4 confirmation list).</summary>
        Public Function NeedsConfirmation() As List(Of AppointmentListItem)
            Dim today = _clock.Now.Date
            Dim f As New AppointmentFilter With {.FromDate = today, .ToDate = today.AddDays(2), .Limit = TimelineLimit}
            f.Statuses.Add(AppointmentStatus.Pending)
            Return _repo.Search(f).Where(Function(a) a.Status = AppointmentStatus.Pending).OrderBy(Function(a) a.StartAt).ToList()
        End Function

        ''' <summary>The confirmation text for one appointment, with the studio's name from its profile.</summary>
        Public Function ConfirmationText(appointmentId As Integer) As String
            Dim d = _repo.GetDetail(appointmentId)
            If d Is Nothing Then Return Nothing
            Dim p = _studio.GetProfile()
            Return ConfirmationMessage(If(p Is Nothing, Nothing, p.StudioName), d.ClientName, d.PackageName, d.StartAt, d.RefCode)
        End Function

        ''' <summary>
        ''' Ready-to-paste confirmation for Messenger or SMS: studio name, date, time, package and reference code
        ''' (PLAN.md §6.4). No gateway is involved, so it stays within scope.
        ''' </summary>
        Public Shared Function ConfirmationMessage(studioName As String, clientName As String, packageName As String, startAt As DateTime, refCode As String) As String
            Dim first = FirstName(clientName)
            Dim studio = If(String.IsNullOrWhiteSpace(studioName), "the studio", studioName.Trim())
            Dim greet = If(first.Length > 0, $"Hi {first}! ", "Hi! ")
            Return greet & $"This is {studio}. We have your {packageName.Trim()} session on {startAt.ToString("ddd, MMM d", En)} at {startAt.ToString("h:mm tt", En)} " &
                   $"(reference {refCode}). Please reply YES to confirm. Kindly arrive 10 minutes early. Thank you!"
        End Function

        Public Shared Function FirstName(fullName As String) As String
            Dim s = If(fullName, String.Empty).Trim()
            If s.Length = 0 Then Return String.Empty
            Dim i = s.IndexOf(" "c)
            Return If(i < 0, s, s.Substring(0, i))
        End Function

        ' ---------------------------------------------------------------- slip
        ''' <summary>The slip for one appointment, or Nothing when it doesn't exist.</summary>
        Public Function GetSlip(appointmentId As Integer) As AppointmentSlip
            Dim d = _repo.GetDetail(appointmentId)
            If d Is Nothing Then Return Nothing
            Return BuildSlip(d, _studio.GetProfile(), _studio.GetLogo(), _clock.Now)
        End Function

        Public Shared Function BuildSlip(d As AppointmentDetail, profile As StudioProfile, logo As Byte(), now As DateTime) As AppointmentSlip
            Dim p = If(profile, New StudioProfile())
            Dim contact = String.Join(" · ", {If(String.IsNullOrWhiteSpace(p.ContactNo), Nothing, p.ContactNo.Trim()),
                                               If(String.IsNullOrWhiteSpace(p.Email), Nothing, p.Email.Trim())}.Where(Function(x) x IsNot Nothing))
            Dim lines = {If(String.IsNullOrWhiteSpace(p.Address), Nothing, p.Address.Trim()), If(contact.Length = 0, Nothing, contact)}.Where(Function(x) x IsNot Nothing)
            Return New AppointmentSlip With {
                .StudioName = If(String.IsNullOrWhiteSpace(p.StudioName), "Photo studio", p.StudioName.Trim()),
                .StudioLines = String.Join(Environment.NewLine, lines),
                .Logo = If(logo IsNot Nothing AndAlso logo.Length > 0, logo, Nothing),
                .RefCode = d.RefCode,
                .StatusText = StatusCodes.Display(d.Status).ToUpperInvariant(),
                .ClientName = d.ClientName,
                .ClientMobile = Validators.FormatMobile(d.MobileNo),
                .DateText = d.StartAt.ToString("dddd, MMM d, yyyy", En),
                .TimeText = $"{d.StartAt.ToString("h:mm tt", En)} – {d.EndAt.ToString("h:mm tt", En)} ({d.DurationMin} min)",
                .PackageText = d.PackageName,
                .AddonsText = If(d.Lines.Count = 0, "None", String.Join(Environment.NewLine, d.Lines.Select(Function(l) $"{l.Name} × {l.Qty}"))),
                .PaxText = If(d.PaxCount = 1, "1 person", $"{d.PaxCount} people"),
                .PhotographerText = If(String.IsNullOrWhiteSpace(d.PhotographerName), "To be assigned", d.PhotographerName),
                .NotesText = If(String.IsNullOrWhiteSpace(d.Notes), String.Empty, d.Notes.Trim()),
                .RemindersText = String.Join(Environment.NewLine, SlipReminders.Select(Function(r) "•  " & r)),
                .PrintedText = $"Printed {now.ToString("MMM d, yyyy", En)}, {now.ToString("h:mm tt", En)}"}
        End Function

    End Class

End Namespace
