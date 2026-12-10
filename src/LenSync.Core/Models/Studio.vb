Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization

Namespace Models

    ''' <summary>The single row of <c>studio_profile</c> (PLAN.md §6.7).</summary>
    Public Class StudioProfile
        Public Property StudioName As String = String.Empty
        Public Property Address As String
        Public Property ContactNo As String
        Public Property Email As String
        Public Property RefPrefix As String = "LS"
        Public Property SlotStepMin As Integer = 5
        Public Property BufferMin As Integer = 5
        Public Property IdleLockMin As Integer = 15
        Public Property LastBackupAt As DateTime?
        ''' <summary>
        ''' Most sessions the studio takes on any day (v1.6), or Nothing for no limit. A <see cref="DayLimit"/> overrides it
        ''' for one date. Saved on its own (Settings → Daily limits), never by the profile form.
        ''' </summary>
        Public Property MaxSessionsPerDay As Integer?
    End Class

    ''' <summary>
    ''' One weekday of <c>business_hours</c>. <see cref="Weekday"/> is ISO: 1 = Monday … 7 = Sunday.
    ''' </summary>
    Public Class BusinessHour

        Public Property Weekday As Integer
        Public Property IsClosed As Boolean
        Public Property OpensAt As TimeSpan
        Public Property ClosesAt As TimeSpan

        Public Sub New()
        End Sub

        Public Sub New(weekday As Integer, opensAt As TimeSpan, closesAt As TimeSpan, isClosed As Boolean)
            Me.Weekday = weekday
            Me.OpensAt = opensAt
            Me.ClosesAt = closesAt
            Me.IsClosed = isClosed
        End Sub

        Public ReadOnly Property DayName As String
            Get
                Return WeekdayName(Weekday)
            End Get
        End Property

        ''' <summary>ISO weekday (1 = Monday) for a date.</summary>
        Public Shared Function IsoWeekday(d As DateTime) As Integer
            Dim w = CInt(d.DayOfWeek)
            Return If(w = 0, 7, w)
        End Function

        Public Shared Function WeekdayName(isoDay As Integer) As String
            Dim dow = CType(isoDay Mod 7, DayOfWeek)   ' 7 → Sunday (0)
            Return CultureInfo.GetCultureInfo("en-US").DateTimeFormat.GetDayName(dow)
        End Function

        ''' <summary>
        ''' Suggested hours for the setup wizard: Monday closed, Tue–Fri 9 AM–6 PM, Sat–Sun 9 AM–7 PM
        ''' (the sample studio in design/README.md, assumption 12). The owner changes them in step 2.
        ''' </summary>
        Public Shared Function Defaults() As List(Of BusinessHour)
            Dim list As New List(Of BusinessHour)
            For d = 1 To 7
                Dim closes = If(d >= 6, New TimeSpan(19, 0, 0), New TimeSpan(18, 0, 0))
                list.Add(New BusinessHour(d, New TimeSpan(9, 0, 0), closes, d = 1))
            Next
            Return list
        End Function

    End Class

End Namespace
