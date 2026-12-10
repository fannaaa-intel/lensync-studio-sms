Option Strict On
Option Explicit On
Option Infer On

Imports System.Security.Cryptography
Imports System.Text
Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>
    ''' Staff accounts (PLAN.md §4, §6.1): the Owner creates accounts with a temporary password, edits names and
    ''' roles, deactivates and activates accounts, and resets forgotten passwords. A new or reset password must be changed
    ''' at the next sign-in. Nothing is deleted. The studio always keeps at least one active Owner, and the Owner
    ''' can't deactivate or demote their own account (they'd lock themselves out).
    ''' </summary>
    Public NotInheritable Class StaffService

        Public Const MaxNameLength As Integer = 120
        ' No look-alikes (0/O, 1/l/I) so the password can be read aloud or copied by hand.
        Private Const Letters As String = "abcdefghjkmnpqrstuvwxyz"
        Private Const Digits As String = "23456789"

        Private ReadOnly _users As IUserRepository
        Private ReadOnly _clock As IClock

        Public Sub New(users As IUserRepository, Optional timeSource As IClock = Nothing)
            _users = users
            _clock = If(timeSource, Common.Clock.Current)
        End Sub

        Public Function List(session As SessionUser) As Result(Of List(Of AppUser))
            Dim allowed = Permissions.Check(session, Permission.ManageStaff)
            If Not allowed.Ok Then Return Result(Of List(Of AppUser)).Fail(allowed.Message)
            Return Result(Of List(Of AppUser)).Success(_users.ListAll())
        End Function

        ''' <summary>
        ''' A temporary password like "kmrt-4827": four letters, a dash and four digits, so it meets the password
        ''' rule (8+ characters with a letter and a number). Cryptographically random.
        ''' </summary>
        Public Shared Function GenerateTempPassword() As String
            Dim sb As New StringBuilder()
            Using rng = RandomNumberGenerator.Create()
                For i = 1 To 4
                    sb.Append(Letters(Pick(rng, Letters.Length)))
                Next
                sb.Append("-"c)
                For i = 1 To 4
                    sb.Append(Digits(Pick(rng, Digits.Length)))
                Next
            End Using
            Return sb.ToString()
        End Function

        ''' <summary>Unbiased random index in [0, n).</summary>
        Private Shared Function Pick(rng As RandomNumberGenerator, n As Integer) As Integer
            Dim b(0) As Byte
            Dim limit = 256 - (256 Mod n)
            Do
                rng.GetBytes(b)
            Loop While b(0) >= limit
            Return b(0) Mod n
        End Function

        ''' <summary>Optional email: Nothing when blank, otherwise trimmed. <paramref name="problem"/> is set when it's not valid.</summary>
        Public Shared Function CleanEmail(input As String, ByRef problem As String) As String
            problem = Nothing
            Dim e = If(input, String.Empty).Trim()
            If e.Length = 0 Then Return Nothing
            If Not Validators.IsValidEmail(e) Then problem = "That doesn't look like an email address (name@gmail.com)."
            Return e
        End Function

        ''' <summary>Field names: fullName, username, email.</summary>
        Private Function Validate(input As StaffInput, isNew As Boolean) As Result
            If input Is Nothing Then Return Result.Fail("Nothing to save.")
            Dim name = If(input.FullName, String.Empty).Trim()
            If name.Length = 0 Then Return Result.Fail("Enter the person's full name.", "fullName")
            If name.Length > MaxNameLength Then Return Result.Fail($"Use at most {MaxNameLength} characters.", "fullName")
            Dim emailProblem As String = Nothing
            CleanEmail(input.Email, emailProblem)
            If emailProblem IsNot Nothing Then Return Result.Fail(emailProblem, "email")
            If isNew Then
                Dim problem = Validators.CheckUsername(input.Username)
                If problem IsNot Nothing Then Return Result.Fail(problem, "username")
                If _users.UsernameTaken(Validators.NormalizeUsername(input.Username), Nothing) Then
                    Return Result.Fail("That username is already used. Choose another.", "username")
                End If
            End If
            Return Result.Success()
        End Function

        ''' <summary>Creates an account with a temporary password the person must change at first sign-in.</summary>
        Public Function Create(session As SessionUser, input As StaffInput) As Result(Of TempPasswordIssued)
            Dim allowed = Permissions.Check(session, Permission.ManageStaff)
            If Not allowed.Ok Then Return Result(Of TempPasswordIssued).Fail(allowed.Message)
            Dim v = Validate(input, True)
            If Not v.Ok Then Return Result(Of TempPasswordIssued).Fail(v.Message, v.Field)
            Dim temp = GenerateTempPassword()
            Dim u As New AppUser With {
                .FullName = input.FullName.Trim(),
                .Username = Validators.NormalizeUsername(input.Username),
                .Email = CleanEmail(input.Email, Nothing),
                .PasswordHash = PasswordHasher.Hash(temp),
                .Role = input.Role,
                .IsActive = True,
                .MustChangePassword = True}
            Dim audit = CatalogService.Entry(session, AuditActions.StaffCreated, "users", Nothing, $"{u.FullName} ({u.Username}) · {RoleCodes.Display(u.Role)}")
            u.UserId = _users.InsertUser(u, audit)
            Return Result(Of TempPasswordIssued).Success(
                New TempPasswordIssued With {.UserId = u.UserId, .FullName = u.FullName, .Username = u.Username, .TempPassword = temp},
                $"{u.FullName}'s account is ready.")
        End Function

        ''' <summary>Changes the name and role. The username stays (it's how the person signs in and how the log names them).</summary>
        Public Function Update(session As SessionUser, input As StaffInput) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStaff)
            If Not allowed.Ok Then Return allowed
            If input Is Nothing OrElse Not input.UserId.HasValue Then Return Result.Fail("Nothing to save.")
            Dim v = Validate(input, False)
            If Not v.Ok Then Return v
            Dim u = _users.FindById(input.UserId.Value)
            If u Is Nothing Then Return Result.Fail("That account no longer exists. Refresh the list.")
            If u.Role = UserRole.Owner AndAlso input.Role <> UserRole.Owner Then
                If u.UserId = session.UserId Then Return Result.Fail("You can't remove your own Owner role. Ask another Owner to do it.", "role")
                If u.IsActive AndAlso _users.CountActiveOwners() <= 1 Then Return Result.Fail("The studio needs at least one active Owner.", "role")
            End If
            Dim name = input.FullName.Trim()
            Dim email = CleanEmail(input.Email, Nothing)
            Dim changes As New List(Of String)
            If name <> u.FullName Then changes.Add($"name '{u.FullName}' → '{name}'")
            If input.Role <> u.Role Then changes.Add($"role {RoleCodes.Display(u.Role)} → {RoleCodes.Display(input.Role)}")
            If Not String.Equals(If(email, ""), If(u.Email, ""), StringComparison.OrdinalIgnoreCase) Then
                changes.Add(If(email Is Nothing, "email removed", If(String.IsNullOrEmpty(u.Email), "email added", "email changed")))
            End If
            If changes.Count = 0 Then Return Result.Success("No changes.")
            _users.UpdateAccount(u.UserId, name, input.Role, email,
                                 CatalogService.Entry(session, AuditActions.StaffUpdated, "users", u.UserId, $"{u.Username}: {String.Join(", ", changes)}"))
            Return Result.Success($"{name}'s account saved.")
        End Function

        ''' <summary>Deactivates an account (it can't sign in) or activates it again. History stays.</summary>
        Public Function SetActive(session As SessionUser, userId As Integer, active As Boolean) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStaff)
            If Not allowed.Ok Then Return allowed
            Dim u = _users.FindById(userId)
            If u Is Nothing Then Return Result.Fail("That account no longer exists. Refresh the list.")
            If u.IsActive = active Then Return Result.Success()
            If Not active Then
                If u.UserId = session.UserId Then Return Result.Fail("You can't deactivate your own account while you're signed in to it.")
                If u.Role = UserRole.Owner AndAlso _users.CountActiveOwners() <= 1 Then Return Result.Fail("The studio needs at least one active Owner.")
            End If
            _users.SetActive(u.UserId, active,
                             CatalogService.Entry(session, If(active, AuditActions.StaffActivated, AuditActions.StaffDeactivated), "users", u.UserId, u.Username))
            Return Result.Success(If(active, $"{u.FullName} can sign in again.", $"{u.FullName} can no longer sign in. Their history stays."))
        End Function

        ''' <summary>
        ''' Gives a new temporary password (shown once) and unlocks the account. For your own password use
        ''' My account → Change password instead.
        ''' </summary>
        Public Function ResetPassword(session As SessionUser, userId As Integer) As Result(Of TempPasswordIssued)
            Dim allowed = Permissions.Check(session, Permission.ManageStaff)
            If Not allowed.Ok Then Return Result(Of TempPasswordIssued).Fail(allowed.Message)
            Dim u = _users.FindById(userId)
            If u Is Nothing Then Return Result(Of TempPasswordIssued).Fail("That account no longer exists. Refresh the list.")
            If u.UserId = session.UserId Then Return Result(Of TempPasswordIssued).Fail("To change your own password, use My account → Change password.")
            If Not u.IsActive Then Return Result(Of TempPasswordIssued).Fail($"{u.FullName}'s account is deactivated. Activate it first.")
            Dim temp = GenerateTempPassword()
            _users.ResetPassword(u.UserId, PasswordHasher.Hash(temp),
                                 CatalogService.Entry(session, AuditActions.PasswordReset, "users", u.UserId, u.Username & " · temporary password issued, account unlocked"))
            Return Result(Of TempPasswordIssued).Success(
                New TempPasswordIssued With {.UserId = u.UserId, .FullName = u.FullName, .Username = u.Username, .TempPassword = temp},
                $"{u.FullName}'s password was reset.")
        End Function

        ''' <summary>The signed-in person's own email (My account). Anyone may change their own. Field: email.</summary>
        Public Function UpdateOwnEmail(session As SessionUser, email As String) As Result
            If session Is Nothing Then Return Result.Fail("Sign in first.")
            Dim problem As String = Nothing
            Dim clean = CleanEmail(email, problem)
            If problem IsNot Nothing Then Return Result.Fail(problem, "email")
            Dim u = _users.FindById(session.UserId)
            If u Is Nothing OrElse Not u.IsActive Then Return Result.Fail("This account can't be changed right now. Sign in again.")
            If String.Equals(If(clean, ""), If(u.Email, ""), StringComparison.OrdinalIgnoreCase) Then Return Result.Success("No changes.")
            _users.UpdateEmail(u.UserId, clean,
                               CatalogService.Entry(session, AuditActions.AccountEmailChanged, "users", u.UserId,
                                                    u.Username & If(clean Is Nothing, " · email removed", " · email set to " & PasswordResetService.MaskEmail(clean))))
            Return Result.Success(If(clean Is Nothing, "Email removed. Forgot password? will need the Owner.", "Email saved. Reset codes will go there."))
        End Function

        ''' <summary>The account's own email, read fresh (My account).</summary>
        Public Function OwnEmail(session As SessionUser) As String
            If session Is Nothing Then Return Nothing
            Dim u = _users.FindById(session.UserId)
            Return If(u Is Nothing, Nothing, u.Email)
        End Function

        ''' <summary>"Locked until 2:41 PM", "Active", "Deactivated" for the list.</summary>
        Public Function StatusText(u As AppUser) As String
            If Not u.IsActive Then Return "Deactivated"
            If u.LockedUntil.HasValue AndAlso u.LockedUntil.Value > _clock.Now Then Return "Locked"
            If u.MustChangePassword Then Return "Temporary password"
            Return "Active"
        End Function

    End Class

End Namespace
