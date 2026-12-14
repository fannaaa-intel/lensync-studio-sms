Option Strict On
Option Explicit On
Option Infer On

Imports System.IO
Imports System.Text.RegularExpressions
Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>Sprint 5 staff accounts (PLAN.md §4, §6.1) and the idle-lock unlock.</summary>
<TestClass>
Public Class StaffServiceTests

    Private _users As FakeUserRepository
    Private _svc As StaffService
    Private _owner As SessionUser

    <TestInitialize>
    Public Sub Setup()
        _users = New FakeUserRepository()
        Dim o = _users.Add("owner", "lensync26", UserRole.Owner)
        _users.Add("desk", "frontdesk1")
        _owner = SessionUser.FromUser(o)
        _svc = New StaffService(_users, New FixedClock(New DateTime(2026, 12, 2, 9, 0, 0)))
    End Sub

    <TestMethod>
    Public Sub TempPasswords_MeetThePasswordRule_AndAreRandom()
        Dim seen As New HashSet(Of String)
        For i = 1 To 200
            Dim p = StaffService.GenerateTempPassword()
            Assert.IsNull(Validators.CheckPassword(p), p)
            Assert.IsTrue(Regex.IsMatch(p, "^[a-hjkmnp-z]{4}-[2-9]{4}$"), p)
            seen.Add(p)
        Next
        Assert.IsTrue(seen.Count > 190, "Passwords repeat too often")
    End Sub

    <TestMethod>
    Public Sub Owner_CreatesStaff_WithATemporaryPasswordToChange()
        Dim r = _svc.Create(_owner, New StaffInput With {.FullName = "  Mika Santos ", .Username = "Mika.S", .Role = UserRole.Staff})
        Assert.IsTrue(r.Ok, r.Message)
        Dim u = _users.FindById(r.Value.UserId)
        Assert.AreEqual("mika.s", u.Username)
        Assert.AreEqual("Mika Santos", u.FullName)
        Assert.IsTrue(u.MustChangePassword)
        Assert.IsTrue(PasswordHasher.Verify(r.Value.TempPassword, u.PasswordHash))
        Assert.IsFalse(u.PasswordHash.Contains(r.Value.TempPassword))
        Assert.AreEqual(AuditActions.StaffCreated, _users.Audits.Last().Action)
        Assert.IsFalse(_users.Audits.Last().Details.Contains(r.Value.TempPassword), "The audit never holds a password")
    End Sub

    <TestMethod>
    Public Sub Staff_CannotManageAccounts()
        Dim staff = SessionUser.FromUser(_users.FindByUsername("desk"))
        Assert.IsFalse(_svc.List(staff).Ok)
        Dim r = _svc.Create(staff, New StaffInput With {.FullName = "X", .Username = "xyz"})
        Assert.IsFalse(r.Ok)
        StringAssert.Contains(r.Message, "Only the Owner")
        Assert.IsFalse(_svc.ResetPassword(staff, 1).Ok)
        Assert.IsFalse(_svc.SetActive(staff, 1, False).Ok)
    End Sub

    <TestMethod>
    Public Sub Usernames_MustBeValidAndUnused()
        Assert.AreEqual("username", _svc.Create(_owner, New StaffInput With {.FullName = "A", .Username = "DESK"}).Field)
        Assert.AreEqual("username", _svc.Create(_owner, New StaffInput With {.FullName = "A", .Username = "a b"}).Field)
        Assert.AreEqual("fullName", _svc.Create(_owner, New StaffInput With {.FullName = " ", .Username = "abc"}).Field)
    End Sub

    <TestMethod>
    Public Sub TheLastActiveOwner_CantBeTurnedOffOrDemoted_AndNobodyTurnsThemselvesOff()
        Assert.IsFalse(_svc.SetActive(_owner, _owner.UserId, False).Ok)
        Dim r = _svc.Update(_owner, New StaffInput With {.UserId = _owner.UserId, .FullName = "Owner", .Role = UserRole.Staff})
        Assert.IsFalse(r.Ok)
        ' A second Owner can turn the first one off.
        Dim second = _svc.Create(_owner, New StaffInput With {.FullName = "Co Owner", .Username = "coowner", .Role = UserRole.Owner}).Value
        Dim coSession = SessionUser.FromUser(_users.FindById(second.UserId))
        Assert.IsTrue(_svc.SetActive(coSession, _owner.UserId, False).Ok)
        Assert.IsFalse(_svc.SetActive(coSession, second.UserId, False).Ok, "now the last active Owner")
    End Sub

    <TestMethod>
    Public Sub TurningOff_AndBackOn_KeepsTheAccount()
        Dim desk = _users.FindByUsername("desk")
        Assert.IsTrue(_svc.SetActive(_owner, desk.UserId, False).Ok)
        Assert.IsFalse(desk.IsActive)
        Assert.AreEqual(AuditActions.StaffDeactivated, _users.Audits.Last().Action)
        Assert.IsTrue(_svc.SetActive(_owner, desk.UserId, True).Ok)
        Assert.IsTrue(desk.IsActive)
        Assert.AreEqual(2, _users.Users.Count, "nothing is deleted")
    End Sub

    <TestMethod>
    Public Sub Reset_GivesANewTemporaryPassword_AndUnlocks()
        Dim desk = _users.FindByUsername("desk")
        desk.FailedAttempts = 5
        desk.LockedUntil = New DateTime(2026, 12, 2, 9, 5, 0)
        Assert.AreEqual("Locked", _svc.StatusText(desk))
        Dim r = _svc.ResetPassword(_owner, desk.UserId)
        Assert.IsTrue(r.Ok, r.Message)
        Assert.IsTrue(desk.MustChangePassword)
        Assert.AreEqual(0, desk.FailedAttempts)
        Assert.IsNull(desk.LockedUntil)
        Assert.IsTrue(PasswordHasher.Verify(r.Value.TempPassword, desk.PasswordHash))
        Assert.IsFalse(PasswordHasher.Verify("frontdesk1", desk.PasswordHash))
        Assert.AreEqual("Temporary password", _svc.StatusText(desk))
        Assert.IsFalse(_svc.ResetPassword(_owner, _owner.UserId).Ok, "own password goes through My account")
    End Sub

    <TestMethod>
    Public Sub Update_RenamesAndChangesRole_WithAnAuditRow()
        Dim desk = _users.FindByUsername("desk")
        Dim r = _svc.Update(_owner, New StaffInput With {.UserId = desk.UserId, .FullName = "Desk Two", .Role = UserRole.Owner})
        Assert.IsTrue(r.Ok, r.Message)
        Assert.AreEqual("Desk Two", desk.FullName)
        Assert.AreEqual(UserRole.Owner, desk.Role)
        StringAssert.Contains(_users.Audits.Last().Details, "role Staff → Owner")
    End Sub

    <TestMethod>
    Public Sub Unlock_ChecksTheSignedInUsersPassword()
        Dim audit As New FakeAudit()
        Dim auth As New AuthService(_users, audit)
        Assert.IsFalse(auth.Unlock(_owner, "wrong-pass1").Ok)
        Assert.IsTrue(auth.Unlock(_owner, "lensync26").Ok)
        Assert.AreEqual(1, audit.CountOf(AuditActions.ScreenUnlocked))
        _users.FindById(_owner.UserId).IsActive = False
        Assert.IsFalse(auth.Unlock(_owner, "lensync26").Ok, "a turned-off account can't unlock")
    End Sub

    <TestMethod>
    Public Sub ConfirmOwner_NeedsTheOwnersOwnPassword()
        Dim auth As New AuthService(_users, New FakeAudit())
        Assert.IsTrue(auth.ConfirmOwner(_owner, "lensync26").Ok)
        Assert.IsFalse(auth.ConfirmOwner(_owner, "wrong-pass1").Ok)
        Assert.IsFalse(auth.ConfirmOwner(_owner, "").Ok)
        Dim desk = SessionUser.FromUser(_users.FindByUsername("desk"))
        Assert.IsFalse(auth.ConfirmOwner(desk, "frontdesk1").Ok, "Staff are refused even with their right password.")
    End Sub

End Class

''' <summary>The six reports (PLAN.md §6.6), built from fake rows.</summary>
<TestClass>
Public Class ReportServiceTests

    Private Shared ReadOnly Day As New DateTime(2026, 12, 5)   ' a Saturday

    Private Shared Function A(id As Integer, h As Integer, m As Integer, minutes As Integer, s As AppointmentStatus,
                              Optional pkg As String = "Family / Barkada", Optional client As String = "Rhea Agustin",
                              Optional d As DateTime? = Nothing, Optional reason As String = Nothing) As ReportAppointment
        Dim start = If(d, Day).Date.AddHours(h).AddMinutes(m)
        Return New ReportAppointment With {.AppointmentId = id, .RefCode = $"LS-2612-{id:D4}", .ClientId = id, .ClientName = client, .MobileNo = "09175550140",
            .PackageName = pkg, .PaxCount = 2, .StartAt = start, .EndAt = start.AddMinutes(minutes), .Status = s, .CancelReason = reason}
    End Function

    <TestMethod>
    Public Sub DailySchedule_ListsTheDaysSessionsByTime_WithAddonsAndNotes()
        Dim appts = {A(2, 14, 0, 30, AppointmentStatus.Pending), A(1, 9, 0, 15, AppointmentStatus.Completed, "Birthday Treat"),
                     A(3, 11, 0, 30, AppointmentStatus.Cancelled), A(4, 12, 0, 30, AppointmentStatus.Rescheduled)}
        appts(0).Notes = "Bring the dog"
        Dim lines = {New ReportAddonLine With {.AppointmentId = 2, .AddonName = "Additional pet", .Qty = 1}}
        Dim snap As New ScheduleSnapshot()
        snap.Hours.AddRange(BusinessHour.Defaults())
        Dim d = ReportService.BuildDailySchedule(Day, appts, lines, snap)
        Dim rows = d.DataSets("Rows").Cast(Of ScheduleRow)().ToList()
        CollectionAssert.AreEqual({"LS-2612-0001", "LS-2612-0002"}, rows.Select(Function(r) r.RefCode).ToArray())
        StringAssert.Contains(rows(1).PackageText, "+ Additional pet × 1")
        StringAssert.Contains(rows(1).PackageText, "Note: Bring the dog")
        StringAssert.Contains(rows(0).ClientText, "0917 555 0140")
        StringAssert.Contains(d.SummaryText, "2 sessions")
        StringAssert.Contains(d.SummaryText, "1 pending")
        StringAssert.Contains(d.SummaryText, "1 cancelled (not listed)")
        StringAssert.Contains(d.SummaryText, "Open 9:00 AM – 7:00 PM")
        Assert.AreEqual("Daily Schedule 2026-12-05", d.FileStem)
    End Sub

    <TestMethod>
    Public Sub Summary_FiltersByStatus_AndTotalsEachStatus()
        Dim appts = {A(1, 9, 0, 30, AppointmentStatus.Completed), A(2, 10, 0, 30, AppointmentStatus.Completed),
                     A(3, 11, 0, 30, AppointmentStatus.Cancelled), A(4, 12, 0, 30, AppointmentStatus.Pending)}
        Dim all = ReportService.BuildSummary(Day, Day.AddDays(6), Nothing, appts)
        Dim totals = all.DataSets("Totals").Cast(Of CountRow)().ToList()
        CollectionAssert.AreEqual({"Pending", "Completed", "Cancelled"}, totals.Select(Function(t) t.Label).ToArray())
        Assert.AreEqual(4, all.RowCount("Rows"))
        Dim done = ReportService.BuildSummary(Day, Day, {AppointmentStatus.Completed}, appts)
        Assert.AreEqual(2, done.RowCount("Rows"))
        StringAssert.Contains(done.Subtitle, "Completed")
    End Sub

    <TestMethod>
    Public Sub Demand_CountsPackagesAddonsDaysAndHours_LeavingOutCancelled()
        Dim sun = Day.AddDays(1)
        Dim appts = {A(1, 9, 0, 30, AppointmentStatus.Completed), A(2, 9, 30, 30, AppointmentStatus.Pending),
                     A(3, 14, 0, 15, AppointmentStatus.Pending, "Birthday Treat", d:=sun), A(4, 15, 0, 30, AppointmentStatus.Cancelled)}
        Dim lines = {New ReportAddonLine With {.AppointmentId = 1, .AddonName = "Additional pax", .Qty = 2},
                     New ReportAddonLine With {.AppointmentId = 2, .AddonName = "Additional pax", .Qty = 1},
                     New ReportAddonLine With {.AppointmentId = 4, .AddonName = "Additional pet", .Qty = 1}}
        Dim d = ReportService.BuildDemand(Day, sun, appts, lines)
        Dim pk = d.DataSets("Packages").Cast(Of CountRow)().ToList()
        Assert.AreEqual("Family / Barkada", pk(0).Label)
        Assert.AreEqual(2, pk(0).Count)
        Assert.AreEqual("1 h", pk(0).ExtraText)
        Dim ad = d.DataSets("Addons").Cast(Of CountRow)().ToList()
        Assert.AreEqual(1, ad.Count, "the cancelled booking's add-on isn't demand")
        Assert.AreEqual(2, ad(0).Count)
        Assert.AreEqual("3", ad(0).ExtraText)
        Dim days = d.DataSets("Days").Cast(Of CountRow)().ToList()
        Assert.AreEqual(7, days.Count)
        Assert.AreEqual("Monday", days(0).Label)
        Assert.AreEqual(2, days(5).Count)   ' Saturday
        Dim hours = d.DataSets("Hours").Cast(Of CountRow)().ToList()
        Assert.AreEqual("9 AM – 10 AM", hours(0).Label)
        Assert.AreEqual(2, hours(0).Count)
        StringAssert.Contains(d.SummaryText, "Busiest day: Saturday (2)")
    End Sub

    <TestMethod>
    Public Sub Cancellations_GroupReasons_AndShowACountNotARate()
        Dim appts = {A(1, 9, 0, 30, AppointmentStatus.Cancelled, reason:="Did not arrive"), A(2, 10, 0, 30, AppointmentStatus.Cancelled, reason:="did not arrive "),
                     A(3, 11, 0, 30, AppointmentStatus.Cancelled, reason:="Client asked to cancel"), A(4, 12, 0, 30, AppointmentStatus.Completed),
                     A(5, 13, 0, 30, AppointmentStatus.Rescheduled)}
        appts(0).CancelledAt = Day.AddHours(10)
        appts(0).CancelledBy = "Front Desk"
        Dim d = ReportService.BuildCancellations(Day, Day, appts)
        Dim reasons = d.DataSets("Reasons").Cast(Of CountRow)().ToList()
        Assert.AreEqual(2, reasons.Count)
        Assert.AreEqual(2, reasons(0).Count)
        Assert.AreEqual("3 Cancelled", d.SummaryText)
        Assert.IsFalse(d.SummaryText.Contains("%"))
        StringAssert.Contains(d.DataSets("Rows").Cast(Of CancellationRow)().First().CancelledText, "by Front Desk")
    End Sub

    <TestMethod>
    Public Sub Directory_AllClients_OrOneClientWithHistory()
        Dim clients = {New ReportClient With {.ClientId = 1, .FullName = "Rhea Agustin", .MobileNo = "09175550140", .Booked = 3, .Completed = 2, .Cancelled = 1, .LastVisit = Day},
                       New ReportClient With {.ClientId = 2, .FullName = "Old Client", .MobileNo = "09175550141", .IsArchived = True}}
        Dim all = ReportService.BuildDirectory(clients, New ReportAppointment() {}, False, True)
        Assert.AreEqual("0", all.ExtraParameters("ShowHistory"))
        Assert.AreEqual("Old Client (archived)", all.DataSets("Rows").Cast(Of DirectoryRow)().Last().ClientName)
        StringAssert.Contains(all.SummaryText, "2 clients")
        Dim one = ReportService.BuildDirectory({clients(0)}, {A(1, 9, 0, 30, AppointmentStatus.Completed), A(2, 9, 0, 30, AppointmentStatus.Cancelled, d:=Day.AddDays(3), reason:="Sick")}, True, False)
        Assert.AreEqual("1", one.ExtraParameters("ShowHistory"))
        Dim hist = one.DataSets("History").Cast(Of HistoryRow)().ToList()
        Assert.AreEqual("Cancelled: Sick", hist(0).NoteText, "newest first")
        StringAssert.Contains(one.SummaryText, "Last visit Dec 5, 2026")
    End Sub

    <TestMethod>
    Public Sub ActivityLog_IsOwnerOnly_InTheService()
        Dim svc As New ReportService(New FakeReportRepository(), New FakeStudioSettingsRepository(), New FixedClock(Day))
        Dim req As New ReportRequest With {.Kind = ReportKind.ActivityLog, .FromDate = Day, .ToDate = Day}
        Assert.IsFalse(svc.Build(Sessions.Staff, req).Ok)
        Assert.IsTrue(svc.Build(Sessions.Owner, req).Ok)
        Assert.IsFalse(ReportService.Available(Sessions.Staff).Contains(ReportKind.ActivityLog))
        Assert.AreEqual(6, ReportService.Available(Sessions.Owner).Count)
    End Sub

    <TestMethod>
    Public Sub ActivityLog_UsesPlainWords()
        Dim rows = {New ReportActivity With {.CreatedAt = Day.AddHours(9), .UserName = Nothing, .Action = AuditActions.LoginFailed, .Entity = "users", .Details = "Unknown username 'x'."},
                    New ReportActivity With {.CreatedAt = Day.AddHours(10), .UserName = "Front Desk", .Action = "APPOINTMENT_CHECKED_IN", .Entity = "appointments", .EntityId = 7}}   ' a pre-v1.7 log row
        Dim d = ReportService.BuildActivity(Day, Day, rows, False)
        Dim r = d.DataSets("Rows").Cast(Of ActivityRow)().ToList()
        Assert.AreEqual("Sign-in failed", r(0).ActionText)
        Assert.AreEqual("(no account)", r(0).UserName)
        Assert.AreEqual("Appointment checked in", r(1).ActionText)
        Assert.AreEqual("appointments #7", r(1).EntityText)
    End Sub

    <TestMethod>
    Public Sub Ranges_AreChecked()
        Dim svc As New ReportService(New FakeReportRepository(), New FakeStudioSettingsRepository(), New FixedClock(Day))
        Dim bad = svc.Build(Sessions.Staff, New ReportRequest With {.Kind = ReportKind.AppointmentSummary, .FromDate = Day, .ToDate = Day.AddDays(-1)})
        Assert.AreEqual("range", bad.Field)
        Dim ok = svc.Build(Sessions.Staff, New ReportRequest With {.Kind = ReportKind.DailySchedule, .FromDate = Day, .ToDate = Day.AddDays(-9)})
        Assert.IsTrue(ok.Ok, "the daily schedule only uses its one day")
        StringAssert.Contains(ok.Value.PrintedText, "by Front Desk")
    End Sub

    <TestMethod>
    Public Sub NoReport_ShowsMoney()
        Dim svc As New ReportService(New FakeReportRepository(), New FakeStudioSettingsRepository(), New FixedClock(Day))
        For Each k In ReportService.Available(Sessions.Owner)
            Dim d = svc.Build(Sessions.Owner, New ReportRequest With {.Kind = k, .FromDate = Day, .ToDate = Day}).Value
            Dim text = String.Join("|", d.SummaryText, d.Subtitle, d.Title)
            Assert.IsFalse(text.Contains("₱"), k.ToString())
        Next
    End Sub

End Class

''' <summary>Returns a small fixed set of rows for service-level report tests.</summary>
Friend NotInheritable Class FakeReportRepository
    Implements IReportRepository

    Public Function Appointments(fromDate As DateTime?, toDate As DateTime?, clientId As Integer?) As List(Of ReportAppointment) Implements IReportRepository.Appointments
        Return New List(Of ReportAppointment)
    End Function

    Public Function AddonLines(fromDate As DateTime?, toDate As DateTime?, clientId As Integer?) As List(Of ReportAddonLine) Implements IReportRepository.AddonLines
        Return New List(Of ReportAddonLine)
    End Function

    Public Function Clients(includeArchived As Boolean, clientId As Integer?) As List(Of ReportClient) Implements IReportRepository.Clients
        Return New List(Of ReportClient) From {New ReportClient With {.ClientId = 1, .FullName = "Rhea Agustin", .MobileNo = "09175550140"}}
    End Function

    Public Function Activity(fromDate As DateTime, toDate As DateTime, userId As Integer?, limit As Integer) As List(Of ReportActivity) Implements IReportRepository.Activity
        Return New List(Of ReportActivity)
    End Function

End Class

''' <summary>Backup rules and the backup / restore flow with a fake mysqldump (PLAN.md §6.7).</summary>
<TestClass>
Public Class BackupServiceTests

    Private _dir As String
    Private _config As ConfigStore
    Private _studio As FakeStudioSettingsRepository
    Private _runner As FakeRunner
    Private _audit As FakeAudit
    Private _clock As FixedClock
    Private _svc As BackupService

    ''' <summary>Pretends to be mysqldump (writes a small LenSync dump) and mysql (accepts stdin).</summary>
    Friend NotInheritable Class FakeRunner
        Implements IProcessRunner
        Public ReadOnly Calls As New List(Of (Exe As String, Args As String, Stdin As String, OptionText As String))
        Public FailNext As Boolean
        Public Function Run(exePath As String, arguments As String, stdinFile As String, timeoutMs As Integer) As ProcessOutcome Implements IProcessRunner.Run
            Dim opt = Regex.Match(arguments, "--defaults-extra-file=""([^""]+)""").Groups(1).Value
            Calls.Add((Path.GetFileName(exePath), arguments, stdinFile, If(File.Exists(opt), File.ReadAllText(opt), Nothing)))
            If FailNext Then
                FailNext = False
                Return New ProcessOutcome With {.ExitCode = 2, .StdErr = "mysqldump: Got error: 2003: Can't connect to MySQL server on 'localhost'" & vbLf}
            End If
            Dim result = Regex.Match(arguments, "--result-file=""([^""]+)""")
            If result.Success Then File.WriteAllText(result.Groups(1).Value, SampleDump())
            Return New ProcessOutcome With {.ExitCode = 0}
        End Function
    End Class

    Friend Shared Function SampleDump() As String
        Dim sb As New Text.StringBuilder("-- MariaDB dump 10.19" & vbLf)
        For Each t In BackupService.RequiredTables
            sb.Append("CREATE TABLE `").Append(t).Append("` (" & vbLf & "  `id` int" & vbLf & ");" & vbLf)
        Next
        sb.Append("-- Dump completed on 2026-12-02 14:30:00" & vbLf)
        Return sb.ToString()
    End Function

    <TestInitialize>
    Public Sub Setup()
        _dir = Path.Combine(Path.GetTempPath(), "lensync-bk-" & Guid.NewGuid().ToString("N").Substring(0, 8))
        Directory.CreateDirectory(Path.Combine(_dir, "bin"))
        File.WriteAllText(Path.Combine(_dir, "bin", BackupService.DumpExe), "")
        File.WriteAllText(Path.Combine(_dir, "bin", BackupService.ClientExe), "")
        _config = New ConfigStore(Path.Combine(_dir, "cfg"))
        _config.SaveBackupSettings(New BackupSettings With {.ToolsFolder = Path.Combine(_dir, "bin"), .BackupFolder = Path.Combine(_dir, "backups")})
        _studio = New FakeStudioSettingsRepository()
        _runner = New FakeRunner()
        _audit = New FakeAudit()
        _clock = New FixedClock(New DateTime(2026, 12, 2, 14, 30, 0))
        Dim cs As New ConnectionSettings With {.Password = "p@ss""word\x"}
        _svc = New BackupService(cs, _studio, _config, _runner, _audit, _clock)
    End Sub

    <TestCleanup>
    Public Sub Cleanup()
        Try
            Directory.Delete(_dir, True)
        Catch
        End Try
    End Sub

    <TestMethod>
    Public Sub Reminder_IsDueAfterSevenDaysOrNever()
        Dim now = New DateTime(2026, 12, 9, 10, 0, 0)
        Assert.IsTrue(BackupService.IsDue(Nothing, now))
        Assert.IsTrue(BackupService.IsDue(now.AddDays(-7), now))
        Assert.IsFalse(BackupService.IsDue(now.AddDays(-6.9), now))
        Assert.IsFalse(_svc.ReminderDue(Sessions.Staff), "only the Owner is reminded")
        Assert.IsTrue(_svc.ReminderDue(Sessions.Owner))
    End Sub

    <TestMethod>
    Public Sub FileNames_AreTimestamped()
        Assert.AreEqual("lensync_sms_db_2026-12-02_1430.sql", BackupService.FileNameFor("lensync_sms_db", New DateTime(2026, 12, 2, 14, 30, 59)))
        Assert.AreEqual("lensync_sms_db_2026-12-02_0905_before-restore.sql", BackupService.FileNameFor("lensync_sms_db", New DateTime(2026, 12, 2, 9, 5, 0), "before-restore"))
    End Sub

    <TestMethod>
    Public Sub ThePassword_GoesInATempOptionFile_NeverOnTheCommandLine()
        Dim r = _svc.BackupNow(Sessions.Owner)
        Assert.IsTrue(r.Ok, r.Message)
        Dim c = _runner.Calls.Single()
        Assert.AreEqual(BackupService.DumpExe, c.Exe)
        StringAssert.StartsWith(c.Args, "--defaults-extra-file=")
        Assert.IsFalse(c.Args.Contains("p@ss"), "no password in arguments")
        StringAssert.Contains(c.OptionText, "password=""p@ss\""word\\x""")
        Dim opt = Regex.Match(c.Args, "--defaults-extra-file=""([^""]+)""").Groups(1).Value
        Assert.IsFalse(File.Exists(opt), "the option file is deleted afterwards")
    End Sub

    <TestMethod>
    Public Sub Backup_WritesTheFile_AndRecordsIt()
        Dim r = _svc.BackupNow(Sessions.Owner)
        Assert.IsTrue(r.Ok, r.Message)
        Assert.AreEqual("lensync_sms_db_2026-12-02_1430.sql", r.Value.FileName)
        Assert.IsTrue(File.Exists(r.Value.FilePath))
        Assert.AreEqual(_clock.Now, _studio.Profile.LastBackupAt)
        Assert.AreEqual(AuditActions.BackupCreated, _studio.Audits.Last().Action)
        Dim st = _svc.GetStatus(Sessions.Owner).Value
        Assert.IsFalse(st.IsDue)
        Assert.AreEqual(1, st.Files.Count)
        Assert.IsFalse(_svc.BackupNow(Sessions.Staff).Ok, "Owner only")
    End Sub

    <TestMethod>
    Public Sub AFailedBackup_LeavesNoFile_AndSaysWhy()
        _runner.FailNext = True
        Dim r = _svc.BackupNow(Sessions.Owner)
        Assert.IsFalse(r.Ok)
        StringAssert.Contains(r.Message, "Can't connect to MySQL server")
        Assert.AreEqual(0, BackupService.ListFiles(Path.Combine(_dir, "backups")).Count)
        Assert.IsFalse(_studio.Profile.LastBackupAt.HasValue)
    End Sub

    <TestMethod>
    Public Sub MissingTools_AreReportedClearly()
        _config.SaveBackupSettings(New BackupSettings With {.ToolsFolder = Path.Combine(_dir, "nowhere"), .BackupFolder = Path.Combine(_dir, "backups")})
        If BackupService.ResolveToolsFolder(Nothing) IsNot Nothing Then Assert.Inconclusive("XAMPP is installed here, so the default folder is found.")
        Dim r = _svc.BackupNow(Sessions.Owner)
        Assert.IsFalse(r.Ok)
        StringAssert.Contains(r.Message, "can't find mysqldump.exe")
    End Sub

    <TestMethod>
    Public Sub Restore_RefusesFilesThatArentLenSyncBackups()
        Dim other = Path.Combine(_dir, "billing.sql")
        File.WriteAllText(other, "CREATE TABLE `users` (" & vbLf & ");" & vbLf & "-- Dump completed" & vbLf)
        Dim r = _svc.Restore(Sessions.Owner, other)
        Assert.IsFalse(r.Ok)
        StringAssert.Contains(r.Message, "isn't a LenSync backup")
        Dim half = Path.Combine(_dir, "half.sql")
        File.WriteAllText(half, SampleDump().Replace("-- Dump completed", "-- cut off"))
        StringAssert.Contains(_svc.Restore(Sessions.Owner, half).Message, "incomplete")
        Assert.AreEqual(0, _runner.Calls.Count, "nothing ran")
    End Sub

    <TestMethod>
    Public Sub Restore_MakesASafetyBackupFirst_ThenFeedsTheFileToMysql()
        Dim good = Path.Combine(_dir, "good.sql")
        File.WriteAllText(good, SampleDump())
        Dim r = _svc.Restore(Sessions.Owner, good)
        Assert.IsTrue(r.Ok, r.Message)
        Assert.AreEqual(2, _runner.Calls.Count)
        Assert.AreEqual(BackupService.DumpExe, _runner.Calls(0).Exe)
        StringAssert.Contains(_runner.Calls(0).Args, "before-restore.sql")
        Assert.AreEqual(BackupService.ClientExe, _runner.Calls(1).Exe)
        Assert.AreEqual(good, _runner.Calls(1).Stdin)
        Assert.AreEqual(1, _audit.CountOf(AuditActions.DatabaseRestored))
        Assert.IsFalse(_svc.Restore(Sessions.Staff, good).Ok, "Owner only")
    End Sub

    <TestMethod>
    Public Sub Restore_IsCancelled_WhenTheSafetyBackupFails()
        Dim good = Path.Combine(_dir, "good.sql")
        File.WriteAllText(good, SampleDump())
        _runner.FailNext = True
        Dim r = _svc.Restore(Sessions.Owner, good)
        Assert.IsFalse(r.Ok)
        StringAssert.Contains(r.Message, "Nothing was restored")
        Assert.AreEqual(1, _runner.Calls.Count, "mysql never ran")
    End Sub

    <TestMethod>
    Public Sub BackupSettings_SurviveSavingTheConnection()
        _config.Save(New ConnectionSettings With {.Host = "10.0.0.5"})
        Assert.AreEqual(Path.Combine(_dir, "bin"), _config.LoadBackupSettings().ToolsFolder)
        Assert.AreEqual("10.0.0.5", _config.Load().Host)
    End Sub

End Class
