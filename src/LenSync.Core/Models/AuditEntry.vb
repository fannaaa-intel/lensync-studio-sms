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

    End Class

End Namespace
