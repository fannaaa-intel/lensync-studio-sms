Option Strict On
Option Explicit On
Option Infer On

Namespace Models

    Public Enum UserRole
        Staff = 0
        Owner = 1
    End Enum

    ''' <summary>Maps <see cref="UserRole"/> to the <c>users.role</c> ENUM values.</summary>
    Public NotInheritable Class RoleCodes

        Private Sub New()
        End Sub

        Public Shared Function ToDb(role As UserRole) As String
            Return If(role = UserRole.Owner, "OWNER", "STAFF")
        End Function

        Public Shared Function FromDb(code As String) As UserRole
            Return If(String.Equals(code, "OWNER", StringComparison.OrdinalIgnoreCase), UserRole.Owner, UserRole.Staff)
        End Function

        Public Shared Function Display(role As UserRole) As String
            Return If(role = UserRole.Owner, "Owner", "Staff")
        End Function

    End Class

    ''' <summary>A row of <c>users</c>. The hash never leaves Core except through <see cref="Services.AuthService"/>.</summary>
    Public Class AppUser
        Public Property UserId As Integer
        Public Property FullName As String = String.Empty
        Public Property Username As String = String.Empty
        ''' <summary>Where "Forgot password?" codes go (v1.4). Nothing when not set.</summary>
        Public Property Email As String
        Public Property PasswordHash As String = String.Empty
        Public Property Role As UserRole
        Public Property IsActive As Boolean = True
        Public Property MustChangePassword As Boolean
        Public Property FailedAttempts As Integer
        Public Property LockedUntil As DateTime?
        Public Property LastLoginAt As DateTime?
        Public Property CreatedAt As DateTime
    End Class

    ''' <summary>The signed-in user as the UI sees it: no hash, no lockout counters.</summary>
    Public NotInheritable Class SessionUser

        Public ReadOnly Property UserId As Integer
        Public ReadOnly Property FullName As String
        Public ReadOnly Property Username As String
        Public ReadOnly Property Role As UserRole
        Public Property MustChangePassword As Boolean

        Public Sub New(userId As Integer, fullName As String, username As String, role As UserRole, mustChange As Boolean)
            Me.UserId = userId
            Me.FullName = fullName
            Me.Username = username
            Me.Role = role
            MustChangePassword = mustChange
        End Sub

        Public ReadOnly Property IsOwner As Boolean
            Get
                Return Role = UserRole.Owner
            End Get
        End Property

        Public ReadOnly Property RoleName As String
            Get
                Return RoleCodes.Display(Role)
            End Get
        End Property

        ''' <summary>Up to two initials for the avatar circle, e.g. "Carmela Villanueva" → "CV".</summary>
        Public ReadOnly Property Initials As String
            Get
                Dim parts = FullName.Split(New Char() {" "c}, StringSplitOptions.RemoveEmptyEntries)
                If parts.Length = 0 Then Return "?"
                If parts.Length = 1 Then Return parts(0).Substring(0, 1).ToUpperInvariant()
                Return (parts(0).Substring(0, 1) & parts(parts.Length - 1).Substring(0, 1)).ToUpperInvariant()
            End Get
        End Property

        Public ReadOnly Property FirstName As String
            Get
                Dim parts = FullName.Split(New Char() {" "c}, StringSplitOptions.RemoveEmptyEntries)
                Return If(parts.Length = 0, Username, parts(0))
            End Get
        End Property

        Public Shared Function FromUser(u As AppUser) As SessionUser
            Return New SessionUser(u.UserId, u.FullName, u.Username, u.Role, u.MustChangePassword)
        End Function

    End Class

End Namespace
