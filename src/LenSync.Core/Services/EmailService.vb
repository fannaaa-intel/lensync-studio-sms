Option Strict On
Option Explicit On
Option Infer On

Imports System.Net
Imports System.Net.Mail
Imports System.Text
Imports LenSync.Core.Common
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>Sends one plain-text email. Faked in unit tests.</summary>
    Public Interface IMailSender
        ''' <summary>Success, or a failure worded for the front desk (never includes the password).</summary>
        Function Send(settings As EmailSettings, toAddress As String, toName As String, subject As String, body As String) As Result
    End Interface

    ''' <summary>Where this PC keeps its email settings (lensync.config). Faked in unit tests.</summary>
    Public Interface IEmailSettingsStore
        Function LoadEmailSettings() As EmailSettings
        Sub SaveEmailSettings(s As EmailSettings)
    End Interface

    ''' <summary>Gmail SMTP (smtp.gmail.com:587, STARTTLS) signed in with a Google app password.</summary>
    Public NotInheritable Class SmtpMailSender
        Implements IMailSender

        Public Const TimeoutMs As Integer = 20000

        Shared Sub New()
            ' .NET 4.8 follows the OS defaults; make sure TLS 1.2 is allowed for Gmail on older Windows builds.
            ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol Or SecurityProtocolType.Tls12
        End Sub

        Public Function Send(settings As EmailSettings, toAddress As String, toName As String, subject As String, body As String) As Result Implements IMailSender.Send
            If settings Is Nothing OrElse Not settings.IsComplete Then Return Result.Fail("Email isn't set up on this PC yet.")
            Try
                Using client As New SmtpClient(settings.Host, settings.Port)
                    client.EnableSsl = True
                    client.DeliveryMethod = SmtpDeliveryMethod.Network
                    client.UseDefaultCredentials = False
                    client.Credentials = New NetworkCredential(settings.SenderAddress, settings.AppPassword)
                    client.Timeout = TimeoutMs
                    Dim fromName = If(String.IsNullOrWhiteSpace(settings.SenderName), "LenSync", settings.SenderName)
                    Using msg As New MailMessage(New MailAddress(settings.SenderAddress, fromName, Encoding.UTF8),
                                                 New MailAddress(toAddress, If(toName, String.Empty), Encoding.UTF8))
                        msg.Subject = subject
                        msg.SubjectEncoding = Encoding.UTF8
                        msg.Body = body
                        msg.BodyEncoding = Encoding.UTF8
                        msg.IsBodyHtml = False
                        client.Send(msg)
                    End Using
                End Using
                Return Result.Success()
            Catch ex As FormatException
                Return Result.Fail("One of the email addresses isn't valid.")
            Catch ex As SmtpException
                AppLog.Error("Sending email failed (" & ex.StatusCode.ToString() & ").", ex)
                Return Result.Fail(Explain(ex))
            Catch ex As Exception
                AppLog.Error("Sending email failed.", ex)
                Return Result.Fail("The email couldn't be sent: " & ex.Message)
            End Try
        End Function

        Private Shared Function Explain(ex As SmtpException) As String
            Dim text = ex.Message & " " & If(ex.InnerException IsNot Nothing, ex.InnerException.Message, "")
            If text.Contains("5.7.8") OrElse text.Contains("5.7.0") OrElse text.IndexOf("Authentication", StringComparison.OrdinalIgnoreCase) >= 0 OrElse
               text.IndexOf("Username and Password not accepted", StringComparison.OrdinalIgnoreCase) >= 0 Then
                Return "Gmail refused the sign-in. Check the address and the app password, and that 2-Step Verification is still on for that Google account."
            End If
            If TypeOf ex.InnerException Is WebException OrElse TypeOf ex.InnerException Is Sockets.SocketException OrElse
               TypeOf ex.InnerException Is IO.IOException OrElse ex.StatusCode = SmtpStatusCode.GeneralFailure Then
                Return "LenSync couldn't reach smtp.gmail.com. Check this PC's internet connection and try again."
            End If
            If ex.StatusCode = SmtpStatusCode.MailboxUnavailable OrElse ex.StatusCode = SmtpStatusCode.MailboxNameNotAllowed Then
                Return "Gmail wouldn't deliver to that address. Check the spelling of the email address."
            End If
            Return "The email couldn't be sent (" & ex.StatusCode.ToString() & ")."
        End Function

    End Class

    ''' <summary>What the Settings → Email page shows. The app password itself never goes back to the UI.</summary>
    Public Class EmailSetup
        Public Property SenderAddress As String = String.Empty
        Public Property SenderName As String = String.Empty
        Public Property HasPassword As Boolean
    End Class

    ''' <summary>
    ''' The Gmail account LenSync sends password reset codes from (v1.4, Owner only). Settings are per PC because the
    ''' app password is encrypted for this PC (DPAPI), like the database password.
    ''' </summary>
    Public NotInheritable Class EmailService

        Public Const AppPasswordLength As Integer = 16

        Private ReadOnly _store As IEmailSettingsStore
        Private ReadOnly _mailer As IMailSender
        Private ReadOnly _audit As IAuditService

        Public Sub New(store As IEmailSettingsStore, mailer As IMailSender, audit As IAuditService)
            _store = store
            _mailer = mailer
            _audit = audit
        End Sub

        ''' <summary>True when this PC can email reset codes (used by the sign-in screen; no session needed).</summary>
        Public Function IsConfigured() As Boolean
            Try
                Return _store.LoadEmailSettings().IsComplete
            Catch ex As Exception
                AppLog.Error("Email settings couldn't be read.", ex)
                Return False
            End Try
        End Function

        Public Function Load(session As SessionUser) As Result(Of EmailSetup)
            Dim allowed = Permissions.Check(session, Permission.ManageStudio)
            If Not allowed.Ok Then Return Result(Of EmailSetup).Fail(allowed.Message)
            Dim s = _store.LoadEmailSettings()
            Return Result(Of EmailSetup).Success(New EmailSetup With {
                .SenderAddress = s.SenderAddress, .SenderName = s.SenderName, .HasPassword = Not String.IsNullOrEmpty(s.AppPassword)})
        End Function

        ''' <summary>Google shows app passwords as "abcd efgh ijkl mnop"; LenSync stores the 16 letters only.</summary>
        Public Shared Function NormalizeAppPassword(input As String) As String
            If input Is Nothing Then Return String.Empty
            Dim sb As New StringBuilder()
            For Each c In input
                If Not Char.IsWhiteSpace(c) AndAlso c <> "-"c Then sb.Append(c)
            Next
            Return sb.ToString()
        End Function

        ''' <summary>
        ''' Checks the entered values and returns the settings to use. A blank <paramref name="appPassword"/> keeps the
        ''' saved one. Field names: sender, password, to.
        ''' </summary>
        Private Function Resolve(sender As String, name As String, appPassword As String, ByRef settings As EmailSettings) As Result
            Dim address = If(sender, String.Empty).Trim()
            If address.Length = 0 Then Return Result.Fail("Enter the Gmail address that sends the codes.", "sender")
            If Not Validators.IsValidEmail(address) Then Return Result.Fail("That doesn't look like an email address (name@gmail.com).", "sender")
            Dim saved = _store.LoadEmailSettings()
            Dim pw = NormalizeAppPassword(appPassword)
            If pw.Length = 0 Then
                If String.IsNullOrEmpty(saved.AppPassword) Then Return Result.Fail("Paste the 16-letter app password from Google.", "password")
                pw = saved.AppPassword
            ElseIf pw.Length <> AppPasswordLength OrElse Not pw.All(Function(c) Char.IsLetterOrDigit(c)) Then
                Return Result.Fail($"A Google app password has {AppPasswordLength} letters (spaces don't matter). Copy it again from myaccount.google.com/apppasswords.", "password")
            End If
            settings = New EmailSettings With {
                .SenderAddress = address,
                .SenderName = If(name, String.Empty).Trim(),
                .AppPassword = pw,
                .Host = EmailSettings.GmailHost,
                .Port = EmailSettings.GmailPort}
            Return Result.Success()
        End Function

        Public Function Save(session As SessionUser, sender As String, name As String, appPassword As String) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStudio)
            If Not allowed.Ok Then Return allowed
            Dim s As EmailSettings = Nothing
            Dim v = Resolve(sender, name, appPassword, s)
            If Not v.Ok Then Return v
            _store.SaveEmailSettings(s)
            _audit.Record(session.UserId, AuditActions.EmailSettingsChanged, "email", Nothing, "Reset codes sent from " & s.SenderAddress & " (this PC)")
            Return Result.Success("Email settings saved on this PC.")
        End Function

        ''' <summary>Deactivates emailed codes on this PC (Forgot password goes back to "ask the Owner").</summary>
        Public Function Clear(session As SessionUser) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStudio)
            If Not allowed.Ok Then Return allowed
            _store.SaveEmailSettings(New EmailSettings())
            _audit.Record(session.UserId, AuditActions.EmailSettingsChanged, "email", Nothing, "Emailed reset codes deactivated (this PC)")
            Return Result.Success("Emailed reset codes are deactivated on this PC.")
        End Function

        ''' <summary>Sends a test email with the entered (not necessarily saved) values.</summary>
        Public Function SendTest(session As SessionUser, sender As String, name As String, appPassword As String, toAddress As String) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStudio)
            If Not allowed.Ok Then Return allowed
            Dim s As EmailSettings = Nothing
            Dim v = Resolve(sender, name, appPassword, s)
            If Not v.Ok Then Return v
            Dim target = If(toAddress, String.Empty).Trim()
            If target.Length = 0 Then target = s.SenderAddress
            If Not Validators.IsValidEmail(target) Then Return Result.Fail("Enter a valid address to send the test to.", "to")
            Dim body = "This is a test from LenSync." & vbCrLf & vbCrLf &
                       "If you can read this, password reset codes can be emailed from this PC." & vbCrLf & vbCrLf &
                       "— LenSync"
            Dim r = _mailer.Send(s, target, session.FullName, "LenSync test email", body)
            If Not r.Ok Then Return r
            Return Result.Success($"Test email sent to {target}. Check the inbox (and Spam).")
        End Function

    End Class

End Namespace
