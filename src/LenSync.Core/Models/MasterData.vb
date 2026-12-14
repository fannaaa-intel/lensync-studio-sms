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

    ''' <summary>One line of the Clients list, with appointment counts (Sessions = Pending + Completed since v1.7).</summary>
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
        Public Property EndAt As DateTime
        Public Property Status As AppointmentStatus
    End Class

    ''' <summary>Everything the client inspector shows (PLAN.md §6.2 profile inspector).</summary>
    Public Class ClientProfile
        Public Property Client As Client
        ''' <summary>Real sessions (v1.7): Pending and Completed. Cancelled and Rescheduled bookings don't count.</summary>
        Public Property Sessions As Integer
        ''' <summary>Sessions the client actually came to.</summary>
        Public Property Completed As Integer
        ''' <summary>Pending from now on.</summary>
        Public Property Upcoming As Integer
        Public Property Cancelled As Integer
        ''' <summary>Every Completed session (the days the client came), newest first (v1.7, replaces "Last visit").</summary>
        Public Property Visits As New List(Of ClientHistoryItem)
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
        ''' <summary>v1.7: edited ("enhanced") photos included.</summary>
        Public Property EnhancedPhotos As Integer
        ''' <summary>v1.7: the client gets a soft copy of all raw photos.</summary>
        Public Property RawSoftcopy As Boolean = True
        Public Property Description As String
        Public Property IsActive As Boolean = True
        ''' <summary>v1.7: a poster photo is stored. Lists never carry the photo itself (it can be up to 1 MB).</summary>
        Public Property HasPhoto As Boolean
        ''' <summary>
        ''' v1.7: the photo (JPEG or PNG) to save, used only when <see cref="PhotoChanged"/> is True; Nothing then removes
        ''' it. Read photos with <c>CatalogService.GetPackagePhoto</c> / <c>ListPackagePhotos</c>.
        ''' </summary>
        Public Property Photo As Byte()
        Public Property PhotoChanged As Boolean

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

    ''' <summary>What one line of a package poster is about; the UI picks its icon from this.</summary>
    Public Enum InclusionKind
        Pax
        Time
        Backdrops
        Prints
        EnhancedPhotos
        RawSoftcopy
    End Enum

    Public Class InclusionLine
        Public Property Kind As InclusionKind
        Public Property Text As String = String.Empty
    End Class

    ''' <summary>
    ''' The words on a package card and poster (v1.7), laid out like the studio's own posters:
    ''' "1 pax", "15 minutes (Unli Shots)", "1 backdrop", "1 printed 4R copy", "10 enhanced photos",
    ''' "Soft copy of all raw photos", and the price as "Php 300.00". Lines for things a package doesn't include
    ''' (0 backdrops, 0 prints, 0 enhanced photos, no soft copy) are left out.
    ''' </summary>
    Public NotInheritable Class PackageInclusions

        Private Sub New()
        End Sub

        ''' <summary>The print size the studio's posters name (their prints are 4R).</summary>
        Public Const PrintSize As String = "4R"

        Private Shared ReadOnly Inv As Globalization.CultureInfo = Globalization.CultureInfo.InvariantCulture

        Public Shared Function Lines(p As Package) As List(Of InclusionLine)
            Dim list As New List(Of InclusionLine)
            If p Is Nothing Then Return list
            list.Add(New InclusionLine With {.Kind = InclusionKind.Pax, .Text = $"{p.PaxText} pax"})
            list.Add(New InclusionLine With {.Kind = InclusionKind.Time, .Text = $"{p.DurationMin} minutes (Unli Shots)"})
            If p.BackdropsIncluded > 0 Then
                list.Add(New InclusionLine With {.Kind = InclusionKind.Backdrops, .Text = Count(p.BackdropsIncluded, "backdrop", "backdrops")})
            End If
            If p.PrintsIncluded > 0 Then
                list.Add(New InclusionLine With {.Kind = InclusionKind.Prints, .Text = Count(p.PrintsIncluded, $"printed {PrintSize} copy", $"printed {PrintSize} copies")})
            End If
            If p.EnhancedPhotos > 0 Then
                list.Add(New InclusionLine With {.Kind = InclusionKind.EnhancedPhotos, .Text = Count(p.EnhancedPhotos, "enhanced photo", "enhanced photos")})
            End If
            If p.RawSoftcopy Then list.Add(New InclusionLine With {.Kind = InclusionKind.RawSoftcopy, .Text = "Soft copy of all raw photos"})
            Return list
        End Function

        ''' <summary>"Php 300.00", "Php 1,250.50": the way the studio writes prices on its posters.</summary>
        Public Shared Function PriceText(price As Decimal) As String
            Return "Php " & price.ToString("#,##0.00", Inv)
        End Function

        ''' <summary>A safe file name for a package's poster: "Package 3 - Self-Love Solo.png".</summary>
        Public Shared Function PosterFileName(number As Integer, packageName As String) As String
            Dim bad = IO.Path.GetInvalidFileNameChars()
            Dim clean = New String(If(packageName, "").Select(Function(c) If(bad.Contains(c) OrElse c = "/"c, " "c, c)).ToArray())
            clean = String.Join(" ", clean.Split({" "c}, StringSplitOptions.RemoveEmptyEntries))
            If clean.Length = 0 Then clean = "Package"
            If clean.Length > 60 Then clean = clean.Substring(0, 60).TrimEnd()
            Return If(number > 0, $"Package {number} - {clean}.png", $"{clean}.png")
        End Function

        Private Shared Function Count(n As Integer, one As String, many As String) As String
            Return $"{n} {If(n = 1, one, many)}"
        End Function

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

    ''' <summary>The most sessions the studio takes on one date (v1.6). The calendar shows it as "5 slots"; dates without one show no number (v1.9).</summary>
    Public Class DayLimit
        Public Property [Date] As DateTime
        Public Property MaxSessions As Integer
        Public Property Note As String
    End Class

End Namespace
