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

        ' Sprint 3: appointments
        Public Const AppointmentCreated As String = "APPOINTMENT_CREATED"
        Public Const AppointmentUpdated As String = "APPOINTMENT_UPDATED"
        Public Const AppointmentRescheduled As String = "APPOINTMENT_RESCHEDULED"
        Public Const AppointmentConfirmed As String = "APPOINTMENT_CONFIRMED"
        Public Const AppointmentCheckedIn As String = "APPOINTMENT_CHECKED_IN"
        Public Const AppointmentCompleted As String = "APPOINTMENT_COMPLETED"
        Public Const AppointmentCancelled As String = "APPOINTMENT_CANCELLED"

        ' Sprint 5: staff, backup, lock, reports
        Public Const StaffCreated As String = "STAFF_CREATED"
        Public Const StaffUpdated As String = "STAFF_UPDATED"
        Public Const StaffActivated As String = "STAFF_ACTIVATED"
        Public Const StaffDeactivated As String = "STAFF_DEACTIVATED"
        Public Const PasswordReset As String = "PASSWORD_RESET"
        Public Const BackupCreated As String = "BACKUP_CREATED"
        Public Const DatabaseRestored As String = "DATABASE_RESTORED"
        Public Const ScreenLocked As String = "SCREEN_LOCKED"
        Public Const ScreenUnlocked As String = "SCREEN_UNLOCKED"
        Public Const ReportExported As String = "REPORT_EXPORTED"

        ' v1.4: emailed password reset
        Public Const EmailSettingsChanged As String = "EMAIL_SETTINGS_CHANGED"
        Public Const AccountEmailChanged As String = "ACCOUNT_EMAIL_CHANGED"
        Public Const ResetCodeSent As String = "RESET_CODE_SENT"
        Public Const ResetCodeWrong As String = "RESET_CODE_WRONG"
        Public Const PasswordResetByEmail As String = "PASSWORD_RESET_EMAIL"

        ''' <summary>The action in plain words for the Activity Log ("APPOINTMENT_CHECKED_IN" → "Appointment checked in").</summary>
        Public Shared Function Describe(action As String) As String
            Select Case action
                Case LoginSuccess : Return "Signed in"
                Case LoginFailed : Return "Sign-in failed"
                Case LoginLocked : Return "Account locked"
                Case LoginBlocked : Return "Sign-in blocked"
                Case Logout : Return "Signed out"
                Case PasswordChanged : Return "Password changed"
                Case SetupCompleted : Return "Studio set up"
                Case DatabaseInstalled : Return "Tables created"
                Case PasswordReset : Return "Password reset"
                Case BackupCreated : Return "Backup made"
                Case DatabaseRestored : Return "Database restored"
                Case ScreenLocked : Return "Screen locked"
                Case ScreenUnlocked : Return "Screen unlocked"
                Case ReportExported : Return "Report exported"
                Case EmailSettingsChanged : Return "Email settings changed"
                Case AccountEmailChanged : Return "Account email changed"
                Case ResetCodeSent : Return "Reset code emailed"
                Case ResetCodeWrong : Return "Wrong reset code"
                Case PasswordResetByEmail : Return "Password reset by email"
            End Select
            If String.IsNullOrWhiteSpace(action) Then Return String.Empty
            Dim words = action.Replace("_", " ").ToLowerInvariant()
            Return Char.ToUpperInvariant(words(0)) & words.Substring(1)
        End Function

    End Class

End Namespace
