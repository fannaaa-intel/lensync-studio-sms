Option Strict On
Option Explicit On
Option Infer On

Imports System.Diagnostics
Imports System.Globalization
Imports System.IO
Imports System.Threading.Tasks
Imports LenSync.App.Drawers
Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Views

    ' ======================================================================== Staff accounts
    ''' <summary>
    ''' Staff accounts (Owner only, PLAN.md §6.1): add with a temporary password, edit name and role, reset a
    ''' forgotten password (which also unlocks), turn accounts off and on. Nothing is deleted.
    ''' </summary>
    Public NotInheritable Class StaffPage
        Inherits SettingsPage

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly crdList As New LsCard With {.HasShadow = False, .Heading = "Staff accounts"}
        Private ReadOnly dgvStaff As New LsGrid With {.EmptyText = "No accounts yet."}
        Private ReadOnly btnAdd As New LsButton With {.Text = "Add account", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Add}
        Private ReadOnly btnEdit As New LsButton With {.Text = "Edit", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Edit}
        Private ReadOnly btnReset As New LsButton With {.Text = "Reset password…", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Key}
        Private ReadOnly btnToggle As New LsButton With {.Text = "Turn off", .Kind = LsButtonKind.Secondary}
        Private _drawer As StaffDrawer

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            dgvStaff.AddColumn("name", "Name", 21)
            dgvStaff.AddColumn("username", "Username", 12)
            dgvStaff.AddColumn("email", "Email", 22)
            dgvStaff.AddColumn("role", "Role", 10)
            dgvStaff.AddColumn("status", "Status", 14)
            dgvStaff.AddColumn("last", "Last sign-in", 21)
            AddHandler dgvStaff.CellPainting, Sub(s, e)
                                                  If e.RowIndex >= 0 AndAlso dgvStaff.Columns(e.ColumnIndex).Name = "status" Then LsGrid.PaintPill(e, CStr(e.Value), CStr(e.Value) = "Active")
                                              End Sub
            AddHandler dgvStaff.SelectionChanged, Sub(s, e) UpdateButtons()
            AddHandler dgvStaff.RowActivated, Sub(s, e) OpenDrawer(TryCast(dgvStaff.SelectedItem, AppUser))
            crdList.Controls.AddRange(New Control() {dgvStaff, btnAdd, btnEdit, btnReset, btnToggle})
            Controls.Add(crdList)
            AddHandler btnAdd.Click, Sub(s, e) OpenDrawer(Nothing)
            AddHandler btnEdit.Click, Sub(s, e) OpenDrawer(TryCast(dgvStaff.SelectedItem, AppUser))
            AddHandler btnReset.Click, Sub(s, e) ResetSelected()
            AddHandler btnToggle.Click, Sub(s, e) ToggleSelected()
        End Sub

        Public Overrides ReadOnly Property HelpTitle As String
            Get
                Return "Staff accounts"
            End Get
        End Property

        Public Overrides ReadOnly Property HelpText As String()
            Get
                Return {
                    "Add an account for each person at the front desk. LenSync makes a temporary password; give it to them, and they choose their own the first time they sign in.",
                    "Forgot a password, or locked after five wrong tries? Reset it: they get a new temporary password and the lock is lifted.",
                    "Add an email to each account and set up Settings → Email, and people can reset a forgotten password themselves with an emailed code.",
                    "When someone leaves, turn their account off. Their name stays on the bookings and in the Activity Log.",
                    "The studio always keeps at least one active Owner, and you can't turn off your own account."}
            End Get
        End Property

        Public Overrides Sub LoadData()
            Dim r As Result(Of List(Of AppUser)) = Nothing
            If Not TryRun(Sub() r = Svc.Staff.List(User), "Staff accounts couldn't load.") Then Return
            If Not r.Ok Then
                dgvStaff.EmptyText = r.Message
                Return
            End If
            Dim sel = TryCast(dgvStaff.SelectedItem, AppUser)
            dgvStaff.Rows.Clear()
            For Each u In r.Value
                Dim i = dgvStaff.Rows.Add(u.FullName & If(u.UserId = User.UserId, " (you)", ""), u.Username, If(String.IsNullOrEmpty(u.Email), "—", u.Email),
                                          RoleCodes.Display(u.Role), Svc.Staff.StatusText(u),
                                          If(u.LastLoginAt.HasValue, u.LastLoginAt.Value.ToString("MMM d, yyyy h:mm tt", _en), "Never"))
                dgvStaff.Rows(i).Tag = u
            Next
            If sel IsNot Nothing Then dgvStaff.SelectWhere(Function(o) DirectCast(o, AppUser).UserId = sel.UserId)
            UpdateButtons()
        End Sub

        Private Sub UpdateButtons()
            Dim u = TryCast(dgvStaff.SelectedItem, AppUser)
            Dim isMe = u IsNot Nothing AndAlso u.UserId = User.UserId
            btnEdit.Enabled = u IsNot Nothing
            btnReset.Enabled = u IsNot Nothing AndAlso Not isMe AndAlso u.IsActive
            btnToggle.Enabled = u IsNot Nothing AndAlso Not isMe
            btnToggle.Text = If(u IsNot Nothing AndAlso Not u.IsActive, "Turn on", "Turn off")
            btnToggle.Glyph = If(u IsNot Nothing AndAlso Not u.IsActive, Glyphs.Unlock, Glyphs.Lock)
            PerformLayout()
        End Sub

        Protected Overrides Sub ArrangeContent()
            If crdList Is Nothing Then Return
            Dim w = Math.Min(Theme.Dpi(940), ContentWidth)
            Dim pad = Theme.Dpi(Theme.Pad)
            Dim y = crdList.ContentTop
            dgvStaff.Bounds = New Rectangle(pad, y, w - pad * 2, Theme.Dpi(220))
            y += dgvStaff.Height + Theme.Dpi(16)
            Dim x = pad
            For Each b In {btnAdd, btnEdit, btnReset, btnToggle}
                b.Width = b.PreferredWidth()
                b.Location = New Point(x, y)
                x += b.Width + Theme.Dpi(8)
            Next
            crdList.Bounds = New Rectangle(0, 0, w, y + btnAdd.Height + pad)
        End Sub

        Private Sub OpenDrawer(u As AppUser)
            If _drawer IsNot Nothing AndAlso _drawer.IsOpen Then _drawer.CloseDrawer()
            _drawer = New StaffDrawer(Svc, User, u)
            AddHandler _drawer.Saved, Sub(id, issued, message)
                                          LoadData()
                                          dgvStaff.SelectWhere(Function(o) DirectCast(o, AppUser).UserId = id)
                                          If issued IsNot Nothing Then
                                              TempPasswordForm.ShowFor(FindForm(), issued, isReset:=False)
                                          Else
                                              Toast(message)
                                          End If
                                      End Sub
            Dim host As Control = Me
            While host.Parent IsNot Nothing AndAlso Not TypeOf host Is ModuleView
                host = host.Parent
            End While
            _drawer.OpenIn(host)
            _drawer.FocusFirst()
        End Sub

        Private Sub ResetSelected()
            Dim u = TryCast(dgvStaff.SelectedItem, AppUser)
            If u Is Nothing Then Return
            If Not LsDialog.Confirm(FindForm(), $"Reset {u.FullName}'s password?",
                                    "Their current password stops working right away. LenSync shows a temporary password to give them, and they choose a new one when they sign in.",
                                    "Reset password", "Cancel") Then Return
            Dim r As Result(Of TempPasswordIssued) = Nothing
            If Not TryRun(Sub() r = Svc.Staff.ResetPassword(User, u.UserId), "The password wasn't reset.") Then Return
            If Not r.Ok Then
                LsDialog.Warning(FindForm(), "Not reset", r.Message)
                Return
            End If
            LoadData()
            TempPasswordForm.ShowFor(FindForm(), r.Value, isReset:=True)
        End Sub

        Private Sub ToggleSelected()
            Dim u = TryCast(dgvStaff.SelectedItem, AppUser)
            If u Is Nothing Then Return
            If u.IsActive AndAlso Not LsDialog.Confirm(FindForm(), $"Turn off {u.FullName}'s account?",
                                                      "They won't be able to sign in. Their bookings and history stay, and you can turn the account back on later.",
                                                      "Turn off", "Keep it on") Then Return
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.Staff.SetActive(User, u.UserId, Not u.IsActive), "The account wasn't changed.") Then Return
            If Report(r) Then LoadData()
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing AndAlso _drawer IsNot Nothing Then _drawer.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

    ' ======================================================================== Email (v1.4)
    ''' <summary>
    ''' The Gmail account that sends "Forgot password?" codes (Owner only, v1.4). Kept on this PC only: the app
    ''' password is encrypted for this PC, like the database password.
    ''' </summary>
    Public NotInheritable Class EmailPage
        Inherits SettingsPage

        Public Const TwoStepUrl As String = "https://myaccount.google.com/signinoptions/twosv"
        Public Const AppPasswordsUrl As String = "https://myaccount.google.com/apppasswords"

        Private ReadOnly crdEmail As New LsCard With {.HasShadow = False, .Heading = "Email for password resets"}
        Private ReadOnly ntcState As New LsNotice()
        Private ReadOnly lblSteps As LsText = LsText.Para(
            "1.  Turn on 2-Step Verification for the studio's Gmail account." & vbCrLf &
            "2.  Create an app password named LenSync." & vbCrLf &
            "3.  Paste it below, send a test email, then save.")
        Private ReadOnly lnkTwoStep As New LsLink With {.Text = "Turn on 2-Step Verification", .Glyph = Glyphs.Lock}
        Private ReadOnly lnkAppPw As New LsLink With {.Text = "Create an app password", .Glyph = Glyphs.Key}
        Private ReadOnly txtSender As New LsInput With {.LabelText = "Gmail address", .Required = True, .MaxLength = 120, .Glyph = Glyphs.Mail, .Placeholder = "studio@gmail.com",
                                                       .HintText = "Codes come from this address."}
        Private ReadOnly txtName As New LsInput With {.LabelText = "Sender name", .MaxLength = 80, .Placeholder = "Your studio's name"}
        Private ReadOnly txtPassword As New LsInput With {.LabelText = "App password", .IsPassword = True, .MaxLength = 40, .Glyph = Glyphs.Key,
                                                         .HintText = "16 letters from Google. Spaces don't matter."}
        Private ReadOnly btnSave As New LsButton With {.Text = "Save", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Save}
        Private ReadOnly btnTest As New LsButton With {.Text = "Send test email", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Send}
        Private ReadOnly btnOff As New LsButton With {.Text = "Turn off", .Kind = LsButtonKind.Ghost}
        Private _setup As EmailSetup

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            crdEmail.Controls.AddRange(New Control() {ntcState, lblSteps, lnkTwoStep, lnkAppPw, txtSender, txtName, txtPassword, btnSave, btnTest, btnOff})
            Controls.Add(crdEmail)
            AddHandler ntcState.SizeChanged, Sub(s, e) PerformLayout()
            AddHandler lnkTwoStep.Click, Sub(s, e) OpenLink(TwoStepUrl)
            AddHandler lnkAppPw.Click, Sub(s, e) OpenLink(AppPasswordsUrl)
            AddHandler btnSave.Click, Sub(s, e) SaveClicked()
            AddHandler btnTest.Click, Sub(s, e) TestClicked()
            AddHandler btnOff.Click, Sub(s, e) OffClicked()
        End Sub

        Public Overrides ReadOnly Property HelpTitle As String
            Get
                Return "Email for password resets"
            End Get
        End Property

        Public Overrides ReadOnly Property HelpText As String()
            Get
                Return {
                    "When this is set up, Forgot password? on the sign-in screen emails a 6-digit code to the account's address. The code works once, for 10 minutes.",
                    "Use a Gmail account the studio controls. Google needs 2-Step Verification on before it offers app passwords. Never use the account's normal password here.",
                    "These settings stay on this PC; the app password is encrypted for it. Set them up on each PC where people sign in.",
                    "Each person needs an email on their account: the Owner adds it in Settings → Staff, or they add their own in My account."}
            End Get
        End Property

        Public Overrides Sub LoadData()
            Dim r As Result(Of EmailSetup) = Nothing
            If Not TryRun(Sub() r = Svc.Email.Load(User), "Email settings couldn't load.") Then Return
            If Not r.Ok Then
                ntcState.ShowMessage(LsNoticeKind.Warning, "Owner only", r.Message)
                Return
            End If
            _setup = r.Value
            txtSender.Text = _setup.SenderAddress
            txtName.Text = If(_setup.SenderName.Length > 0, _setup.SenderName, Svc.StudioName())
            txtPassword.Text = String.Empty
            txtPassword.Placeholder = If(_setup.HasPassword, "Saved · leave blank to keep it", "Paste the 16-letter app password")
            ShowState()
        End Sub

        Private Sub ShowState()
            Dim isOn = _setup IsNot Nothing AndAlso _setup.HasPassword AndAlso _setup.SenderAddress.Length > 0
            If isOn Then
                ntcState.ShowMessage(LsNoticeKind.Success, "Reset codes are emailed from " & _setup.SenderAddress & ".",
                                     "Forgot password? on this PC sends a code to the person's email address.")
            Else
                ntcState.ShowMessage(LsNoticeKind.Info, "Not set up on this PC yet.",
                                     "Until it is, Forgot password? tells people to ask the Owner for a temporary password.")
            End If
            btnOff.Enabled = isOn
            PerformLayout()
        End Sub

        Protected Overrides Sub ArrangeContent()
            If crdEmail Is Nothing Then Return
            Dim w = Math.Min(Theme.Dpi(700), ContentWidth)
            Dim pad = Theme.Dpi(Theme.Pad)
            Dim inner = w - pad * 2
            Dim y = crdEmail.ContentTop
            ntcState.Width = inner
            ntcState.Location = New Point(pad, y)
            y += ntcState.Height + Theme.Dpi(14)
            lblSteps.Bounds = New Rectangle(pad, y, inner, lblSteps.Height)
            lblSteps.Height = lblSteps.NeededHeight()
            y += lblSteps.Height + Theme.Dpi(6)
            lnkTwoStep.Location = New Point(pad, y)
            lnkAppPw.Location = New Point(lnkTwoStep.Right + Theme.Dpi(24), y)
            y += lnkTwoStep.Height + Theme.Dpi(16)
            Dim half = (inner - Theme.Dpi(16)) \ 2
            txtSender.Bounds = New Rectangle(pad, y, half, txtSender.Height)
            txtName.Bounds = New Rectangle(pad + half + Theme.Dpi(16), y, inner - half - Theme.Dpi(16), txtName.Height)
            y = txtSender.Bottom + Theme.Dpi(4)
            txtPassword.Bounds = New Rectangle(pad, y, half, txtPassword.Height)
            y = txtPassword.Bottom + Theme.Dpi(12)
            Dim x = pad
            For Each b In {btnSave, btnTest, btnOff}
                b.Width = b.PreferredWidth()
                b.Location = New Point(x, y)
                x += b.Width + Theme.Dpi(8)
            Next
            crdEmail.Bounds = New Rectangle(0, 0, w, y + btnSave.Height + pad)
        End Sub

        Private Sub OpenLink(url As String)
            Try
                Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
            Catch ex As Exception
                AppLog.Error("A browser link couldn't be opened.", ex)
                LsDialog.Info(FindForm(), "Open this page in your browser", url)
            End Try
        End Sub

        Private Function ShowFieldError(r As Result) As Boolean
            Dim target = If(r.Field = "sender", txtSender, If(r.Field = "password", txtPassword, Nothing))
            If target Is Nothing Then Return False
            target.SetError(r.Message)
            target.Focus()
            Return True
        End Function

        Private Sub SaveClicked()
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.Email.Save(User, txtSender.Text, txtName.Text, txtPassword.Text), "The email settings weren't saved.") Then Return
            If Not r.Ok Then
                If Not ShowFieldError(r) Then LsDialog.Warning(FindForm(), "Not saved", r.Message)
                Return
            End If
            Toast(r.Message)
            LoadData()
        End Sub

        Private Async Sub TestClicked()
            If btnTest.IsBusy Then Return
            Dim sender = txtSender.Text, name = txtName.Text, pw = txtPassword.Text
            btnTest.SetBusy(True, "Sending…")
            btnSave.Enabled = False
            Dim r As Result = Nothing
            Try
                r = Await Task.Run(Function() Svc.Email.SendTest(User, sender, name, pw, Nothing))
            Catch ex As Exception
                AppLog.Error("The test email failed.", ex)
                r = Result.Fail("The test email couldn't be sent.")
            End Try
            If IsDisposed Then Return
            btnTest.SetBusy(False)
            btnSave.Enabled = True
            If r.Ok Then
                LsDialog.Success(FindForm(), "Test email sent.", r.Message & If(txtPassword.Text.Length > 0, " Choose Save to keep these settings.", ""))
            ElseIf Not ShowFieldError(r) Then
                LsDialog.Error(FindForm(), "The test email wasn't sent.", r.Message)
            End If
        End Sub

        Private Sub OffClicked()
            If Not LsDialog.Confirm(FindForm(), "Turn off emailed reset codes on this PC?",
                                    "The saved app password is removed from this PC. Forgot password? will tell people to ask the Owner again.",
                                    "Turn off", "Keep it on") Then Return
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.Email.Clear(User), "The email settings weren't changed.") Then Return
            If Report(r) Then LoadData()
        End Sub

    End Class

    ' ======================================================================== Backup and restore
    ''' <summary>
    ''' Backup and restore (Owner only, PLAN.md §6.7). Uses XAMPP's mysqldump / mysql, so it works on the PC that
    ''' runs the database. Timestamped .sql files; restore checks the file, saves today's data first, then signs
    ''' everyone out. A reminder shows after 7 days without a backup.
    ''' </summary>
    Public NotInheritable Class BackupPage
        Inherits SettingsPage

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly crdStatus As New LsCard With {.HasShadow = False, .Heading = "Backups"}
        Private ReadOnly ntcState As New LsNotice()
        Private ReadOnly btnBackup As New LsButton With {.Text = "Back up now", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Save}
        Private ReadOnly btnFolder As New LsButton With {.Text = "Choose backup folder…", .Kind = LsButtonKind.Secondary}
        Private ReadOnly btnTools As New LsButton With {.Text = "Choose XAMPP folder…", .Kind = LsButtonKind.Secondary}
        Private ReadOnly btnOpen As New LsButton With {.Text = "Open folder", .Kind = LsButtonKind.Ghost}
        Private ReadOnly crdFiles As New LsCard With {.HasShadow = False, .Heading = "Restore"}
        Private ReadOnly dgvFiles As New LsGrid With {.EmptyText = "No backups in this folder yet."}
        Private ReadOnly btnRestore As New LsButton With {.Text = "Restore selected…", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Refresh}
        Private ReadOnly btnRestoreFile As New LsButton With {.Text = "Restore from another file…", .Kind = LsButtonKind.Ghost}
        Private _status As BackupStatus
        Private _busy As Boolean
        Private _noticeShown As Boolean   ' Visible reads False while the page is hidden

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            dgvFiles.AddColumn("file", "File", 56)
            dgvFiles.AddColumn("size", "Size", 14, alignRight:=True)
            dgvFiles.AddColumn("made", "Made", 30)
            crdStatus.Controls.AddRange(New Control() {ntcState, btnBackup, btnFolder, btnTools, btnOpen})
            crdFiles.Controls.AddRange(New Control() {dgvFiles, btnRestore, btnRestoreFile})
            Controls.AddRange(New Control() {crdStatus, crdFiles})
            AddHandler crdStatus.Paint, AddressOf PaintStatus
            AddHandler ntcState.SizeChanged, Sub(s, e) PerformLayout()
            AddHandler dgvFiles.SelectionChanged, Sub(s, e) btnRestore.Enabled = dgvFiles.SelectedItem IsNot Nothing AndAlso Not _busy
            AddHandler btnBackup.Click, Sub(s, e) BackupNow()
            AddHandler btnFolder.Click, Sub(s, e) ChooseFolder(tools:=False)
            AddHandler btnTools.Click, Sub(s, e) ChooseFolder(tools:=True)
            AddHandler btnOpen.Click, Sub(s, e) OpenFolder()
            AddHandler btnRestore.Click, Sub(s, e)
                                             Dim f = TryCast(dgvFiles.SelectedItem, BackupFile)
                                             If f IsNot Nothing Then RestoreFrom(f.FilePath)
                                         End Sub
            AddHandler btnRestoreFile.Click, Sub(s, e) RestoreFromPickedFile()
        End Sub

        Public Overrides ReadOnly Property HelpTitle As String
            Get
                Return "Backup and restore"
            End Get
        End Property

        Public Overrides ReadOnly Property HelpText As String()
            Get
                Return {
                    "Back up at least once a week. LenSync reminds the Owner after 7 days without one.",
                    "Backups use XAMPP's own tools, so make them on the PC that runs XAMPP. Copy the backup folder to a USB drive or cloud folder now and then.",
                    "Restoring replaces every appointment, client, account and setting with the backup's. LenSync saves today's data first, so a restore can be undone, then everyone signs in again."}
            End Get
        End Property

        Public Overrides Sub LoadData()
            Dim r As Result(Of BackupStatus) = Nothing
            If Not TryRun(Sub() r = Svc.Backup.GetStatus(User), "Backup details couldn't load.") Then Return
            If Not r.Ok Then
                ntcState.ShowMessage(LsNoticeKind.Warning, "Owner only", r.Message)
                _noticeShown = True
                Return
            End If
            _status = r.Value
            _noticeShown = Not _status.ToolsFound OrElse _status.IsDue
            If Not _status.ToolsFound Then
                ntcState.ShowMessage(LsNoticeKind.Error, "XAMPP's backup tools weren't found on this PC.",
                                     $"Looked in {_status.ToolsFolder}. Back up from the PC that runs XAMPP, or choose its mysql\bin folder.")
            ElseIf _status.IsDue Then
                ntcState.ShowMessage(LsNoticeKind.Warning, If(_status.LastBackupAt.HasValue, $"No backup for {CInt(Math.Floor((Clock.Now - _status.LastBackupAt.Value).TotalDays))} days.", "No backup yet."),
                                     "Back up now, then copy the file somewhere safe.")
            Else
                ntcState.HideMessage()
            End If
            dgvFiles.Rows.Clear()
            For Each f In _status.Files
                Dim i = dgvFiles.Rows.Add(f.FileName, BackupService.SizeText(f.SizeBytes), f.CreatedAt.ToString("MMM d, yyyy h:mm tt", _en))
                dgvFiles.Rows(i).Tag = f
            Next
            SetBusy(_busy)
            crdStatus.Invalidate()
            PerformLayout()
        End Sub

        Private Sub SetBusy(busy As Boolean)
            _busy = busy
            Dim ready = _status IsNot Nothing AndAlso _status.ToolsFound AndAlso Not busy
            btnBackup.Enabled = ready
            btnRestore.Enabled = ready AndAlso dgvFiles.SelectedItem IsNot Nothing
            btnRestoreFile.Enabled = ready
            btnFolder.Enabled = Not busy
            btnTools.Enabled = Not busy
        End Sub

        Private Function InfoTop() As Integer
            Dim y = crdStatus.ContentTop
            If _noticeShown Then y += ntcState.Height + Theme.Dpi(14)
            Return y
        End Function

        Protected Overrides Sub ArrangeContent()
            If crdStatus Is Nothing Then Return
            Dim w = Math.Min(Theme.Dpi(820), ContentWidth)
            Dim pad = Theme.Dpi(Theme.Pad)
            ntcState.Width = w - pad * 2
            ntcState.Location = New Point(pad, crdStatus.ContentTop)
            Dim y = InfoTop() + Theme.Dpi(26) * 3 + Theme.Dpi(16)
            Dim x = pad
            For Each b In {btnBackup, btnFolder, btnTools, btnOpen}
                b.Width = b.PreferredWidth()
                b.Location = New Point(x, y)
                x += b.Width + Theme.Dpi(8)
            Next
            crdStatus.Bounds = New Rectangle(0, 0, w, y + btnBackup.Height + pad)
            Dim y2 = crdFiles.ContentTop
            dgvFiles.Bounds = New Rectangle(pad, y2, w - pad * 2, Theme.Dpi(200))
            y2 += dgvFiles.Height + Theme.Dpi(16)
            btnRestore.Width = btnRestore.PreferredWidth()
            btnRestore.Location = New Point(pad, y2)
            btnRestoreFile.Width = btnRestoreFile.PreferredWidth()
            btnRestoreFile.Location = New Point(btnRestore.Right + Theme.Dpi(8), y2)
            crdFiles.Bounds = New Rectangle(0, crdStatus.Bottom + Theme.Dpi(16), w, y2 + btnRestore.Height + pad)
        End Sub

        Private Sub PaintStatus(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Dim pad = Theme.Dpi(Theme.Pad)
            Dim y = InfoTop()
            Dim last = If(_status Is Nothing OrElse Not _status.LastBackupAt.HasValue, "Never",
                          _status.LastBackupAt.Value.ToString("ddd, MMM d, yyyy · h:mm tt", _en))
            Dim rows = {("Last backup", last),
                        ("Saved to", If(_status Is Nothing, "…", _status.BackupFolder)),
                        ("XAMPP tools", If(_status Is Nothing, "…", _status.ToolsFolder & If(_status.ToolsFound, "", " (not found)")))}
            For Each kv In rows
                Gfx.Text(g, kv.Item1, Theme.Small, Theme.Slate, New Rectangle(pad, y, Theme.Dpi(110), Theme.Dpi(22)))
                Gfx.Text(g, kv.Item2, Theme.Label, Theme.Ink, New Rectangle(pad + Theme.Dpi(116), y, crdStatus.Width - pad * 2 - Theme.Dpi(116), Theme.Dpi(22)), TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.PathEllipsis)
                y += Theme.Dpi(26)
            Next
        End Sub

        ' ---------------------------------------------------------------- actions
        Private Async Sub BackupNow()
            If _busy Then Return
            SetBusy(True)
            btnBackup.SetBusy(True, "Backing up…")
            Dim r As Result(Of BackupFile) = Nothing
            Try
                r = Await Task.Run(Function() Svc.Backup.BackupNow(User))
            Catch ex As Exception
                AppLog.Error("Backup failed.", ex)
                r = Result(Of BackupFile).Fail("LenSync couldn't reach the database.")
            Finally
                If Not IsDisposed Then btnBackup.SetBusy(False)
            End Try
            If IsDisposed Then Return
            SetBusy(False)
            If r.Ok Then
                LsDialog.Success(FindForm(), "Backup made.", $"Saved as {r.Value.FileName} ({BackupService.SizeText(r.Value.SizeBytes)}). Copy it to a USB drive or cloud folder now and then.")
            Else
                LsDialog.Error(FindForm(), "The backup didn't finish.", r.Message)
            End If
            LoadData()
        End Sub

        Private Sub ChooseFolder(tools As Boolean)
            Using dlg As New FolderBrowserDialog With {
                .Description = If(tools, "Choose XAMPP's mysql\bin folder (it has mysqldump.exe and mysql.exe).", "Choose where LenSync saves backup files."),
                .ShowNewFolderButton = Not tools}
                If _status IsNot Nothing Then dlg.SelectedPath = If(tools, _status.ToolsFolder, _status.BackupFolder)
                If dlg.ShowDialog(FindForm()) <> DialogResult.OK Then Return
                Dim s = Svc.Backup.LoadSettings()
                If tools Then s.ToolsFolder = dlg.SelectedPath Else s.BackupFolder = dlg.SelectedPath
                Dim r As Result = Nothing
                If Not TryRun(Sub() r = Svc.Backup.SaveSettings(User, s), "The folder wasn't saved.") Then Return
                If Report(r) Then LoadData()
            End Using
        End Sub

        Private Sub OpenFolder()
            If _status Is Nothing Then Return
            Try
                Directory.CreateDirectory(_status.BackupFolder)
                Process.Start(New ProcessStartInfo(_status.BackupFolder) With {.UseShellExecute = True})
            Catch ex As Exception
                AppLog.Error("The backup folder couldn't be opened.", ex)
                LsDialog.Warning(FindForm(), "The folder couldn't be opened.", _status.BackupFolder)
            End Try
        End Sub

        Private Sub RestoreFromPickedFile()
            Using dlg As New OpenFileDialog With {.Title = "Choose a LenSync backup", .Filter = "LenSync backup (*.sql)|*.sql", .CheckFileExists = True}
                If _status IsNot Nothing AndAlso Directory.Exists(_status.BackupFolder) Then dlg.InitialDirectory = _status.BackupFolder
                If dlg.ShowDialog(FindForm()) = DialogResult.OK Then RestoreFrom(dlg.FileName)
            End Using
        End Sub

        Private Async Sub RestoreFrom(filePath As String)
            If _busy Then Return
            Dim check = BackupService.CheckDumpFile(filePath)
            If Not check.Ok Then
                LsDialog.Warning(FindForm(), "That file can't be restored.", check.Message)
                Return
            End If
            Dim made = File.GetLastWriteTime(filePath)
            If Not LsDialog.Confirm(FindForm(), $"Replace all LenSync data with the backup from {made.ToString("MMM d, yyyy h:mm tt", _en)}?",
                                    "Appointments, clients, accounts and settings will be exactly as they were in that file; anything entered since is replaced. " &
                                    "LenSync saves today's data first. Ask everyone on other PCs to stop using LenSync now. You'll be signed out afterwards.",
                                    "Restore and sign out", "Keep current data") Then Return
            SetBusy(True)
            btnRestore.SetBusy(True, "Restoring…")
            Dim r As Result = Nothing
            Try
                r = Await Task.Run(Function() Svc.Backup.Restore(User, filePath))
            Catch ex As Exception
                AppLog.Error("Restore failed.", ex)
                r = Result.Fail("LenSync couldn't reach the database. Nothing was restored.")
            Finally
                If Not IsDisposed Then btnRestore.SetBusy(False)
            End Try
            If IsDisposed Then Return
            SetBusy(False)
            If Not r.Ok Then
                LsDialog.Error(FindForm(), "The restore didn't finish.", r.Message)
                LoadData()
                Return
            End If
            LsDialog.Info(FindForm(), "Restore finished.", r.Message & " Sign in again to continue.")
            Dim shell = TryCast(FindForm(), ShellForm)
            If shell IsNot Nothing Then shell.SignOutQuietly()
        End Sub

    End Class

End Namespace
