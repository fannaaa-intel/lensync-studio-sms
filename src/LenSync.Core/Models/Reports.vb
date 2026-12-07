Option Strict On
Option Explicit On
Option Infer On

Namespace Models

    ' =====================================================================================
    ' Reports (PLAN.md §6.6, Sprint 5). Six RDLC reports; the Quoted Value Summary (report 7) is only built if
    ' the client answers Q1 = yes, and §14 has no such answer yet. Rows are already formatted text, so every
    ' report, export and print shows exactly the same words.
    ' =====================================================================================

    Public Enum ReportKind
        DailySchedule
        AppointmentSummary
        ServiceDemand
        Cancellations
        ClientDirectory
        ActivityLog
    End Enum

    ''' <summary>What the Reports screen asks for. Dates are whole days; <see cref="ToDate"/> is included.</summary>
    Public Class ReportRequest
        Public Property Kind As ReportKind
        Public Property FromDate As DateTime
        Public Property ToDate As DateTime
        ''' <summary>Appointment Summary only; empty means any status.</summary>
        Public Property Statuses As New List(Of AppointmentStatus)
        ''' <summary>Client Directory: one client with history; Nothing = all clients.</summary>
        Public Property ClientId As Integer?
        Public Property IncludeArchived As Boolean
        ''' <summary>Activity Log: one user; Nothing = everyone.</summary>
        Public Property UserId As Integer?
    End Class

    ''' <summary>
    ''' A built report: header texts, parameters and named row lists. The App binds them to the matching RDLC
    ''' (<see cref="Kind"/>), so Core never references the report viewer.
    ''' </summary>
    Public Class ReportData
        Public Property Kind As ReportKind
        Public Property Title As String = String.Empty
        Public Property Subtitle As String = String.Empty
        Public Property SummaryText As String = String.Empty
        Public Property PrintedText As String = String.Empty
        Public Property StudioName As String = String.Empty
        ''' <summary>Dataset name → rows. Every dataset the RDLC declares is present, even when empty.</summary>
        Public Property DataSets As New Dictionary(Of String, Collections.IEnumerable)
        ''' <summary>Extra report parameters beyond the five common ones (e.g. ShowHistory).</summary>
        Public Property ExtraParameters As New Dictionary(Of String, String)
        ''' <summary>Suggested file name for exports, without extension ("Daily Schedule 2026-12-02").</summary>
        Public Property FileStem As String = String.Empty

        Public Function RowCount(dataSet As String) As Integer
            Dim rows As Collections.IEnumerable = Nothing
            If Not DataSets.TryGetValue(dataSet, rows) OrElse rows Is Nothing Then Return 0
            Return rows.Cast(Of Object)().Count()
        End Function
    End Class

    ' ------------------------------------------------------------------ raw reads
    ''' <summary>One appointment as the reports read it.</summary>
    Public Class ReportAppointment
        Public Property AppointmentId As Integer
        Public Property RefCode As String = String.Empty
        Public Property ClientId As Integer
        Public Property ClientName As String = String.Empty
        Public Property MobileNo As String = String.Empty
        Public Property PackageName As String = String.Empty
        Public Property PhotographerName As String
        Public Property PaxCount As Integer
        Public Property StartAt As DateTime
        Public Property EndAt As DateTime
        Public Property Status As AppointmentStatus
        Public Property Notes As String
        Public Property CancelReason As String
        Public Property CancelledAt As DateTime?
        Public Property CancelledBy As String
    End Class

    ''' <summary>One add-on line of an appointment.</summary>
    Public Class ReportAddonLine
        Public Property AppointmentId As Integer
        Public Property AddonName As String = String.Empty
        Public Property Qty As Integer
    End Class

    ''' <summary>A client with the counts the directory shows.</summary>
    Public Class ReportClient
        Public Property ClientId As Integer
        Public Property FullName As String = String.Empty
        Public Property MobileNo As String = String.Empty
        Public Property Email As String
        Public Property SocialHandle As String
        Public Property IsArchived As Boolean
        Public Property Booked As Integer
        Public Property Completed As Integer
        Public Property Cancelled As Integer
        Public Property LastVisit As DateTime?
    End Class

    ''' <summary>One audit row with the user's name.</summary>
    Public Class ReportActivity
        Public Property CreatedAt As DateTime
        Public Property UserName As String
        Public Property Action As String = String.Empty
        Public Property Entity As String = String.Empty
        Public Property EntityId As Integer?
        Public Property Details As String
    End Class

    ' ------------------------------------------------------------------ RDLC rows (property names = RDLC fields)
    Public Class ScheduleRow
        Public Property TimeText As String = String.Empty
        Public Property RefCode As String = String.Empty
        Public Property ClientText As String = String.Empty
        Public Property PackageText As String = String.Empty
        Public Property PaxText As String = String.Empty
        Public Property Photographer As String = String.Empty
        Public Property StatusText As String = String.Empty
    End Class

    Public Class SummaryRow
        Public Property DateText As String = String.Empty
        Public Property TimeText As String = String.Empty
        Public Property RefCode As String = String.Empty
        Public Property ClientName As String = String.Empty
        Public Property PackageName As String = String.Empty
        Public Property StatusText As String = String.Empty
    End Class

    ''' <summary>A label with a count and its share: status totals, reasons, packages, days, hours.</summary>
    Public Class CountRow
        Public Property Label As String = String.Empty
        Public Property Count As Integer
        Public Property ShareText As String = String.Empty
        ''' <summary>Packages: booked time ("12 h 30 min"); add-ons: units. Empty elsewhere.</summary>
        Public Property ExtraText As String = String.Empty
    End Class

    Public Class CancellationRow
        Public Property DateText As String = String.Empty
        Public Property RefCode As String = String.Empty
        Public Property ClientName As String = String.Empty
        Public Property PackageName As String = String.Empty
        Public Property Reason As String = String.Empty
        Public Property CancelledText As String = String.Empty
    End Class

    Public Class DirectoryRow
        Public Property ClientName As String = String.Empty
        Public Property Mobile As String = String.Empty
        Public Property Email As String = String.Empty
        Public Property Messenger As String = String.Empty
        Public Property Booked As Integer
        Public Property Completed As Integer
        Public Property Cancelled As Integer
        Public Property LastVisitText As String = String.Empty
    End Class

    Public Class HistoryRow
        Public Property DateText As String = String.Empty
        Public Property TimeText As String = String.Empty
        Public Property RefCode As String = String.Empty
        Public Property PackageName As String = String.Empty
        Public Property StatusText As String = String.Empty
        Public Property NoteText As String = String.Empty
    End Class

    Public Class ActivityRow
        Public Property WhenText As String = String.Empty
        Public Property UserName As String = String.Empty
        Public Property ActionText As String = String.Empty
        Public Property EntityText As String = String.Empty
        Public Property Details As String = String.Empty
    End Class

    ' =====================================================================================
    ' Staff and backup (PLAN.md §6.1, §6.7)
    ' =====================================================================================

    ''' <summary>Add or edit a user account (Owner only). The username can't change after it's created.</summary>
    Public Class StaffInput
        Public Property UserId As Integer?
        Public Property FullName As String
        Public Property Username As String
        Public Property Role As UserRole = UserRole.Staff
        ''' <summary>Optional; used for emailed password reset codes.</summary>
        Public Property Email As String
    End Class

    ''' <summary>A new account or a reset: the temporary password is shown once to the Owner and never stored in plain text.</summary>
    Public Class TempPasswordIssued
        Public Property UserId As Integer
        Public Property FullName As String = String.Empty
        Public Property Username As String = String.Empty
        Public Property TempPassword As String = String.Empty
    End Class

    ''' <summary>Per-PC backup folders, saved in lensync.config.</summary>
    Public Class BackupSettings
        ''' <summary>Folder with mysqldump.exe and mysql.exe (XAMPP: C:\xampp\mysql\bin).</summary>
        Public Property ToolsFolder As String
        ''' <summary>Where .sql files are written.</summary>
        Public Property BackupFolder As String
    End Class

    ''' <summary>A backup file on disk.</summary>
    Public Class BackupFile
        Public Property FilePath As String = String.Empty
        Public Property FileName As String = String.Empty
        Public Property SizeBytes As Long
        Public Property CreatedAt As DateTime
    End Class

    ''' <summary>What the Backup tab shows.</summary>
    Public Class BackupStatus
        Public Property ToolsFolder As String
        Public Property ToolsFound As Boolean
        Public Property BackupFolder As String = String.Empty
        Public Property LastBackupAt As DateTime?
        Public Property IsDue As Boolean
        Public Property Files As New List(Of BackupFile)
    End Class

End Namespace
