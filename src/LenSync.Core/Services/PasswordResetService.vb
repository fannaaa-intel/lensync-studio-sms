Option Strict On
Option Explicit On
Option Infer On

Imports System.Security.Cryptography
Imports System.Text.RegularExpressions
Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>
    ''' "Forgot password?" by email (v1.4, PLAN.md §14). LenSync emails a 6-digit code to the account's address; the
    ''' person enters it on the sign-in screen with a new password. Rules: a code works for 10 minutes and once, a
    ''' newer code replaces older ones, 5 wrong tries block a code, one code per minute and 5 per hour per account.
    ''' Only a BCrypt hash of the code is stored, and the code is never logged or audited.
    ''' </summary>
    Public NotInheritable Class PasswordResetService

        Public Shared ReadOnly CodeLifetime As TimeSpan = TimeSpan.FromMinutes(10)
        Public Shared ReadOnly ResendWait As TimeSpan = TimeSpan.FromSeconds(60)
        Public Const MaxCodeAttempts As Integer = 5
        Public Const MaxCodesPerHour As Integer = 5
        Public Const CodeLength As Integer = 6

        ''' <summary>Same message for an unknown username, an account without email and a turned-off account.</summary>
        Public Const CantSendMessage As String =
            "LenSync can't email a code for that username. Check the spelling, or ask the Owner to reset your password in Settings → Staff."
        Private Const NoActiveCode As String = "That code has expired or was already used. Ask for a new one."
        Private Shared ReadOnly CodePattern As New Regex("^\d{6}$", RegexOptions.CultureInvariant)

        Private ReadOnly _users As IUserRepository
        Private ReadOnly _resets As IPasswordResetRepository
        Private ReadOnly _store As IEmailSettingsStore
        Private ReadOnly _mailer As IMailSender
        Private ReadOnly _audit As IAuditService
        Private ReadOnly _clock As IClock

        Public Sub New(users As IUserRepository, resets As IPasswordResetRepository, store As IEmailSettingsStore, mailer As IMailSender,
                       audit As IAuditService, Optional timeSource As IClock = Nothing)
            _users = users
            _resets = resets
            _store = store
            _mailer = mailer
            _audit = audit
            _clock = If(timeSource, Common.Clock.Current)
        End Sub

        ''' <summary>Emails a new code to the account's address. Field "username" on input errors.</summary>
        Public Function RequestCode(username As String, studioName As String) As Result(Of ResetCodeSent)
            Dim name = Validators.NormalizeUsername(username)
            If name.Length = 0 Then Return Result(Of ResetCodeSent).Fail("Enter your username.", "username")
            Dim settings = _store.LoadEmailSettings()
            If Not settings.IsComplete Then
                Return Result(Of ResetCodeSent).Fail("Emailed codes aren't set up on this PC. Ask the Owner to reset your password in Settings → Staff.")
            End If

            Dim user = _users.FindByUsername(name)
            If user Is Nothing OrElse Not user.IsActive OrElse Not Validators.IsValidEmail(user.Email) Then
                Return Result(Of ResetCodeSent).Fail(CantSendMessage, "username")
            End If

            Dim now = _clock.Now
            Dim recent = _resets.RequestTimes(user.UserId, now.AddHours(-1))
            If recent.Count > 0 AndAlso now - recent(0) < ResendWait Then
                Dim wait = Math.Max(1, CInt(Math.Ceiling((ResendWait - (now - recent(0))).TotalSeconds)))
                Return Result(Of ResetCodeSent).Fail($"A code was just sent. Wait {wait} seconds before asking for another.")
            End If
            If recent.Count >= MaxCodesPerHour Then
                Return Result(Of ResetCodeSent).Fail("Too many codes were asked for this account in the last hour. Try again later, or ask the Owner.")
            End If

            Dim code = GenerateCode()
            Dim expires = now.Add(CodeLifetime)
            Dim resetId = _resets.Insert(user.UserId, PasswordHasher.Hash(code), now, expires)
            Dim sent = _mailer.Send(settings, user.Email.Trim(), user.FullName, "Your LenSync password reset code", BuildBody(user, code, studioName))
            If Not sent.Ok Then
                _resets.Discard(resetId)
                Return Result(Of ResetCodeSent).Fail("The code couldn't be emailed. " & sent.Message)
            End If
            Dim masked = MaskEmail(user.Email)
            _audit.Record(user.UserId, AuditActions.ResetCodeSent, "users", user.UserId, "Code emailed to " & masked)
            Return Result(Of ResetCodeSent).Success(
                New ResetCodeSent With {.Username = user.Username, .MaskedEmail = masked, .ExpiresAt = expires},
                "We emailed a code to " & masked & ".")
        End Function

        ''' <summary>
        ''' Checks the code and sets the new password. The password rules are checked first, so a typo there doesn't
        ''' use up a try. Field names: username, code, new, confirm.
        ''' </summary>
        Public Function ResetWithCode(username As String, code As String, newPassword As String, confirmPassword As String) As Result
            Dim name = Validators.NormalizeUsername(username)
            If name.Length = 0 Then Return Result.Fail("Enter your username.", "username")
            Dim digits = If(code, String.Empty).Replace(" ", "").Trim()
            If Not CodePattern.IsMatch(digits) Then Return Result.Fail("Enter the 6-digit code from the email.", "code")
            Dim problem = Validators.CheckPassword(newPassword)
            If problem IsNot Nothing Then Return Result.Fail(problem, "new")
            If Not String.Equals(newPassword, confirmPassword, StringComparison.Ordinal) Then Return Result.Fail("The two new passwords don't match.", "confirm")

            Dim user = _users.FindByUsername(name)
            If user Is Nothing OrElse Not user.IsActive Then Return Result.Fail(NoActiveCode, "code")
            Dim now = _clock.Now
            Dim active = _resets.FindActive(user.UserId, now)
            If active Is Nothing Then Return Result.Fail(NoActiveCode, "code")
            If active.Attempts >= MaxCodeAttempts Then Return Result.Fail("Too many wrong codes. Ask for a new one.", "code")

            If Not PasswordHasher.Verify(digits, active.CodeHash) Then
                _resets.AddAttempt(active.ResetId)
                Dim left = MaxCodeAttempts - (active.Attempts + 1)
                _audit.Record(user.UserId, AuditActions.ResetCodeWrong, "users", user.UserId, $"Wrong reset code ({active.Attempts + 1} of {MaxCodeAttempts}).")
                If left <= 0 Then Return Result.Fail("That code isn't right, and it's now blocked. Ask for a new one.", "code")
                Return Result.Fail($"That code isn't right. {left} {If(left = 1, "try", "tries")} left.", "code")
            End If

            Dim audit As New AuditEntry With {
                .UserId = user.UserId, .Action = AuditActions.PasswordResetByEmail, .Entity = "users", .EntityId = user.UserId,
                .Details = "New password set with an emailed code; account unlocked"}
            _resets.CompleteReset(user.UserId, PasswordHasher.Hash(newPassword), now, audit)
            Return Result.Success("Password changed. Log in with your new password.")
        End Function

        ''' <summary>A uniformly random 6-digit code (000000–999999) from the system's secure generator.</summary>
        Public Shared Function GenerateCode() As String
            Dim b(3) As Byte
            Const range As UInteger = 1000000UI
            Dim limit = UInteger.MaxValue - (UInteger.MaxValue Mod range) ' reject the biased tail
            Using rng = RandomNumberGenerator.Create()
                Do
                    rng.GetBytes(b)
                    Dim n = BitConverter.ToUInt32(b, 0)
                    If n < limit Then Return (n Mod range).ToString("000000", Globalization.CultureInfo.InvariantCulture)
                Loop
            End Using
        End Function

        ''' <summary>"maria.santos@gmail.com" → "ma•••@gmail.com" (enough to recognise, not to read off the screen).</summary>
        Public Shared Function MaskEmail(email As String) As String
            Dim e = If(email, String.Empty).Trim()
            Dim at = e.IndexOf("@"c)
            If at <= 0 Then Return "•••"
            Dim local = e.Substring(0, at)
            Dim keep = If(local.Length <= 2, 1, 2)
            Return local.Substring(0, keep) & "•••" & e.Substring(at)
        End Function

        Private Shared Function BuildBody(user As AppUser, code As String, studioName As String) As String
            Dim first = user.FullName.Split(New Char() {" "c}, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()
            Dim studio = If(String.IsNullOrWhiteSpace(studioName), "", " · " & studioName.Trim())
            Return $"Hi {If(first, user.Username)}," & vbCrLf & vbCrLf &
                   $"Your LenSync password reset code for the account ""{user.Username}"" is:" & vbCrLf & vbCrLf &
                   $"    {code.Substring(0, 3)} {code.Substring(3)}" & vbCrLf & vbCrLf &
                   $"Enter it on the LenSync sign-in screen with your new password. It works once, for {CInt(CodeLifetime.TotalMinutes)} minutes." & vbCrLf & vbCrLf &
                   "Didn't ask for this? Ignore this email; your password stays the same. You may want to tell the studio Owner." & vbCrLf & vbCrLf &
                   "— LenSync" & studio
        End Function

    End Class

End Namespace
