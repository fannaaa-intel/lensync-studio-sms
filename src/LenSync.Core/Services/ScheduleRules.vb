Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>
    ''' The one scheduling rule (PLAN.md §6.4). <see cref="AvailabilityService"/> offers a time only when
    ''' <see cref="Check"/> passes, and <see cref="SchedulingService"/> runs the same <see cref="Check"/> inside the
    ''' booking transaction, so a time shown as free is always bookable (CLAUDE.md).
    '''
    ''' A start time is bookable when, in this order:
    '''   • the length is positive;
    '''   • it is on the slot grid (minutes since midnight divisible by the slot step, no seconds);
    '''   • it isn't in the past ("now" rounded down to the slot step, so a walk-in at 10:03 can still take 10:00);
    '''   • the day isn't a closed weekday or a closed date;
    '''   • the day hasn't reached the slots the Owner set for that date (v1.9: no slots set = no limit);
    '''   • it starts at or after opening and ends at or before closing (the buffer applies between sessions only);
    '''   • no active appointment satisfies  existing.start &lt; new.end + buffer AND existing.end + buffer &gt; new.start.
    ''' </summary>
    Public NotInheritable Class ScheduleRules

        Private Sub New()
        End Sub

        ''' <summary>Morning is before 12:00 PM, Afternoon 12:00–5:00 PM, Evening from 5:00 PM (design/README.md assumption 3).</summary>
        Public Shared ReadOnly AfternoonStarts As New TimeSpan(12, 0, 0)
        Public Shared ReadOnly EveningStarts As New TimeSpan(17, 0, 0)

        ''' <summary>Chips are offered every quarter hour, plus the first free time of every free window.</summary>
        Public Const ChipEveryMin As Integer = 15

        Private Shared ReadOnly En As CultureInfo = CultureInfo.GetCultureInfo("en-US")

        ''' <summary>The §6.4 overlap rule with the buffer between sessions.</summary>
        Public Shared Function Overlaps(existingStart As DateTime, existingEnd As DateTime, newStart As DateTime, newEnd As DateTime, bufferMin As Integer) As Boolean
            Return existingStart < newEnd.AddMinutes(bufferMin) AndAlso existingEnd.AddMinutes(bufferMin) > newStart
        End Function

        ''' <summary>The weekday's hours, or Nothing when the weekday has no row.</summary>
        Public Shared Function HoursFor(snapshot As ScheduleSnapshot, d As DateTime) As BusinessHour
            Dim iso = BusinessHour.IsoWeekday(d)
            Return snapshot.Hours.FirstOrDefault(Function(h) h.Weekday = iso)
        End Function

        ''' <summary>Why the studio is closed on <paramref name="d"/>, or Nothing when it's open.</summary>
        Public Shared Function ClosedReason(snapshot As ScheduleSnapshot, d As DateTime) As String
            Dim cd = snapshot.ClosedDates.FirstOrDefault(Function(c) c.Date.Date = d.Date)
            If cd IsNot Nothing Then Return If(String.IsNullOrWhiteSpace(cd.Reason), "Closed date", cd.Reason.Trim())
            Dim h = HoursFor(snapshot, d)
            If h Is Nothing OrElse h.IsClosed OrElse h.ClosesAt <= h.OpensAt Then
                Return "Closed on " & d.ToString("dddd", En) & "s"
            End If
            Return Nothing
        End Function

        ''' <summary>A closed reason as a status line: "Closed on Mondays", "Closed: Rizal Day" (never "Closed: Closed …").</summary>
        Public Shared Function ClosedText(reason As String) As String
            Dim r = If(reason, String.Empty).Trim()
            If r.StartsWith("Closed", StringComparison.OrdinalIgnoreCase) Then Return r
            Return If(r.Length = 0, "Closed", "Closed: " & r)
        End Function

        ''' <summary>
        ''' The reason to add after a sentence that already says the studio is closed: " (Rizal Day)", or nothing when the
        ''' reason is only "Closed on Mondays" or "Closed date".
        ''' </summary>
        Public Shared Function ClosedNote(reason As String) As String
            Dim r = If(reason, String.Empty).Trim()
            If r.Length = 0 OrElse r = "Closed date" OrElse r.StartsWith("Closed on ", StringComparison.OrdinalIgnoreCase) Then Return String.Empty
            Return $" ({r})"
        End Function

        ''' <summary>
        ''' The slots the Owner set for <paramref name="d"/>, or Nothing: dates without set slots have no limit, only the
        ''' opening hours and the other bookings (v1.9: the every-day limit is gone).
        ''' </summary>
        Public Shared Function SessionLimit(snapshot As ScheduleSnapshot, d As DateTime) As Integer?
            Dim own = snapshot.DayLimits.FirstOrDefault(Function(x) x.Date.Date = d.Date)
            If own Is Nothing Then Return Nothing
            Return own.MaxSessions
        End Function

        ''' <summary>Active sessions that start on <paramref name="d"/>, leaving out the one being edited or rescheduled.</summary>
        Public Shared Function SessionsOn(snapshot As ScheduleSnapshot, d As DateTime, Optional excludeId As Integer? = Nothing) As Integer
            Return snapshot.Busy.Where(Function(b) b.StartAt.Date = d.Date AndAlso Not (excludeId.HasValue AndAlso b.AppointmentId = excludeId.Value)).Count()
        End Function

        ''' <summary>"Now" rounded down to the slot step: the earliest start time that isn't in the past.</summary>
        Public Shared Function EarliestStart(now As DateTime, slotStepMin As Integer) As DateTime
            Dim stepMin = Math.Max(1, slotStepMin)
            Dim minutes = CInt(Math.Floor(now.TimeOfDay.TotalMinutes))
            Return now.Date.AddMinutes(minutes - minutes Mod stepMin)
        End Function

        Public Shared Function IsOnGrid(t As DateTime, slotStepMin As Integer) As Boolean
            Dim stepMin = Math.Max(1, slotStepMin)
            If t.Second <> 0 OrElse t.Millisecond <> 0 Then Return False
            Return CInt(t.TimeOfDay.TotalMinutes) Mod stepMin = 0
        End Function

        Public Shared Function PartOf(t As DateTime) As DayPart
            If t.TimeOfDay < AfternoonStarts Then Return DayPart.Morning
            If t.TimeOfDay < EveningStarts Then Return DayPart.Afternoon
            Return DayPart.Evening
        End Function

        ''' <summary>
        ''' Checks one start time. <paramref name="excludeId"/> is the appointment being edited or rescheduled,
        ''' whose own time must not block it.
        ''' </summary>
        Public Shared Function Check(snapshot As ScheduleSnapshot, startAt As DateTime, durationMin As Integer, now As DateTime, Optional excludeId As Integer? = Nothing) As SlotCheck
            If durationMin <= 0 Then Return Fail(SlotProblem.InvalidLength, "Choose a package so LenSync knows how long the session is.")
            Dim stepMin = Math.Max(1, snapshot.SlotStepMin)
            If Not IsOnGrid(startAt, stepMin) Then
                Return Fail(SlotProblem.OffGrid, $"Start times go in {stepMin}-minute steps. Pick a time from the list.")
            End If
            Dim endAt = startAt.AddMinutes(durationMin)
            If startAt < EarliestStart(now, stepMin) Then
                Return Fail(SlotProblem.Past, $"{Moment(startAt)} has already passed. Pick a later time.")
            End If
            Dim reason = ClosedReason(snapshot, startAt)
            If reason IsNot Nothing Then
                Return Fail(SlotProblem.Closed, $"The studio is closed on {startAt.ToString("ddd, MMM d, yyyy", En)}{ClosedNote(reason)}.")
            End If
            Dim limit = SessionLimit(snapshot, startAt)
            If limit.HasValue AndAlso SessionsOn(snapshot, startAt, excludeId) >= limit.Value Then
                Return Fail(SlotProblem.DayLimit, $"{startAt.ToString("ddd, MMM d, yyyy", En)} already has {limit.Value} {If(limit.Value = 1, "session", "sessions")}, the most the studio takes that day. Pick another day, or raise its slots in Settings → Daily slots.")
            End If
            Dim h = HoursFor(snapshot, startAt)
            Dim opens = startAt.Date.Add(h.OpensAt)
            Dim closes = startAt.Date.Add(h.ClosesAt)
            If startAt < opens Then
                Return Fail(SlotProblem.OutsideHours, $"The studio opens at {opens.ToString("h:mm tt", En)} on {startAt.ToString("dddd", En)}s.")
            End If
            If endAt > closes Then
                Return Fail(SlotProblem.OutsideHours, $"A {durationMin}-minute session from {startAt.ToString("h:mm tt", En)} would end at {endAt.ToString("h:mm tt", En)}, after closing ({closes.ToString("h:mm tt", En)}).")
            End If
            Dim buffer = Math.Max(0, snapshot.BufferMin)
            For Each b In snapshot.Busy.OrderBy(Function(x) x.StartAt)
                If excludeId.HasValue AndAlso b.AppointmentId = excludeId.Value Then Continue For
                If Overlaps(b.StartAt, b.EndAt, startAt, endAt, buffer) Then
                    Dim who = If(String.IsNullOrWhiteSpace(b.ClientName), "", ", " & b.ClientName)
                    Dim msg = $"That time is taken: {b.RefCode}{who} is booked {b.StartAt.ToString("h:mm", En)}–{b.EndAt.ToString("h:mm tt", En)}"
                    msg &= If(buffer > 0, $", and sessions need {buffer} minutes in between.", ".")
                    Return New SlotCheck With {.Problem = SlotProblem.Conflict, .Message = msg, .ConflictWith = b}
                End If
            Next
            Return New SlotCheck With {.Problem = SlotProblem.None}
        End Function

        ''' <summary>
        ''' Start times worth checking on <paramref name="d"/>: on the slot grid, from opening (or now, for today)
        ''' up to the last start that still ends by closing. Empty when closed or when the length doesn't fit.
        ''' </summary>
        Public Shared Function CandidateStarts(snapshot As ScheduleSnapshot, d As DateTime, durationMin As Integer, now As DateTime?) As List(Of DateTime)
            Dim list As New List(Of DateTime)
            If durationMin <= 0 OrElse ClosedReason(snapshot, d) IsNot Nothing Then Return list
            Dim h = HoursFor(snapshot, d)
            Dim stepMin = Math.Max(1, snapshot.SlotStepMin)
            Dim first = d.Date.Add(h.OpensAt)
            Dim openMin = CInt(Math.Ceiling(h.OpensAt.TotalMinutes))
            If openMin Mod stepMin <> 0 Then first = d.Date.AddMinutes(openMin + stepMin - openMin Mod stepMin)
            If now.HasValue Then
                Dim earliest = EarliestStart(now.Value, stepMin)
                If earliest > first Then first = earliest
            End If
            Dim last = d.Date.Add(h.ClosesAt).AddMinutes(-durationMin)
            Dim t = first
            While t <= last AndAlso t.Date = d.Date
                list.Add(t)
                t = t.AddMinutes(stepMin)
            End While
            Return list
        End Function

        Private Shared Function Fail(p As SlotProblem, message As String) As SlotCheck
            Return New SlotCheck With {.Problem = p, .Message = message}
        End Function

        Private Shared Function Moment(t As DateTime) As String
            Return t.ToString("ddd, MMM d, yyyy", En) & " at " & t.ToString("h:mm tt", En)
        End Function

    End Class

End Namespace
