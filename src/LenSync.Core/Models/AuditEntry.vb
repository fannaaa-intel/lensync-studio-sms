Option Strict On
Option Explicit On
Option Infer On

Namespace Models

    ''' <summary>One row of <c>audit_log</c>. <see cref="Details"/> must never contain a password.</summary>
    Public Class AuditEntry
        Public Property AuditId As Integer
        Public Property UserId As Integer?
        Public Property Action As String = String.Empty
        Public Property Entity As String = String.Empty
        Public Property EntityId As Integer?
        Public Property Details As String
        Public Property CreatedAt As DateTime
    End Class

    ''' <summary>Audited action names (VERIFY §1.2 gap: the list of audited actions). Grows each sprint.</summary>
    Public NotInheritable Class AuditActions

        Private Sub New()
        End Sub

        Public Const LoginSuccess As String = "LOGIN"
        Public Const LoginFailed As String = "LOGIN_FAILED"
        Public Const LoginLocked As String = "LOGIN_LOCKED"
        Public Const LoginBlocked As String = "LOGIN_BLOCKED"
        Public Const Logout As String = "LOGOUT"
        Public Const PasswordChanged As String = "PASSWORD_CHANGED"
        Public Const SetupCompleted As String = "SETUP_COMPLETED"
        Public Const DatabaseInstalled As String = "DATABASE_INSTALLED"

        ' Sprint 2: master data
        Public Const ClientCreated As String = "CLIENT_CREATED"
        Public Const ClientUpdated As String = "CLIENT_UPDATED"
        Public Const ClientArchived As String = "CLIENT_ARCHIVED"
        Public Const ClientRestored As String = "CLIENT_RESTORED"
        Public Const PackageCreated As String = "PACKAGE_CREATED"
        Public Const PackageUpdated As String = "PACKAGE_UPDATED"
        Public Const PackageActivated As String = "PACKAGE_ACTIVATED"
        Public Const PackageDeactivated As String = "PACKAGE_DEACTIVATED"
        Public Const AddonCreated As String = "ADDON_CREATED"
        Public Const AddonUpdated As String = "ADDON_UPDATED"
        Public Const AddonActivated As String = "ADDON_ACTIVATED"
        Public Const AddonDeactivated As String = "ADDON_DEACTIVATED"
        Public Const StudioUpdated As String = "STUDIO_UPDATED"
        Public Const LogoChanged As String = "LOGO_CHANGED"
        Public Const HoursUpdated As String = "HOURS_UPDATED"
        Public Const ClosedDateAdded As String = "CLOSED_DATE_ADDED"
        Public Const ClosedDateRemoved As String = "CLOSED_DATE_REMOVED"
        Public Const PhotographerCreated As String = "PHOTOGRAPHER_CREATED"
        Public Const PhotographerUpdated As String = "PHOTOGRAPHER_UPDATED"
        Public Const PhotographerActivated As String = "PHOTOGRAPHER_ACTIVATED"
        Public Const PhotographerDeactivated As String = "PHOTOGRAPHER_DEACTIVATED"

    End Class

End Namespace
