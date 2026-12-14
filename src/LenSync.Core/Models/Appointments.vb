Option Strict On
Option Explicit On
Option Infer On

Namespace Models

    ' =====================================================================================
    ' Scheduling inputs (PLAN.md §6.4, §6.5A). One studio space: every active appointment competes
    ' for the same time, so there is no set or lane anywhere in these types.
    ' =====================================================================================

    ''' <summary>An active (Pending) appointment that holds time on the calendar.</summary>
    Public Class BusyBlock
        Public Property AppointmentId As Integer
        Public Property RefCode As String = String.Empty
        Public Property ClientName As String = String.Empty
        Public Property StartAt As DateTime
        Public Property EndAt As DateTime
    End Class

    ''' <summary>
    ''' Everything the scheduling rule needs for a date range: slot step and buffer from the studio profile,
    ''' weekly hours, closed dates in the range and the active appointments that overlap it. Loaded with one
    ''' appointments query (PLAN.md §6.5A "one query per month").
    ''' </summary>
    Public Class ScheduleSnapshot
        Public Property SlotStepMin As Integer = 5
        Public Property BufferMin As Integer = 5
        Public Property Hours As New List(Of BusinessHour)
        Public Property ClosedDates As New List(Of ClosedDate)
        Public Property Busy As New List(Of BusyBlock)
        ''' <summary>Slots the Owner set for single dates in the range. Other dates have no limit (v1.9).</summary>
        Public Property DayLimits As New List(Of DayLimit)
    End Class

    ''' <summary>Why a start time can't be booked. <see cref="None"/> means it can.</summary>
    Public Enum SlotProblem
        None
        ''' <summary>Start is before "now" (rounded down to the slot step).</summary>
        Past
        ''' <summary>Closed weekday or closed date.</summary>
        Closed
        ''' <summary>Starts before opening or ends after closing.</summary>
        OutsideHours
        ''' <summary>Not on the studio's slot grid (e.g. 9:07 with 5-minute steps), or has seconds.</summary>
        OffGrid
        ''' <summary>Overlaps an active appointment once the buffer is added.</summary>
        Conflict
        ''' <summary>Length isn't a positive number of minutes.</summary>
        InvalidLength
        ''' <summary>The day already has as many sessions as the slots set for it (v1.6).</summary>
        DayLimit
    End Enum

    ''' <summary>Result of checking one start time against the shared rule.</summary>
    Public Class SlotCheck
        Public Property Problem As SlotProblem
        Public Property Message As String = String.Empty
        ''' <summary>The appointment it collides with, when <see cref="Problem"/> is Conflict.</summary>
        Public Property ConflictWith As BusyBlock

        Public ReadOnly Property Ok As Boolean
            Get
                Return Problem = SlotProblem.None
            End Get
        End Property
    End Class

    ' =====================================================================================
    ' Availability (PLAN.md §6.5A)
    ' =====================================================================================

    ''' <summary>The five day states of the availability calendar. Every state is also written in words.</summary>
    Public Enum DayState
        ''' <summary>At least half of the day's start times still fit the chosen length.</summary>
        Open
        ''' <summary>Some start times fit, but fewer than half.</summary>
        FillingUp
        ''' <summary>No start time fits the chosen length.</summary>
        Full
        ''' <summary>Closed weekday or closed date.</summary>
        Closed
        ''' <summary>Before today, or today after the last possible start.</summary>
        Past
    End Enum

    ''' <summary>Morning / Afternoon / Evening group of a time chip (cut-offs 12:00 PM and 5:00 PM).</summary>
    Public Enum DayPart
        Morning
        Afternoon
        Evening
    End Enum

    ''' <summary>One bookable start time offered as a button.</summary>
    Public Class TimeChip
        Public Property StartAt As DateTime
        Public Property EndAt As DateTime
        Public Property Part As DayPart
    End Class

    ''' <summary>One day of the availability calendar for a given session length.</summary>
    Public Class DayAvailability
        Public Property [Date] As DateTime
        Public Property State As DayState
        Public Property DurationMin As Integer
        ''' <summary>Start times on the slot grid between opening (or now) and the last start that ends by closing.</summary>
        Public Property PossibleCount As Integer
        ''' <summary>Every start time that passes the rule (5-minute precision).</summary>
        Public Property FreeStarts As New List(Of DateTime)
        ''' <summary>The start times offered as buttons: every quarter hour plus the first free time after each booking.</summary>
        Public Property Chips As New List(Of TimeChip)
        Public Property ClosedReason As String
        Public Property OpensAt As TimeSpan?
        Public Property ClosesAt As TimeSpan?
        ''' <summary>The slots the Owner set for this date, or Nothing when none were set (v1.9).</summary>
        Public Property SessionLimit As Integer?
        ''' <summary>Active sessions starting on this day (only counted when there is a limit).</summary>
        Public Property SessionsBooked As Integer
        ''' <summary>True when the day is Full because it reached its session limit, not because time ran out.</summary>
        Public Property LimitReached As Boolean

        Public ReadOnly Property FreeCount As Integer
            Get
                Return FreeStarts.Count
            End Get
        End Property

        ''' <summary>Slots still free on a date the Owner set slots for; Nothing on every other date.</summary>
        Public ReadOnly Property SlotsLeft As Integer?
            Get
                If Not SessionLimit.HasValue Then Return Nothing
                Return Math.Max(0, SessionLimit.Value - SessionsBooked)
            End Get
        End Property

        ''' <summary>
        ''' Plain words for the day cell: "Closed", "Full", or "5 slots" on a date the Owner set slots for (v1.9, client).
        ''' The number goes down with each booking. Open dates without set slots say nothing.
        ''' </summary>
        Public ReadOnly Property Label As String
            Get
                Select Case State
                    Case DayState.Closed : Return "Closed"
                    Case DayState.Past : Return String.Empty
                    Case DayState.Full : Return "Full"
                    Case Else
                        If Not SlotsLeft.HasValue Then Return String.Empty
                        Return If(SlotsLeft.Value = 1, "1 slot", $"{SlotsLeft.Value} slots")
                End Select
            End Get
        End Property

        Public ReadOnly Property StateName As String
            Get
                Select Case State
                    Case DayState.Open : Return "Open"
                    Case DayState.FillingUp : Return "Filling up"
                    Case DayState.Full : Return "Fully booked"
                    Case DayState.Closed : Return "Closed"
                    Case Else : Return "Past"
                End Select
            End Get
        End Property
    End Class

    ''' <summary>A month of <see cref="DayAvailability"/> for one session length.</summary>
    Public Class MonthAvailability
        Public Property Month As DateTime
        Public Property DurationMin As Integer
        Public Property Days As New List(Of DayAvailability)

        Public Function DayOf(d As DateTime) As DayAvailability
            Return Days.FirstOrDefault(Function(x) x.Date = d.Date)
        End Function
    End Class

    ' =====================================================================================
    ' Appointments
    ' =====================================================================================

    ''' <summary>One add-on line the user picked (quantity ≥ 1).</summary>
    Public Class AddonChoice
        Public Property AddonId As Integer
        Public Property Qty As Integer = 1
    End Class

    ''' <summary>What the appointment drawer submits for New, Edit and Reschedule.</summary>
    Public Class AppointmentInput
        ''' <summary>Set for Edit; Nothing for New and Reschedule.</summary>
        Public Property AppointmentId As Integer?
        Public Property ClientId As Integer
        Public Property PackageId As Integer
        Public Property Addons As New List(Of AddonChoice)
        Public Property PaxCount As Integer = 1
        ''' <summary>Chosen on the availability calendar (Nothing until a time is picked).</summary>
        Public Property StartAt As DateTime?
        Public Property Notes As String
    End Class

    ''' <summary>Price and minutes of one add-on line, copied into <c>appointment_addons</c> at booking time.</summary>
    Public Class AddonLine
        Public Property AddonId As Integer
        Public Property Name As String = String.Empty
        Public Property Qty As Integer
        Public Property UnitPrice As Decimal
        ''' <summary>Extra minutes per unit.</summary>
        Public Property ExtraMin As Integer

        Public ReadOnly Property LineTotal As Decimal
            Get
                Return UnitPrice * Qty
            End Get
        End Property

        Public ReadOnly Property LineMinutes As Integer
            Get
                Return ExtraMin * Qty
            End Get
        End Property
    End Class

    ''' <summary>Session length and quoted amount for a package plus add-ons (PLAN.md §6.4 computed fields).</summary>
    Public Class Quote
        Public Property PackageId As Integer
        Public Property PackageName As String = String.Empty
        Public Property PackageMinutes As Integer
        Public Property BasePrice As Decimal
        Public Property Lines As New List(Of AddonLine)

        Public ReadOnly Property DurationMin As Integer
            Get
                Return PackageMinutes + Lines.Sum(Function(l) l.LineMinutes)
            End Get
        End Property

        Public ReadOnly Property Total As Decimal
            Get
                Return BasePrice + Lines.Sum(Function(l) l.LineTotal)
            End Get
        End Property
    End Class

    ''' <summary>The row the repository writes inside the booking transaction.</summary>
    Public Class BookingWrite
        Public Property ClientId As Integer
        Public Property PackageId As Integer
        Public Property PaxCount As Integer
        Public Property StartAt As DateTime
        Public Property EndAt As DateTime
        Public Property QuotedTotal As Decimal
        Public Property Notes As String
        Public Property Lines As New List(Of AddonLine)
        Public Property CreatedBy As Integer
        ''' <summary>"Now" when the booking is made; its year and month go into the reference code.</summary>
        Public Property CreatedAt As DateTime
        ''' <summary>For a reschedule: the old appointment, which becomes Rescheduled in the same transaction.</summary>
        Public Property RescheduleFromId As Integer?
        ''' <summary>For an edit: the appointment being changed (its own time doesn't block it).</summary>
        Public Property UpdateId As Integer?
        Public Property Remark As String
        Public Property Audit As AuditEntry
    End Class

    ''' <summary>What a successful booking returns.</summary>
    Public Class BookingOutcome
        Public Property AppointmentId As Integer
        Public Property RefCode As String = String.Empty
        Public Property StartAt As DateTime
        Public Property EndAt As DateTime
    End Class

    ''' <summary>One line of the Appointments list.</summary>
    Public Class AppointmentListItem
        Public Property AppointmentId As Integer
        Public Property RefCode As String = String.Empty
        Public Property ClientId As Integer
        Public Property ClientName As String = String.Empty
        Public Property MobileNo As String = String.Empty
        Public Property PackageName As String = String.Empty
        Public Property StartAt As DateTime
        Public Property EndAt As DateTime
        Public Property Status As AppointmentStatus
        Public Property QuotedTotal As Decimal
    End Class

    ''' <summary>One row of <c>appointment_status_log</c>.</summary>
    Public Class StatusLogEntry
        Public Property FromStatus As AppointmentStatus?
        Public Property ToStatus As AppointmentStatus
        Public Property Remark As String
        Public Property ChangedByName As String = String.Empty
        Public Property ChangedAt As DateTime
    End Class

    ''' <summary>An appointment with its add-ons, links and status history (inspector and edit drawer).</summary>
    Public Class AppointmentDetail
        Public Property AppointmentId As Integer
        Public Property RefCode As String = String.Empty
        Public Property ClientId As Integer
        Public Property ClientName As String = String.Empty
        Public Property MobileNo As String = String.Empty
        Public Property PackageId As Integer
        Public Property PackageName As String = String.Empty
        ''' <summary>What the package includes, from the current price list (v1.9). Filled by <c>AppointmentService.GetDetail</c>.</summary>
        Public Property Inclusions As New List(Of InclusionLine)
        Public Property PaxCount As Integer
        Public Property StartAt As DateTime
        Public Property EndAt As DateTime
        Public Property Status As AppointmentStatus
        Public Property QuotedTotal As Decimal
        Public Property Notes As String
        Public Property CancelReason As String
        Public Property RescheduledFromId As Integer?
        Public Property RescheduledFromRef As String
        ''' <summary>The appointment that replaced this one (when Status is Rescheduled).</summary>
        Public Property RescheduledToId As Integer?
        Public Property RescheduledToRef As String
        Public Property CreatedByName As String = String.Empty
        Public Property CreatedAt As DateTime
        Public Property Lines As New List(Of AddonLine)
        Public Property Log As New List(Of StatusLogEntry)

        Public ReadOnly Property DurationMin As Integer
            Get
                Return CInt((EndAt - StartAt).TotalMinutes)
            End Get
        End Property
    End Class

    ''' <summary>"When" choices of the Appointments list.</summary>
    Public Enum AppointmentPeriod
        Upcoming
        Today
        ThisWeek
        ThisMonth
        Past30Days
        All
    End Enum

    ''' <summary>Filters of the Appointments list. <see cref="Statuses"/> empty means any status.</summary>
    Public Class AppointmentFilter
        Public Property Text As String
        Public Property Statuses As New List(Of AppointmentStatus)
        Public Property FromDate As DateTime?
        ''' <summary>Exclusive upper bound.</summary>
        Public Property ToDate As DateTime?
        Public Property NewestFirst As Boolean
        Public Property Limit As Integer = 500
    End Class

End Namespace
