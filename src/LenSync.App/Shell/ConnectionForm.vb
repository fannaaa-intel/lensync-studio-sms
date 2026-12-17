Option Strict On
Option Explicit On
Option Infer On

Imports System.Threading.Tasks
Imports LenSync.App.Kit
Imports LenSync.Core.Common
Imports LenSync.Core.Services

Namespace Shell

    ''' <summary>
    ''' Database connection screen (PLAN.md §6.7). Works before anyone signs in. Save and continue checks the
    ''' server, the database and the tables for the values on screen and, when they're usable, writes
    ''' lensync.config with the password DPAPI-encrypted. Create tables appears when that check finds an empty
    ''' database, and runs the embedded schema. There is no separate Test connection step.
    ''' </summary>
    Public NotInheritable Class ConnectionForm
        Inherits EntryForm

        Private ReadOnly _service As ConnectionService
        Private ReadOnly _firstRun As Boolean

        Private ReadOnly lblTitle As LsText = LsText.Heading("Database connection")
        Private ReadOnly lblIntro As LsText
        Private ReadOnly ntcResult As New LsNotice()
        Private ReadOnly txtHost As New LsInput With {.LabelText = "Server (host or IP)", .Required = True, .MaxLength = 120, .Placeholder = "localhost or 192.168.1.10"}
        Private ReadOnly txtPort As New LsInput With {.LabelText = "Port", .Required = True, .MaxLength = 5, .HintText = "XAMPP uses 3306"}
        Private ReadOnly txtDatabase As New LsInput With {.LabelText = "Database", .Required = True, .MaxLength = 64}
        Private ReadOnly txtUser As New LsInput With {.LabelText = "User", .Required = True, .MaxLength = 80}
        Private ReadOnly txtPassword As New LsInput With {.LabelText = "Password", .IsPassword = True, .MaxLength = 128, .HintText = "Stored encrypted with Windows DPAPI. Never shown or logged."}
        Private ReadOnly pnlButtons As New Panel()
        Private ReadOnly btnInstall As New LsButton With {.Text = "Create tables", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Add, .Visible = False}
        Private ReadOnly btnCancel As New LsButton With {.Text = "Cancel", .Kind = LsButtonKind.Ghost}
        Private ReadOnly btnSave As New LsButton With {.Text = "Save and continue", .Kind = LsButtonKind.Primary}

        ''' <summary>The values the last check ran on; Create tables acts on these.</summary>
        Private _tested As ConnectionSettings
        Private _probe As ConnectionProbe

        ''' <summary>The settings that were saved (valid when DialogResult = OK).</summary>
        Public ReadOnly Property SavedSettings As ConnectionSettings

        Public Sub New(service As ConnectionService, current As ConnectionSettings, firstRun As Boolean, Optional problem As ConnectionProbe = Nothing)
            _service = service
            _firstRun = firstRun
            Text = "LenSync · Database connection"
            ColumnWidth96 = 580   ' room for Create tables · Exit · Save on one row
            Brand.Tagline = "LenSync keeps the studio's appointments in one database. Every front-desk PC connects to the same server."

            lblIntro = LsText.Para("LenSync needs the studio database before anyone can sign in. These settings are saved in lensync.config on this PC.")
            Dim s = If(current, New ConnectionSettings())
            txtHost.Text = s.Host
            txtPort.Text = s.Port.ToString()
            txtDatabase.Text = s.Database
            txtUser.Text = s.User
            txtPassword.Text = s.Password
            btnCancel.Text = If(firstRun, "Exit", "Cancel")

            For Each inp In {txtHost, txtPort, txtDatabase, txtUser, txtPassword}
                AddHandler inp.ValueChanged, AddressOf FieldsChanged
            Next
            AddHandler btnInstall.Click, AddressOf InstallClicked
            AddHandler btnSave.Click, AddressOf SaveClicked
            AddHandler btnCancel.Click, Sub(sender, e)
                                            DialogResult = DialogResult.Cancel
                                            Close()
                                        End Sub
            CancelButton = btnCancel

            pnlButtons.Height = Theme.Dpi(Theme.ButtonHeight)
            pnlButtons.BackColor = Theme.White
            pnlButtons.Controls.AddRange({btnInstall, btnCancel, btnSave})
            AddHandler pnlButtons.Resize, Sub(sender, e) LayoutButtons()

            If problem IsNot Nothing Then ShowProbe(problem)
            BuildColumn()
            ActiveControl = If(problem IsNot Nothing AndAlso problem.State = ConnectionState.AccessDenied, CType(txtPassword, Control), btnSave)
        End Sub

        Private Sub BuildColumn()
            ResetColumn()
            Place(lblTitle, 6)
            Place(lblIntro, 20)
            If ntcResult.Visible Then Place(ntcResult, 18)
            txtPort.Height = txtHost.Height
            PlaceRow(txtHost, txtPort)
            PlaceRow(txtDatabase, txtUser)
            Place(txtPassword, 18)
            Place(pnlButtons, 0)
            FinishColumn()
            LayoutButtons()
        End Sub

        Private Sub LayoutButtons()
            Dim h = pnlButtons.Height
            btnSave.Width = btnSave.PreferredWidth()
            btnSave.Location = New Point(pnlButtons.Width - btnSave.Width, 0)
            btnCancel.Width = btnCancel.PreferredWidth() - Theme.Dpi(20)
            btnCancel.Location = New Point(btnSave.Left - btnCancel.Width - Theme.Dpi(8), 0)
            btnInstall.Width = btnInstall.PreferredWidth()
            btnInstall.Location = New Point(0, 0)
            For Each b In {btnInstall, btnCancel, btnSave}
                b.Height = h
            Next
        End Sub

        Private Function ReadFields(ByRef settings As ConnectionSettings) As Boolean
            Dim port As Integer
            If Not Integer.TryParse(txtPort.Text.Trim(), port) Then
                txtPort.SetError("Enter a number, like 3306.")
                Return False
            End If
            settings = New ConnectionSettings With {
                .Host = txtHost.Text.Trim(),
                .Port = port,
                .Database = txtDatabase.Text.Trim(),
                .User = txtUser.Text.Trim(),
                .Password = txtPassword.Text
            }
            Dim check = ConnectionService.Validate(settings)
            If Not check.Ok Then
                Select Case check.Field
                    Case "host" : txtHost.SetError(check.Message)
                    Case "port" : txtPort.SetError(check.Message)
                    Case "database" : txtDatabase.SetError(check.Message)
                    Case "user" : txtUser.SetError(check.Message)
                End Select
                Return False
            End If
            Return True
        End Function

        Private Sub FieldsChanged(sender As Object, e As EventArgs)
            ' Any edit means the last check no longer describes what's on screen.
            If _tested IsNot Nothing Then
                _tested = Nothing
                btnInstall.Visible = False
            End If
        End Sub

        Private Async Sub InstallClicked(sender As Object, e As EventArgs)
            If _tested Is Nothing Then Return
            Dim s = _tested
            If Not LsDialog.Confirm(Me, "Create the LenSync tables?",
                                    $"This creates the database {s.Database} on {s.Host}:{s.Port} if needed, adds LenSync's tables and the starting price list. Existing data is never deleted.",
                                    "Create tables", "Not now") Then Return
            SetBusy(True, btnInstall, "Creating…")
            Try
                Dim result = Await Task.Run(Function() _service.Install(s))
                If IsDisposed Then Return
                If Not result.Ok Then
                    ntcResult.ShowMessage(LsNoticeKind.Error, "The tables weren't created.", result.Message)
                    BuildColumn()
                    Return
                End If
                LsToast.Pop(Me, result.Message, LsToastKind.Success)
                Dim probe = Await Task.Run(Function() _service.Probe(s))
                If IsDisposed Then Return
                ShowProbe(probe)
            Finally
                If Not IsDisposed Then SetBusy(False, btnInstall)
            End Try
        End Sub

        Private Async Sub SaveClicked(sender As Object, e As EventArgs)
            If btnSave.IsBusy Then Return
            Dim s As ConnectionSettings = Nothing
            If Not ReadFields(s) Then Return
            ' Check exactly the values on screen before saving them.
            Dim probe As ConnectionProbe
            SetBusy(True, btnSave, "Connecting…")
            Try
                probe = Await Task.Run(Function() _service.Probe(s))
            Finally
                If Not IsDisposed Then SetBusy(False, btnSave)
            End Try
            If IsDisposed Then Return
            _tested = s
            If Not probe.CanContinue Then
                ShowProbe(probe)
                Return
            End If
            Dim result = _service.Save(s)
            If Not result.Ok Then
                LsDialog.Error(Me, "The settings weren't saved.", result.Message)
                Return
            End If
            _SavedSettings = s
            DialogResult = DialogResult.OK
            Close()
        End Sub

        Private Sub ShowProbe(probe As ConnectionProbe)
            _probe = probe
            Dim kind As LsNoticeKind
            Select Case probe.State
                Case ConnectionState.Ready, ConnectionState.NeedsSetup : kind = LsNoticeKind.Success
                Case ConnectionState.DatabaseMissing, ConnectionState.TablesMissing : kind = LsNoticeKind.Warning
                Case Else : kind = LsNoticeKind.Error
            End Select
            ntcResult.ShowMessage(kind, probe.Title, probe.Detail)
            btnInstall.Visible = probe.CanInstall AndAlso _tested IsNot Nothing
            If probe.State = ConnectionState.AccessDenied Then txtPassword.SetError("Check the user and password.", shake:=False)
            BuildColumn()
            If btnInstall.Visible Then btnInstall.Focus() Else btnSave.Focus()
        End Sub

        Private Sub SetBusy(busy As Boolean, button As LsButton, Optional text As String = Nothing)
            button.SetBusy(busy, text)
            For Each c In {txtHost, txtPort, txtDatabase, txtUser, txtPassword}
                c.Enabled = Not busy
            Next
            For Each b In {btnInstall, btnSave}
                If b IsNot button Then b.Enabled = Not busy
            Next
            UseWaitCursor = busy
        End Sub

    End Class

End Namespace
