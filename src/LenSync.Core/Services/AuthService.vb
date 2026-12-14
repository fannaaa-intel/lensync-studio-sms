Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    Public Enum LoginOutcome
        Success
        InvalidCredentials
        LockedOut
        Inactive
    End Enum

    Public Class LoginResult
        Public Property Outcome As LoginOutcome
        Public Property User As SessionUser
        Public Property Message As String = String.Empty
        ''' <summary>Wrong tries left before the lock (only for <see cref="LoginOutcome.InvalidCredentials"/> on a real account).</summary>
        Public Property AttemptsLeft As Integer?
        Public Property LockedUntil As DateTime?

        Public ReadOnly Property Ok As Boolean
            Get
                Return Outcome = LoginOutcome.Success
            End Get
        End Property
    End Class

    ''' <summary>
    ''' Sign-in, lockout and password changes (PLAN.md §6.1).
    ''' Five wrong passwords lock the account for five minutes. An unknown username gets the same message as a
    ''' wrong password, so the login screen never confirms which usernames exist.
    ''' </summary>
    Public NotInheritable Class AuthService

        Public Const MaxFailedAttempts As Integer = 5
        Public Shared ReadOnly LockDuration As TimeSpan = TimeSpan.FromMinutes(5)

        Private Const WrongCredentials As String = "That username and password don't match."

        Private ReadOnly _users As IUserRepository
        Private ReadOnly _audit As IAuditService
        Private ReadOnly _clock As IClock

        Public Sub New(users As IUserRepository, audit As IAuditService, Optional timeSource As IClock = Nothing)
            _users = users
            _audit = audit
            _clock = If(timeSource, Common.Clock.Current)
        End Sub

        Public Function Login(username As String, password As String) As LoginResult
            Dim name = Validators.NormalizeUsername(username)
            If name.Length = 0 OrElse String.IsNullOrEmpty(password) Then
                Return New LoginResult With {.Outcome = LoginOutcome.InvalidCredentials, .Message = "Enter your username and password."}
            End If

            Dim now = _clock.Now
            Dim user = _users.FindByUsername(name)
            If user Is Nothing Then
                _audit.Record(Nothing, AuditActions.LoginFailed, "users", Nothing, "Unknown username '" & Shorten(name) & "'.")
                Return New LoginResult With {.Outcome = LoginOutcome.InvalidCredentials, .Message = WrongCredentials}
            End If

            If user.LockedUntil.HasValue AndAlso user.LockedUntil.Value > now Then
                _audit.Record(user.UserId, AuditActions.LoginBlocked, "users", user.UserId, "Sign-in tried while locked.")
                Return Locked(user.LockedUntil.Value, now)
            End If

            If Not PasswordHasher.Verify(password, user.PasswordHash) Then
                ' A lock that has run out starts a fresh count.
                Dim previous = If(user.LockedUntil.HasValue, 0, user.FailedAttempts)
                Dim failed = previous + 1
                If failed >= MaxFailedAttempts Then
                    Dim lockedUntil = now.Add(LockDuration)
                    _users.SaveLoginFailure(user.UserId, failed, lockedUntil)
                    _audit.Record(user.UserId, AuditActions.LoginLocked, "users", user.UserId, $"Locked for {LockDuration.TotalMinutes:0} minutes after {failed} wrong passwords.")
                    Return Locked(lockedUntil, now)
                End If
                _users.SaveLoginFailure(user.UserId, failed, Nothing)
                _audit.Record(user.UserId, AuditActions.LoginFailed, "users", user.UserId, $"Wrong password ({failed} of {MaxFailedAttempts}).")
                Dim left = MaxFailedAttempts - failed
                Dim msg = WrongCredentials
                If left <= 2 Then msg &= $" {left} {If(left = 1, "try", "tries")} left before a {LockDuration.TotalMinutes:0}-minute lock."
                Return New LoginResult With {.Outcome = LoginOutcome.InvalidCredentials, .Message = msg, .AttemptsLeft = left}
            End If

            ' Correct password from here on. A deactivated account is only revealed to someone who knows the password.
            If Not user.IsActive Then
                _audit.Record(user.UserId, AuditActions.LoginBlocked, "users", user.UserId, "Sign-in to a deactivated account.")
                Return New LoginResult With {.Outcome = LoginOutcome.Inactive, .Message = "This account is deactivated. Ask the Owner to activate it again."}
            End If

            _users.SaveLoginSuccess(user.UserId, now)
            _audit.Record(user.UserId, AuditActions.LoginSuccess, "users", user.UserId, Nothing)
            Return New LoginResult With {.Outcome = LoginOutcome.Success, .User = SessionUser.FromUser(user)}
        End Function

        ''' <summary>
        ''' Changes the signed-in user's own password. Used by the forced first-login change and by My account.
        ''' Returns a Result whose Field is "current", "new" or "confirm" so the form can mark the right input.
        ''' </summary>
        Public Function ChangePassword(session As SessionUser, currentPassword As String, newPassword As String, confirmPassword As String) As Result
            If session Is Nothing Then Return Result.Fail("Sign in first.")
            If String.IsNullOrEmpty(currentPassword) Then Return Result.Fail("Enter your current password.", "current")
            Dim problem = Validators.CheckPassword(newPassword)
            If problem IsNot Nothing Then Return Result.Fail(problem, "new")
            If Not String.Equals(newPassword, confirmPassword, StringComparison.Ordinal) Then Return Result.Fail("The two new passwords don't match.", "confirm")
            If String.Equals(newPassword, currentPassword, StringComparison.Ordinal) Then Return Result.Fail("Choose a password that's different from the current one.", "new")

            Dim user = _users.FindById(session.UserId)
            If user Is Nothing OrElse Not user.IsActive Then Return Result.Fail("This account can't be changed right now. Sign in again.")
            If Not PasswordHasher.Verify(currentPassword, user.PasswordHash) Then Return Result.Fail("Your current password isn't right.", "current")

            _users.UpdatePassword(user.UserId, PasswordHasher.Hash(newPassword), mustChange:=False)
            session.MustChangePassword = False
            _audit.Record(user.UserId, AuditActions.PasswordChanged, "users", user.UserId, Nothing)
            Return Result.Success("Password changed.")
        End Function

        ''' <summary>
        ''' Unlocks the idle-lock screen (PLAN.md §6.1): checks the signed-in user's own password. The screen signs
        ''' out after <see cref="MaxFailedAttempts"/> wrong tries, so the sign-in counters aren't touched here.
        ''' A deactivated account can't unlock.
        ''' </summary>
        Public Function Unlock(session As SessionUser, password As String) As Result
            If session Is Nothing Then Return Result.Fail("Sign in again.")
            If String.IsNullOrEmpty(password) Then Return Result.Fail("Enter your password.")
            Dim user = _users.FindById(session.UserId)
            If user Is Nothing OrElse Not user.IsActive Then Return Result.Fail("This account was deactivated. Sign out and ask the Owner.")
            If Not PasswordHasher.Verify(password, user.PasswordHash) Then Return Result.Fail("That password isn't right.")
            _audit.Record(user.UserId, AuditActions.ScreenUnlocked, "users", user.UserId, Nothing)
            Return Result.Success()
        End Function

        ''' <summary>
        ''' Checks the signed-in Owner's own password before a sensitive change (v1.9). Staff are always refused.
        ''' The prompt limits the tries, so the sign-in counters aren't touched.
        ''' </summary>
        Public Function ConfirmOwner(session As SessionUser, password As String) As Result
            If session Is Nothing Then Return Result.Fail("Sign in again.")
            If String.IsNullOrEmpty(password) Then Return Result.Fail("Enter your password.")
            Dim user = _users.FindById(session.UserId)
            If user Is Nothing OrElse Not user.IsActive OrElse user.Role <> UserRole.Owner Then Return Result.Fail("Only the Owner can do this.")
            If Not PasswordHasher.Verify(password, user.PasswordHash) Then Return Result.Fail("That password isn't right.")
            Return Result.Success()
        End Function

        Public Sub RecordLock(session As SessionUser, idleMinutes As Integer)
            If session Is Nothing Then Return
            _audit.Record(session.UserId, AuditActions.ScreenLocked, "users", session.UserId,
                          If(idleMinutes > 0, $"After {idleMinutes} idle minutes", "Locked by the user"))
        End Sub

        Public Sub Logout(session As SessionUser)
            If session Is Nothing Then Return
            _audit.Record(session.UserId, AuditActions.Logout, "users", session.UserId, Nothing)
        End Sub

        Private Shared Function Locked(until As DateTime, now As DateTime) As LoginResult
            Dim minutes = Math.Max(1, CInt(Math.Ceiling((until - now).TotalMinutes)))
            Return New LoginResult With {
                .Outcome = LoginOutcome.LockedOut,
                .LockedUntil = until,
                .Message = $"Too many wrong passwords. This account is locked until {until:h:mm tt} (about {minutes} {If(minutes = 1, "minute", "minutes")})."
            }
        End Function

        Private Shared Function Shorten(s As String) As String
            Return If(s.Length <= 40, s, s.Substring(0, 40))
        End Function

    End Class

End Namespace
