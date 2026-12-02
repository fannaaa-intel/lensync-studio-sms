Option Strict On
Option Explicit On
Option Infer On

Namespace Models

    ' =====================================================================================
    ' Front desk (PLAN.md §6.5, Sprint 4): Today board, bookings calendar, confirmation list, slip.
    ' One studio space: every timeline is a single column per day.
    ' =====================================================================================

    ''' <summary>One row of the per-day totals query: appointments of one status that start on one day.</summary>
    Public Class DayStatusTotal
        Public Property Day As DateTime
        Public Property Status As AppointmentStatus
        Public Property Count As Integer
        ''' <summary>Sum of the sessions' lengths in minutes.</summary>
        Public Property Minutes As Integer
    End Class

    ''' <summary>The four KPI cards of the Today board.</summary>
    Public Class FrontDeskKpis
        ''' <summary>Today's sessions that hold or held time (Pending, Confirmed, Checked-in, Completed).</summary>
        Public Property TodaySessions As Integer
        ''' <summary>Pending appointments today and tomorrow.</summary>
        Public Property PendingConfirmations As Integer
        ''' <summary>Sessions in the current ISO week (Monday to Sunday), same statuses as <see cref="TodaySessions"/>.</summary>
        Public Property WeekSessions As Integer
        ''' <summary>Cancelled appointments that were due in the last 30 days (today included).</summary>
        Public Property CancelledLast30 As Integer
        ''' <summary>All appointments due in the last 30 days except Rescheduled ones (their replacement is counted instead).</summary>
        Public Property BookedLast30 As Integer

        ''' <summary>Cancelled ÷ booked over the last 30 days, or Nothing when nothing was booked.</summary>
        Public ReadOnly Property CancellationRate As Double?
            Get
                If BookedLast30 <= 0 Then Return Nothing
                Return CancelledLast30 / CDbl(BookedLast30)
            End Get
        End Property

        ''' <summary>"12%", or "–" when there is nothing to measure.</summary>
        Public ReadOnly Property CancellationRateText As String
            Get
                Dim r = CancellationRate
                If Not r.HasValue Then Return "–"
                Return CInt(Math.Round(r.Value * 100, MidpointRounding.AwayFromZero)).ToString() & "%"
            End Get
        End Property
    End Class

    ''' <summary>One day of the bookings calendar (month view).</summary>
    Public Class CalendarDay
        Public Property [Date] As DateTime
        ''' <summary>Sessions that hold or held time: Pending, Confirmed, Checked-in, Completed.</summary>
        Public Property Sessions As Integer
        Public Property Pending As Integer
        Public Property Cancelled As Integer
        Public Property BookedMinutes As Integer
        ''' <summary>Opening hours in minutes (0 when closed).</summary>
        Public Property OpenMinutes As Integer
        ''' <summary>Why the studio is closed, or Nothing when it's open.</summary>
        Public Property ClosedReason As String
        ''' <summary>0 = no sessions, 1–4 = share of the open time booked (under 25 %, 50 %, 75 %, then 75 % and more).</summary>
        Public Property BusyLevel As Integer

        Public ReadOnly Property IsClosed As Boolean
            Get
                Return ClosedReason IsNot Nothing
            End Get
        End Property

        ''' <summary>"3 sessions", "1 session" or "Free".</summary>
        Public ReadOnly Property SessionsText As String
            Get
                If Sessions = 0 Then Return "Free"
                Return If(Sessions = 1, "1 session", $"{Sessions} sessions")
            End Get
        End Property

        Public ReadOnly Property BusyName As String
            Get
                Select Case BusyLevel
                    Case 0 : Return "No sessions"
                    Case 1 : Return "Quiet"
                    Case 2 : Return "Steady"
                    Case 3 : Return "Busy"
                    Case Else : Return "Very busy"
                End Select
            End Get
        End Property
    End Class

    ''' <summary>A month of <see cref="CalendarDay"/>.</summary>
    Public Class CalendarMonth
        Public Property Month As DateTime
        Public Property Days As New List(Of CalendarDay)

        Public Function DayOf(d As DateTime) As CalendarDay
            Return Days.FirstOrDefault(Function(x) x.Date = d.Date)
        End Function
    End Class

    ''' <summary>One column of a timeline: the day's hours and the sessions that hold time on it.</summary>
    Public Class ScheduleDay
        Public Property [Date] As DateTime
        Public Property OpensAt As TimeSpan?
        Public Property ClosesAt As TimeSpan?
        ''' <summary>Why the studio is closed, or Nothing when it's open.</summary>
        Public Property ClosedReason As String
        ''' <summary>Pending, Confirmed, Checked-in and Completed sessions, by start time.</summary>
        Public Property Items As New List(Of AppointmentListItem)

        Public ReadOnly Property IsClosed As Boolean
            Get
                Return ClosedReason IsNot Nothing
            End Get
        End Property
    End Class

    ''' <summary>
    ''' Everything the A5 appointment slip prints (PLAN.md §6.4), already formatted. The RDLC binds to these
    ''' property names. No amounts: the slip isn't a receipt (billing is out of scope).
    ''' </summary>
    Public Class AppointmentSlip
        Public Property StudioName As String = String.Empty
        ''' <summary>Address, then contact number and email, one per line.</summary>
        Public Property StudioLines As String = String.Empty
        ''' <summary>PNG bytes of the studio logo (the app supplies its mark when the studio has none).</summary>
        Public Property Logo As Byte()
        Public Property RefCode As String = String.Empty
        Public Property StatusText As String = String.Empty
        Public Property ClientName As String = String.Empty
        Public Property ClientMobile As String = String.Empty
        Public Property DateText As String = String.Empty
        Public Property TimeText As String = String.Empty
        Public Property PackageText As String = String.Empty
        Public Property AddonsText As String = String.Empty
        Public Property PaxText As String = String.Empty
        Public Property PhotographerText As String = String.Empty
        Public Property NotesText As String = String.Empty
        Public Property RemindersText As String = String.Empty
        Public Property PrintedText As String = String.Empty
    End Class

End Namespace
