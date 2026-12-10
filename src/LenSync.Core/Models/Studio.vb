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
        ''' <summary>
        ''' The Owner's own terms and conditions for the slip (v1.7), or Nothing for <see cref="StudioTerms.Standard"/>.
        ''' Read the printed text through <see cref="StudioTerms.Effective"/>.
        ''' </summary>
        Public Property TermsText As String
    End Class

    ''' <summary>
    ''' The terms and conditions printed on the appointment slip (v1.7). The database keeps NULL while the studio uses
    ''' the standard text, so a later wording fix reaches every studio that never changed it.
    ''' </summary>
    Public NotInheritable Class StudioTerms

        Private Sub New()
        End Sub

        ''' <summary>Most characters the Owner's text may have, so the slip still fits one A5 page.</summary>
        Public Const MaxLength As Integer = 1500

        ''' <summary>Most lines the Owner's text may have (each line starts a new paragraph on the slip).</summary>
        Public Const MaxLines As Integer = 12

        ''' <summary>The standard text, one point a line.</summary>
        Public Shared ReadOnly Standard As String = String.Join(Environment.NewLine, {
            "1. Please arrive 10 minutes before your time.",
            "2. A late arrival shortens your session, because the next client's time can't move.",
            "3. To reschedule, message us at least 1 day ahead and quote your reference code.",
            "4. No refunds for no-shows.",
            "5. The studio may use photos from your session for marketing unless you tell us not to.",
            "6. Unclaimed files are kept for 30 days."})

        ''' <summary>
        ''' What to store: Nothing when the text is blank or the same as <see cref="Standard"/> (spacing and line
        ''' endings ignored), otherwise the text with each line trimmed and blank lines at the ends removed.
        ''' </summary>
        Public Shared Function Normalize(text As String) As String
            Dim lines = SplitLines(text)
            If lines.Count = 0 Then Return Nothing
            Dim joined = String.Join(Environment.NewLine, lines)
            If IsStandard(joined) Then Return Nothing
            Return joined
        End Function

        ''' <summary>True when <paramref name="text"/> says the same as <see cref="Standard"/> (spacing ignored).</summary>
        Public Shared Function IsStandard(text As String) As Boolean
            Return String.Equals(Squash(text), Squash(Standard), StringComparison.Ordinal)
        End Function

        ''' <summary>The text to print: the stored text, or <see cref="Standard"/> when none is stored.</summary>
        Public Shared Function Effective(stored As String) As String
            Dim n = Normalize(stored)
            Return If(n, Standard)
        End Function

        ''' <summary>Number of lines the text has after <see cref="Normalize"/> would tidy it.</summary>
        Public Shared Function LineCount(text As String) As Integer
            Return SplitLines(text).Count
        End Function

        Private Shared Function SplitLines(text As String) As List(Of String)
            Dim lines = If(text, String.Empty).Replace(vbCrLf, vbLf).Replace(vbCr, vbLf).Split(ChrW(10)).
                Select(Function(l) l.Trim()).ToList()
            While lines.Count > 0 AndAlso lines(0).Length = 0
                lines.RemoveAt(0)
            End While
            While lines.Count > 0 AndAlso lines(lines.Count - 1).Length = 0
                lines.RemoveAt(lines.Count - 1)
            End While
            Return lines
        End Function

        Private Shared Function Squash(text As String) As String
            Return String.Join(" ", If(text, String.Empty).Split(New Char() {" "c, ChrW(9), ChrW(10), ChrW(13)}, StringSplitOptions.RemoveEmptyEntries))
        End Function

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
