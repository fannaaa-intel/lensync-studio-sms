Option Strict On
Option Explicit On
Option Infer On

Imports System.Threading.Tasks
Imports LenSync.App.Kit
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Shell

    Public Enum LoginExit
        SignedIn
        OpenConnectionSettings
        Quit
    End Enum

    ''' <summary>
    ''' Sign-in screen (PLAN.md §6.1). No public sign-up: accounts come from the setup wizard or the Owner.
    ''' Five wrong passwords lock the account for five minutes; the message says until when.
    ''' </summary>
    Public NotInheritable Class LoginForm
        Inherits EntryForm

        Private ReadOnly _services As AppServices

        Private ReadOnly lblTitle As LsText = LsText.Heading("Sign in")
        Private ReadOnly lblIntro As LsText = LsText.Para("Use the account the Owner created for you.")
        Private ReadOnly ntcMessage As New LsNotice()
        Private ReadOnly txtUsername As New LsInput With {.LabelText = "Username", .Glyph = Glyphs.Contact, .MaxLength = 40, .Placeholder = "Username"}
        Private ReadOnly txtPassword As New LsInput With {.LabelText = "Password", .Glyph = Glyphs.Lock, .IsPassword = True, .MaxLength = 72, .Placeholder = "Password"}
        Private ReadOnly btnSignIn As New LsButton With {.Text = "Sign in", .Kind = LsButtonKind.Primary}
        Private ReadOnly pnlFoot As New Panel()
        Private ReadOnly lblServer As New LsText With {.Font = Theme.Hint, .ForeColor = Theme.Slate}
        Private ReadOnly lnkConnection As New LsLink With {.Text = "Connection settings", .Glyph = Glyphs.Settings}

        Public Property ExitReason As LoginExit = LoginExit.Quit
        Public Property SignedInUser As SessionUser

        Public Sub New(services As AppServices, studioName As String)
            _services = services
            Text = "LenSync · Sign in"
            Brand.Tagline = $"Front-desk scheduling for {studioName}. Book sessions without overlaps, confirm them, and track every one to completion."
            lblServer.Text = Glyphless(services.Settings.Describe())

            pnlFoot.Height = Theme.Dpi(26)
            pnlFoot.BackColor = Theme.White
            pnlFoot.Controls.Add(lblServer)
            pnlFoot.Controls.Add(lnkConnection)
            AddHandler pnlFoot.Resize, Sub(s, e)
                                           lnkConnection.Location = New Point(pnlFoot.Width - lnkConnection.Width, 0)
                                           lblServer.Bounds = New Rectangle(0, 0, Math.Max(0, lnkConnection.Left - Theme.Dpi(12)), pnlFoot.Height)
                                       End Sub
            lblServer.TextAlign = ContentAlignment.MiddleLeft

            AddHandler btnSignIn.Click, AddressOf SignInClicked
            AddHandler lnkConnection.Click, Sub(s, e)
                                                ExitReason = LoginExit.OpenConnectionSettings
                                                Close()
                                            End Sub
            AddHandler txtUsername.ValueChanged, Sub(s, e) HideNoticeIfInfo()
            AcceptButton = btnSignIn
            BuildColumn()
            ActiveControl = txtUsername
        End Sub

        Private Shared Function Glyphless(s As String) As String
            Return "Server  " & s
        End Function

        Private Sub BuildColumn()
            ResetColumn()
            Place(lblTitle, 6)
            Place(lblIntro, 24)
            If ntcMessage.Visible Then Place(ntcMessage, 18)
            Place(txtUsername, 4)
            Place(txtPassword, 10)
            Place(btnSignIn, 18, Theme.ButtonHeight + 4)
            Place(pnlFoot, 0)
            FinishColumn()
        End Sub

        Private Sub HideNoticeIfInfo()
            If ntcMessage.Visible AndAlso ntcMessage.Kind <> LsNoticeKind.Error Then
                ntcMessage.HideMessage()
                BuildColumn()
            End If
        End Sub

        Private Async Sub SignInClicked(sender As Object, e As EventArgs)
            If btnSignIn.IsBusy Then Return
            Dim user = txtUsername.Text
            Dim pass = txtPassword.Text
            If user.Trim().Length = 0 Then
                txtUsername.SetError("Enter your username.")
                txtUsername.Focus()
                Return
            End If
            If pass.Length = 0 Then
                txtPassword.SetError("Enter your password.")
                txtPassword.Focus()
                Return
            End If

            btnSignIn.SetBusy(True, "Signing in…")
            txtUsername.Enabled = False
            txtPassword.Enabled = False
            Dim result As LoginResult = Nothing
            Dim failure As Exception = Nothing
            Try
                result = Await Task.Run(Function() _services.Auth.Login(user, pass))
            Catch ex As Exception
                failure = ex
            Finally
                If Not IsDisposed Then
                    btnSignIn.SetBusy(False)
                    txtUsername.Enabled = True
                    txtPassword.Enabled = True
                End If
            End Try
            If IsDisposed Then Return

            If failure IsNot Nothing Then
                AppLog.Error("Sign-in failed with an error.", failure)
                ntcMessage.ShowMessage(LsNoticeKind.Error, "LenSync couldn't reach the database.", "Check that MySQL is running in XAMPP, then try again. Use Connection settings if the server moved.")
                BuildColumn()
                Return
            End If

            Select Case result.Outcome
                Case LoginOutcome.Success
                    SignedInUser = result.User
                    ExitReason = LoginExit.SignedIn
                    Close()
                Case LoginOutcome.LockedOut
                    ntcMessage.ShowMessage(LsNoticeKind.Error, "Account locked for now.", result.Message)
                    txtPassword.Text = String.Empty
                    BuildColumn()
                    txtPassword.Focus()
                Case LoginOutcome.Inactive
                    ntcMessage.ShowMessage(LsNoticeKind.Warning, "Account turned off.", result.Message)
                    txtPassword.Text = String.Empty
                    BuildColumn()
                Case Else
                    Dim triesLeft = result.AttemptsLeft.GetValueOrDefault(AuthService.MaxFailedAttempts)
                    If triesLeft <= 2 Then
                        ntcMessage.ShowMessage(LsNoticeKind.Warning, $"{triesLeft} {If(triesLeft = 1, "try", "tries")} left",
                                               $"After {AuthService.MaxFailedAttempts} wrong passwords the account locks for {AuthService.LockDuration.TotalMinutes:0} minutes.")
                        BuildColumn()
                    ElseIf ntcMessage.Visible Then
                        ntcMessage.HideMessage()
                        BuildColumn()
                    End If
                    txtPassword.Text = String.Empty
                    txtPassword.SetError("That username and password don't match.")
                    txtPassword.Focus()
            End Select
        End Sub

    End Class

End Namespace
