Option Strict On
Option Explicit On
Option Infer On

Namespace Models

    ''' <summary>A row of <c>clients</c> (PLAN.md §6.2). Mobile is always stored as 09XXXXXXXXX.</summary>
    Public Class Client
        Public Property ClientId As Integer
        Public Property FullName As String = String.Empty
        Public Property MobileNo As String = String.Empty
        Public Property Email As String
        Public Property SocialHandle As String
        Public Property Notes As String
        Public Property IsArchived As Boolean
        Public Property CreatedAt As DateTime
    End Class

    ''' <summary>One line of the Clients list, with appointment counts.</summary>
    Public Class ClientListItem
        Public Property ClientId As Integer
        Public Property FullName As String = String.Empty
        Public Property MobileNo As String = String.Empty
        Public Property SocialHandle As String
        Public Property Sessions As Integer
        Public Property Cancelled As Integer
        Public Property LastVisit As DateTime?
        Public Property IsArchived As Boolean
    End Class

    ''' <summary>One past or upcoming appointment in a client's history.</summary>
    Public Class ClientHistoryItem
        Public Property AppointmentId As Integer
        Public Property RefCode As String = String.Empty
        Public Property PackageName As String = String.Empty
        Public Property StartAt As DateTime
        Public Property Status As AppointmentStatus
    End Class

    ''' <summary>Everything the client inspector shows (PLAN.md §6.2 profile inspector).</summary>
    Public Class ClientProfile
        Public Property Client As Client
        ''' <summary>Completed sessions.</summary>
        Public Property Sessions As Integer
        ''' <summary>Pending, Confirmed or Checked-in from now on.</summary>
        Public Property Upcoming As Integer
        Public Property Cancelled As Integer
        Public Property LastVisit As DateTime?
        Public Property History As New List(Of ClientHistoryItem)
    End Class

    ''' <summary>A row of <c>packages</c> (PLAN.md §6.3).</summary>
    Public Class Package
        Public Property PackageId As Integer
        Public Property Name As String = String.Empty
        Public Property Category As String = "Solo"
        Public Property BasePrice As Decimal
        Public Property DurationMin As Integer = 15
        Public Property PaxIncluded As Integer = 1
        Public Property PaxMax As Integer?
        Public Property BackdropsIncluded As Integer
        Public Property PrintsIncluded As Integer
        Public Property Description As String
        Public Property IsActive As Boolean = True

        ''' <summary>"4" or "4–6".</summary>
        Public ReadOnly Property PaxText As String
            Get
                If PaxMax.HasValue AndAlso PaxMax.Value > PaxIncluded Then Return $"{PaxIncluded}–{PaxMax.Value}"
                Return PaxIncluded.ToString()
            End Get
        End Property
    End Class

    ''' <summary>Package categories offered in the form (PLAN.md §6.3).</summary>
    Public NotInheritable Class PackageCategories

        Private Sub New()
        End Sub

        Public Shared ReadOnly All As String() = {"Solo", "Group", "Family", "Kids", "Promo", "Event"}

    End Class

    ''' <summary>A row of <c>addons</c>. <see cref="ExtraMin"/> lengthens the session it is added to.</summary>
    Public Class Addon
        Public Property AddonId As Integer
        Public Property Name As String = String.Empty
        Public Property UnitLabel As String = "each"
        Public Property Price As Decimal
        Public Property ExtraMin As Integer
        Public Property IsActive As Boolean = True
    End Class

    ''' <summary>A day the studio is closed (holiday, maintenance).</summary>
    Public Class ClosedDate
        Public Property [Date] As DateTime
        Public Property Reason As String
    End Class

    ''' <summary>The most sessions the studio takes on one date (v1.6); overrides the every-day limit for that date.</summary>
    Public Class DayLimit
        Public Property [Date] As DateTime
        Public Property MaxSessions As Integer
        Public Property Note As String
    End Class

End Namespace
