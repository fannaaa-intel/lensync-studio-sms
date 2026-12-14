Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>
    ''' The conflict engine (PLAN.md §6.4). Every create, reschedule and length-changing edit goes through
    ''' <see cref="Book"/>: the repository locks the single <c>studio_profile</c> row, reloads the day, and only writes
    ''' if <see cref="ScheduleRules.Check"/> passes on that fresh data. <see cref="AvailabilityService"/> uses the
    ''' same <see cref="ScheduleRules.Check"/>, so the calendar and the save can never disagree.
    ''' </summary>
    Public NotInheritable Class SchedulingService

        Private ReadOnly _repo As IAppointmentRepository
        Private ReadOnly _clock As IClock

        Public Sub New(repo As IAppointmentRepository, Optional timeSource As IClock = Nothing)
            _repo = repo
            _clock = If(timeSource, Common.Clock.Current)
        End Sub

        ''' <summary>Checks a start time without booking it (no lock). The save checks again under the lock.</summary>
        Public Function CheckSlot(startAt As DateTime, durationMin As Integer, Optional excludeId As Integer? = Nothing) As SlotCheck
            Dim snap = _repo.LoadSchedule(startAt.Date.AddDays(-1), startAt.Date.AddDays(2))
            Return ScheduleRules.Check(snap, startAt, durationMin, _clock.Now, excludeId)
        End Function

        ''' <summary>
        ''' Writes a booking inside the locked transaction. New and reschedule: the full rule. Edit: the session keeps
        ''' its start, so only a longer session is checked (against closing time and the other bookings); a session
        ''' that is shorter or the same length can't create a conflict.
        ''' </summary>
        Public Function Book(write As BookingWrite) As Result(Of BookingOutcome)
            If write Is Nothing Then Throw New ArgumentNullException(NameOf(write))
            Dim duration = CInt((write.EndAt - write.StartAt).TotalMinutes)
            Dim exclude = If(write.UpdateId, write.RescheduleFromId)
            Dim isEdit = write.UpdateId.HasValue
            Return _repo.Book(write,
                Function(snap As ScheduleSnapshot) As Result
                    If isEdit Then
                        Dim current = snap.Busy.FirstOrDefault(Function(b) b.AppointmentId = write.UpdateId.Value)
                        If current IsNot Nothing AndAlso write.EndAt <= current.EndAt Then Return Result.Success()
                        ' The start was valid when it was booked; an edit doesn't move it, so "now" is the start itself
                        ' (an edit of today's session isn't refused for having started).
                        Dim e = ScheduleRules.Check(snap, write.StartAt, duration, write.StartAt, exclude)
                        Return If(e.Ok, Result.Success(), Result.Fail(e.Message, "time"))
                    End If
                    Dim c = ScheduleRules.Check(snap, write.StartAt, duration, _clock.Now, exclude)
                    Return If(c.Ok, Result.Success(), Result.Fail(c.Message, "time"))
                End Function)
        End Function

    End Class

    ''' <summary>
    ''' The availability calendar's numbers (PLAN.md §6.5A): one appointments query per month, everything else in
    ''' memory. A start time is "free" exactly when <see cref="ScheduleRules.Check"/> passes, the same call the
    ''' booking transaction makes.
    ''' </summary>
    Public NotInheritable Class AvailabilityService

        Private ReadOnly _repo As IAppointmentRepository
        Private ReadOnly _clock As IClock

        Public Sub New(repo As IAppointmentRepository, Optional timeSource As IClock = Nothing)
            _repo = repo
            _clock = If(timeSource, Common.Clock.Current)
        End Sub

        ''' <summary>
        ''' Every day of <paramref name="month"/> for a session of <paramref name="durationMin"/> minutes.
        ''' <paramref name="excludeId"/> is the appointment being rescheduled (its own time counts as free).
        ''' </summary>
        Public Function GetMonth(month As DateTime, durationMin As Integer, Optional excludeId As Integer? = Nothing) As MonthAvailability
            Dim first = New DateTime(month.Year, month.Month, 1)
            ' One day of margin on each side, like the booking transaction, so buffers at the edges match exactly.
            Dim snap = _repo.LoadSchedule(first.AddDays(-1), first.AddMonths(1).AddDays(1))
            Return BuildMonth(snap, first, durationMin, _clock.Now, excludeId)
        End Function

        Public Function GetDay(d As DateTime, durationMin As Integer, Optional excludeId As Integer? = Nothing) As DayAvailability
            Dim snap = _repo.LoadSchedule(d.Date.AddDays(-1), d.Date.AddDays(2))
            Return BuildDay(snap, d, durationMin, _clock.Now, excludeId)
        End Function

        ''' <summary>The first day on or after <paramref name="fromDate"/> with at least one free time, within <paramref name="maxMonths"/> months.</summary>
        Public Function NextAvailableDay(fromDate As DateTime, durationMin As Integer, Optional excludeId As Integer? = Nothing, Optional maxMonths As Integer = 6) As DayAvailability
            If durationMin <= 0 Then Return Nothing
            Dim start = If(fromDate.Date < _clock.Now.Date, _clock.Now.Date, fromDate.Date)
            Dim month = New DateTime(start.Year, start.Month, 1)
            For i = 0 To maxMonths - 1
                Dim m = GetMonth(month.AddMonths(i), durationMin, excludeId)
                Dim hit = m.Days.FirstOrDefault(Function(d) d.Date >= start AndAlso d.FreeCount > 0)
                If hit IsNot Nothing Then Return hit
            Next
            Return Nothing
        End Function

        Public Shared Function BuildMonth(snap As ScheduleSnapshot, month As DateTime, durationMin As Integer, now As DateTime, Optional excludeId As Integer? = Nothing) As MonthAvailability
            Dim first = New DateTime(month.Year, month.Month, 1)
            Dim result As New MonthAvailability With {.Month = first, .DurationMin = durationMin}
            Dim d = first
            While d.Month = first.Month
                result.Days.Add(BuildDay(snap, d, durationMin, now, excludeId))
                d = d.AddDays(1)
            End While
            Return result
        End Function

        ''' <summary>Day state, free start times and chips for one day (pure: no database).</summary>
        Public Shared Function BuildDay(snap As ScheduleSnapshot, d As DateTime, durationMin As Integer, now As DateTime, Optional excludeId As Integer? = Nothing) As DayAvailability
            Dim day As New DayAvailability With {.Date = d.Date, .DurationMin = durationMin}
            Dim h = ScheduleRules.HoursFor(snap, d)
            If h IsNot Nothing AndAlso Not h.IsClosed Then
                day.OpensAt = h.OpensAt
                day.ClosesAt = h.ClosesAt
            End If
            If d.Date < now.Date Then
                day.State = DayState.Past
                Return day
            End If
            Dim reason = ScheduleRules.ClosedReason(snap, d)
            If reason IsNot Nothing Then
                day.State = DayState.Closed
                day.ClosedReason = reason
                Return day
            End If
            day.SessionLimit = ScheduleRules.SessionLimit(snap, d)
            If day.SessionLimit.HasValue Then
                day.SessionsBooked = ScheduleRules.SessionsOn(snap, d, excludeId)
                If day.SessionsBooked >= day.SessionLimit.Value Then
                    ' Same test ScheduleRules.Check makes, so a limited day offers no time at all.
                    day.State = DayState.Full
                    day.LimitReached = True
                    Return day
                End If
            End If
            Dim candidates = ScheduleRules.CandidateStarts(snap, d, durationMin, now)
            day.PossibleCount = candidates.Count
            If candidates.Count = 0 Then
                ' Today after the last possible start, or a session longer than the day's opening hours.
                Dim wholeDay = ScheduleRules.CandidateStarts(snap, d, durationMin, Nothing)
                day.State = If(d.Date = now.Date AndAlso wholeDay.Count > 0, DayState.Past, DayState.Full)
                Return day
            End If
            For Each s In candidates
                If ScheduleRules.Check(snap, s, durationMin, now, excludeId).Ok Then day.FreeStarts.Add(s)
            Next
            Dim free As New HashSet(Of DateTime)(day.FreeStarts)
            Dim stepMin = Math.Max(1, snap.SlotStepMin)
            For Each s In day.FreeStarts
                Dim onQuarter = CInt(s.TimeOfDay.TotalMinutes) Mod ScheduleRules.ChipEveryMin = 0
                Dim firstOfWindow = Not free.Contains(s.AddMinutes(-stepMin))
                If onQuarter OrElse firstOfWindow Then
                    day.Chips.Add(New TimeChip With {.StartAt = s, .EndAt = s.AddMinutes(durationMin), .Part = ScheduleRules.PartOf(s)})
                End If
            Next
            If day.FreeCount = 0 Then
                day.State = DayState.Full
            ElseIf day.FreeCount * 2 >= day.PossibleCount Then
                day.State = DayState.Open
            Else
                day.State = DayState.FillingUp
            End If
            Return day
        End Function

        ''' <summary>
        ''' Ready-to-paste text for Messenger or SMS, e.g. "Available on Sat, Dec 12 for Family / Barkada (30 min):
        ''' 9:00, 9:35 AM; 1:15, 3:40 PM". Without a package name (the Dashboard, v1.9) only the date and times are written.
        ''' Never contains client details.
        ''' </summary>
        Public Shared Function CopyText(day As DayAvailability, packageName As String) As String
            Dim en = Globalization.CultureInfo.GetCultureInfo("en-US")
            Dim head = day.Date.ToString("ddd, MMM d, yyyy", en)
            If Not String.IsNullOrEmpty(packageName) Then head &= $" for {packageName} ({day.DurationMin} min)"
            Select Case day.State
                Case DayState.Closed : Return $"Sorry, the studio is closed on {day.Date.ToString("ddd, MMM d, yyyy", en)}{ScheduleRules.ClosedNote(day.ClosedReason)}."
                Case DayState.Past : Return $"{day.Date.ToString("ddd, MMM d, yyyy", en)} has passed."
            End Select
            If day.Chips.Count = 0 Then Return "Sorry, " & head & " is fully booked."
            Dim groups = day.Chips.GroupBy(Function(c) c.StartAt.Hour < 12).
                Select(Function(g) String.Join(", ", g.Select(Function(c) c.StartAt.ToString("h:mm", en))) & If(g.Key, " AM", " PM"))
            Return $"Available on {head}: {String.Join("; ", groups)}"
        End Function

    End Class

End Namespace
