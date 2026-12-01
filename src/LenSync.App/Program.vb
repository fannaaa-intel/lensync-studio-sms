Option Strict On
Option Explicit On
Option Infer On

Imports System.Threading
Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

''' <summary>
''' Start-up flow (design/diagrams/flow-setup-login): database connection → first-run setup (only while there
''' is no Owner) → sign in → shell. Signing out returns to sign in. Every window here opens maximized.
''' </summary>
Public Module Program

    <STAThread>
    Public Sub Main()
        Application.EnableVisualStyles()
        Application.SetCompatibleTextRenderingDefault(False)
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException)
        AddHandler Application.ThreadException, AddressOf OnThreadException
        AddHandler AppDomain.CurrentDomain.UnhandledException, AddressOf OnDomainException

        Dim mutexCreated As Boolean
        Using appMutex As New Mutex(True, "Local\LenSync.Studio.SMS", mutexCreated)
            If Not mutexCreated Then
                LsDialog.Info(Nothing, "LenSync is already open.", "Look for it on the taskbar.")
                Return
            End If
            Try
                RunFlow()
            Catch ex As Exception
                AppLog.Error("Start-up failed.", ex)
                LsDialog.Error(Nothing, "LenSync has to close.", "Something unexpected happened while starting. Details were saved to " & AppLog.LogFolder & ".")
            End Try
        End Using
    End Sub

    Private Sub RunFlow()
        Dim connection As New ConnectionService(New ConfigStore())
        Dim settings = connection.Load()
        Dim problem As ConnectionProbe = Nothing
        Dim showConnection = settings Is Nothing

        Do
            If showConnection Then
                Dim firstRun = settings Is Nothing
                Using f As New ConnectionForm(connection, settings, firstRun, problem)
                    Application.Run(f)
                    If f.DialogResult = DialogResult.OK Then
                        settings = f.SavedSettings
                    ElseIf firstRun OrElse problem IsNot Nothing Then
                        Return   ' Nothing usable to connect to.
                    End If
                End Using
                showConnection = False
                problem = Nothing
            End If

            Dim probe = connection.Probe(settings)
            If Not probe.CanContinue Then
                problem = probe
                showConnection = True
                Continue Do
            End If

            Dim services As New AppServices(settings)
            services.SyncClock()
            Dim user As SessionUser = Nothing

            If probe.State = ConnectionState.NeedsSetup Then
                Using w As New SetupWizardForm(services)
                    Application.Run(w)
                    If w.OwnerSession Is Nothing Then Return
                    user = w.OwnerSession
                End Using
            End If

            Dim studio = services.StudioName()
            Do
                If user Is Nothing Then
                    Using l As New LoginForm(services, studio)
                        Application.Run(l)
                        Select Case l.ExitReason
                            Case LoginExit.SignedIn
                                user = l.SignedInUser
                            Case LoginExit.OpenConnectionSettings
                                showConnection = True
                                Exit Do
                            Case Else
                                Return
                        End Select
                    End Using
                End If

                services.CurrentUser = user
                Using s As New ShellForm(services, user, studio)
                    Application.Run(s)
                    If s.ExitReason <> ShellExit.SignedOut Then Return
                End Using
                services.CurrentUser = Nothing
                user = Nothing
            Loop
        Loop
    End Sub

    Private Sub OnThreadException(sender As Object, e As ThreadExceptionEventArgs)
        AppLog.Error("Unhandled UI error.", e.Exception)
        Try
            LsDialog.Error(Form.ActiveForm, "Something went wrong.", "LenSync kept running, but that last action didn't finish. Details were saved to " & AppLog.LogFolder & ".")
        Catch
            ' Never let the error dialog itself crash the app.
        End Try
    End Sub

    Private Sub OnDomainException(sender As Object, e As UnhandledExceptionEventArgs)
        AppLog.Error("Unhandled error.", TryCast(e.ExceptionObject, Exception))
    End Sub

End Module
