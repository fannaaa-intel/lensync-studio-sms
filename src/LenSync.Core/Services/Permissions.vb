Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>What a user may do (PLAN.md §4).</summary>
    Public Enum Permission
        ''' <summary>Add and edit clients (Owner and Staff).</summary>
        EditClients
        ''' <summary>Archive or restore clients (Owner).</summary>
        ArchiveClients
        ''' <summary>Packages and add-ons (Owner; Staff view only).</summary>
        ManageServices
        ''' <summary>Studio profile, hours, closed dates, photographers (Owner; Staff view only).</summary>
        ManageStudio
        ''' <summary>Staff accounts (Owner).</summary>
        ManageStaff
        ''' <summary>Backup and restore (Owner).</summary>
        BackupRestore
        ''' <summary>Activity log report (Owner).</summary>
        ViewActivityLog
        ''' <summary>Book, edit, confirm, check in, complete, cancel and reschedule appointments (Owner and Staff).</summary>
        ManageAppointments
    End Enum

    ''' <summary>
    ''' The role table from PLAN.md §4, in one place. Services call <see cref="Check"/> before every change, so the
    ''' rule holds even if a button is shown by mistake (CLAUDE.md: role checks happen in services).
    ''' </summary>
    Public NotInheritable Class Permissions

        Private Sub New()
        End Sub

        Public Shared Function Allows(user As SessionUser, permission As Permission) As Boolean
            If user Is Nothing Then Return False
            If user.Role = UserRole.Owner Then Return True
            Return permission = Permission.EditClients OrElse permission = Permission.ManageAppointments
        End Function

        ''' <summary>Success, or a failure that says who may do it.</summary>
        Public Shared Function Check(user As SessionUser, permission As Permission) As Result
            If user Is Nothing Then Return Result.Fail("Sign in first.")
            If Allows(user, permission) Then Return Result.Success()
            Return Result.Fail(Describe(permission))
        End Function

        Public Shared Function Describe(permission As Permission) As String
            Select Case permission
                Case Permission.ArchiveClients : Return "Only the Owner can archive or restore clients."
                Case Permission.ManageServices : Return "Only the Owner can change packages and add-ons."
                Case Permission.ManageStudio : Return "Only the Owner can change studio settings."
                Case Permission.ManageStaff : Return "Only the Owner can manage staff accounts."
                Case Permission.BackupRestore : Return "Only the Owner can back up or restore the database."
                Case Permission.ViewActivityLog : Return "Only the Owner can view the activity log."
                Case Else : Return "You don't have permission to do that."
            End Select
        End Function

    End Class

End Namespace
