Option Strict On
Option Explicit On
Option Infer On

Namespace Models

    ''' <summary>
    ''' The Gmail account LenSync sends password reset codes from (v1.4). Saved per PC in lensync.config; the app
    ''' password is encrypted with Windows DPAPI and never logged.
    ''' </summary>
    Public Class EmailSettings
        Public Const GmailHost As String = "smtp.gmail.com"
        Public Const GmailPort As Integer = 587

        ''' <summary>The Gmail (or Google Workspace) address that sends the codes and signs in to SMTP.</summary>
        Public Property SenderAddress As String = String.Empty
        ''' <summary>Name shown as the sender, e.g. the studio's name.</summary>
        Public Property SenderName As String = String.Empty
        ''' <summary>Google app password (16 letters, spaces removed).</summary>
        Public Property AppPassword As String = String.Empty
        Public Property Host As String = GmailHost
        Public Property Port As Integer = GmailPort

        Public ReadOnly Property IsComplete As Boolean
            Get
                Return Not String.IsNullOrWhiteSpace(SenderAddress) AndAlso Not String.IsNullOrEmpty(AppPassword)
            End Get
        End Property

        Public Function Clone() As EmailSettings
            Return DirectCast(MemberwiseClone(), EmailSettings)
        End Function
    End Class

    ''' <summary>A row of <c>password_resets</c>. The code itself is never stored, only its BCrypt hash.</summary>
    Public Class PasswordResetCode
        Public Property ResetId As Integer
        Public Property UserId As Integer
        Public Property CodeHash As String = String.Empty
        Public Property ExpiresAt As DateTime
        Public Property Attempts As Integer
        Public Property UsedAt As DateTime?
        Public Property CreatedAt As DateTime
    End Class

    ''' <summary>What the Forgot password screen shows after a code was sent.</summary>
    Public Class ResetCodeSent
        Public Property Username As String = String.Empty
        ''' <summary>The address with most of the name hidden, e.g. "ma•••@gmail.com".</summary>
        Public Property MaskedEmail As String = String.Empty
        Public Property ExpiresAt As DateTime
    End Class

End Namespace
