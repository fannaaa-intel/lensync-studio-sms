Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.VisualStudio.TestTools.UnitTesting
Imports MySqlConnector

''' <summary>
''' Runs the real schema, setup, sign-in and lockout against a live server. Skipped (Inconclusive) unless
''' LENSYNC_TEST_SERVER is set, e.g. "Server=localhost;Port=3307;User ID=root;Password=".
''' Each run uses a throwaway database named lensync_it_xxxxxxxx and drops it afterwards; it never touches
''' lensync_sms_db.
''' </summary>
<TestClass>
<TestCategory("Db")>
Public Class DbIntegrationTests

    Private _settings As ConnectionSettings

    <TestInitialize>
    Public Sub Setup()
        Dim cs = Environment.GetEnvironmentVariable("LENSYNC_TEST_SERVER")
        If String.IsNullOrWhiteSpace(cs) Then Assert.Inconclusive("Set LENSYNC_TEST_SERVER to run database tests.")
        Dim b As New MySqlConnectionStringBuilder(cs)
        _settings = New ConnectionSettings With {
            .Host = b.Server,
            .Port = CInt(b.Port),
            .User = b.UserID,
            .Password = b.Password,
            .Database = "lensync_it_" & Guid.NewGuid().ToString("N").Substring(0, 8)
        }
    End Sub

    <TestCleanup>
    Public Sub Cleanup()
        If _settings Is Nothing Then Return
        Using conn = New Db(_settings).Open(withDatabase:=False)
            Using cmd = Db.Command(conn, "DROP DATABASE IF EXISTS `" & _settings.Database & "`")
                cmd.ExecuteNonQuery()
            End Using
        End Using
    End Sub

    Private Function Scalar(sql As String) As Object
        Using conn = New Db(_settings).Open()
            Using cmd = Db.Command(conn, sql)
                Return cmd.ExecuteScalar()
            End Using
        End Using
    End Function

    <TestMethod>
    Public Sub FullFirstRun_Install_Setup_Login_Lockout_ChangePassword()
        Dim connection As New ConnectionService(New ConfigStore(IO.Path.GetTempPath()))

        ' 1. Fresh server: database missing.
        Dim probe = connection.Probe(_settings)
        Assert.AreEqual(ConnectionState.DatabaseMissing, probe.State, probe.Title & " " & probe.Detail)

        ' 2. Create tables (twice: must be idempotent).
        Assert.IsTrue(connection.Install(_settings).Ok)
        Assert.IsTrue(connection.Install(_settings).Ok)
        probe = connection.Probe(_settings)
        Assert.AreEqual(ConnectionState.NeedsSetup, probe.State, probe.Detail)
        Assert.AreEqual(7L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM packages")))
        Assert.AreEqual(7L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM addons")))

        ' 3. Setup wizard.
        Dim db As New Db(_settings)
        Dim studio As New StudioRepository(db)
        Dim setup As New SetupService(studio)
        Assert.IsTrue(setup.NeedsSetup())
        Dim input As New SetupInput With {
            .Profile = New StudioProfile With {.StudioName = "Harbor Light Photo Studio", .ContactNo = "0917 555 0142", .RefPrefix = "LS"},
            .Hours = BusinessHour.Defaults(),
            .OwnerFullName = "Carmela Villanueva", .OwnerUsername = "carmela",
            .OwnerPassword = "lensync26", .OwnerPasswordConfirm = "lensync26"
        }
        Dim done = setup.Complete(input)
        Assert.IsTrue(done.Ok, done.Message)
        Assert.IsFalse(setup.NeedsSetup())
        Assert.IsFalse(setup.Complete(input).Ok, "A second setup must be refused.")
        Assert.AreEqual(ConnectionState.Ready, connection.Probe(_settings).State)
        Assert.AreEqual("Harbor Light Photo Studio", studio.GetProfile().StudioName)
        Dim hours = studio.GetHours()
        Assert.AreEqual(7, hours.Count)
        Assert.IsTrue(hours(0).IsClosed)
        Assert.AreEqual(New TimeSpan(19, 0, 0), hours(6).ClosesAt)
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'SETUP_COMPLETED'")))

        ' 4. Sign in, lockout, unlock (server clock moved forward by the fixed clock).
        Dim audit As New AuditService(New AuditRepository(db))
        Dim users As New UserRepository(db)
        Dim clock As New FixedClock(db.ServerNow())
        Dim auth As New AuthService(users, audit, clock)
        Assert.AreEqual(LoginOutcome.Success, auth.Login("CARMELA", "lensync26").Outcome)
        For i = 1 To 4
            Assert.AreEqual(LoginOutcome.InvalidCredentials, auth.Login("carmela", "wrong-pass" & i).Outcome)
        Next
        Assert.AreEqual(LoginOutcome.LockedOut, auth.Login("carmela", "wrong-pass5").Outcome)
        Assert.AreEqual(LoginOutcome.LockedOut, auth.Login("carmela", "lensync26").Outcome)
        clock.Advance(TimeSpan.FromMinutes(6))
        Dim ok = auth.Login("carmela", "lensync26")
        Assert.AreEqual(LoginOutcome.Success, ok.Outcome)
        Assert.AreEqual(0L, Convert.ToInt64(Scalar("SELECT failed_attempts FROM users WHERE username = 'carmela'")))
        Assert.IsTrue(TypeOf Scalar("SELECT locked_until FROM users WHERE username = 'carmela'") Is DBNull)

        ' Failed login for an unknown user is audited with a NULL user_id.
        auth.Login("ghost", "whatever1")
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'LOGIN_FAILED' AND user_id IS NULL")))

        ' 5. Change password.
        Assert.IsTrue(auth.ChangePassword(ok.User, "lensync26", "newpass2026", "newpass2026").Ok)
        Assert.AreEqual(LoginOutcome.Success, auth.Login("carmela", "newpass2026").Outcome)
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'PASSWORD_CHANGED'")))
        Dim hash = CStr(Scalar("SELECT password_hash FROM users WHERE username = 'carmela'"))
        StringAssert.StartsWith(hash, "$2")
        Assert.IsFalse(CStr(Scalar("SELECT GROUP_CONCAT(COALESCE(details, '') SEPARATOR ' ') FROM audit_log")).Contains("newpass2026"), "Audit must never contain passwords.")
    End Sub

    <TestMethod>
    Public Sub MasterData_RoundTrip_OnRealServer()
        Assert.IsTrue(New ConnectionService(New ConfigStore(IO.Path.GetTempPath())).Install(_settings).Ok)
        Dim db As New Db(_settings)
        Dim studioRepo As New StudioRepository(db)
        Dim owner = New SetupService(studioRepo).Complete(New SetupInput With {
            .Profile = New StudioProfile With {.StudioName = "Harbor Light", .RefPrefix = "LS"}, .Hours = BusinessHour.Defaults(),
            .OwnerFullName = "Studio Owner", .OwnerUsername = "owner", .OwnerPassword = "lensync26", .OwnerPasswordConfirm = "lensync26"}).Value
        Dim staff As New SessionUser(owner.UserId, "Front Desk", "staff", UserRole.Staff, False)

        ' Clients: add, search three ways, duplicate guard, archive.
        Dim clients As New ClientService(New ClientRepository(db))
        Dim rhea = clients.Save(staff, New ClientInput With {.FullName = "Rhea Agustin", .Mobile = "0917 555 0140", .SocialHandle = "Rhea A. 100%_real"})
        Assert.IsTrue(rhea.Ok, rhea.Message)
        clients.Save(staff, New ClientInput With {.FullName = "Paolo Dela Cruz", .Mobile = "09275550177"})
        Assert.AreEqual(1, clients.Search("rhea", False).Count)
        Assert.AreEqual(1, clients.Search("0917 555", False).Count)
        Assert.AreEqual(1, clients.Search("+63 927", False).Count)
        Assert.AreEqual(1, clients.Search("100%_", False).Count, "LIKE wildcards in search text are literal.")
        Assert.AreEqual(0, clients.Search("100%x", False).Count)
        Assert.AreEqual(2, clients.Search("", False).Count)
        Assert.AreEqual(ClientService.DuplicateField, clients.Save(staff, New ClientInput With {.FullName = "R", .Mobile = "+639175550140"}).Field)
        Assert.IsFalse(clients.SetArchived(staff, rhea.Value, True).Ok)
        Assert.IsTrue(clients.SetArchived(owner, rhea.Value, True).Ok)
        Assert.AreEqual(1, clients.Search("", False).Count)
        Assert.AreEqual(2, clients.Search("", True).Count)
        Dim profile = clients.GetProfile(rhea.Value)
        Assert.AreEqual("09175550140", profile.Client.MobileNo)
        Assert.AreEqual(0, profile.Sessions)
        Assert.AreEqual(0, profile.History.Count)

        ' Packages and add-ons: seeded list, add, duplicate name, deactivate.
        Dim catalog As New CatalogService(New CatalogRepository(db))
        Assert.AreEqual(7, catalog.ListPackages(False).Count)
        Assert.AreEqual(New Integer?(6), catalog.ListPackages(False).Single(Function(p) p.Name = "Family / Barkada").PaxMax)
        Dim wedding = catalog.SavePackage(owner, New Package With {.Name = "Prenup Mini", .Category = "Event", .BasePrice = 1500.5D, .DurationMin = 45, .PaxIncluded = 2})
        Assert.IsTrue(wedding.Ok, wedding.Message)
        Assert.AreEqual(1500.5D, catalog.ListPackages(False).Single(Function(p) p.PackageId = wedding.Value).BasePrice)
        Assert.AreEqual("name", catalog.SavePackage(owner, New Package With {.Name = "Student Promo", .Category = "Promo", .DurationMin = 10}).Field)
        Assert.IsTrue(catalog.SetPackageActive(owner, wedding.Value, False).Ok)
        Assert.AreEqual(7, catalog.ListPackages(False).Count)
        Assert.AreEqual(8, catalog.ListPackages(True).Count)
        Assert.IsTrue(catalog.SaveAddon(owner, New Addon With {.Name = "Extra outfit", .UnitLabel = "outfit", .Price = 50D, .ExtraMin = 5}).Ok)
        Assert.AreEqual(8, catalog.ListAddons(False).Count)

        ' Studio settings.
        Dim studio As New StudioService(studioRepo, New FixedClock(db.ServerNow()))
        Dim prof = studio.GetProfile()
        prof.SlotStepMin = 10 : prof.BufferMin = 10 : prof.Email = "hello@studio.example"
        Assert.IsTrue(studio.SaveProfile(owner, prof).Ok)
        Assert.AreEqual(10, studio.GetProfile().BufferMin)
        Assert.IsTrue(studio.SaveLogo(owner, New Byte() {137, 80, 78, 71}).Ok)
        Assert.AreEqual(4, studio.GetLogo().Length)
        Dim hours = studio.GetHours()
        hours(0).IsClosed = False : hours(0).OpensAt = New TimeSpan(10, 0, 0) : hours(0).ClosesAt = New TimeSpan(16, 30, 0)
        Assert.IsTrue(studio.SaveHours(owner, hours).Ok)
        Assert.AreEqual(New TimeSpan(16, 30, 0), studio.GetHours()(0).ClosesAt)
        Dim xmas = New DateTime(db.ServerNow().Year + 1, 12, 25)
        Assert.IsTrue(studio.AddClosedDate(owner, xmas, "Christmas Day").Ok)
        Assert.AreEqual("Christmas Day", studio.ListClosedDates(False).Single().Reason)
        Assert.IsTrue(studio.RemoveClosedDate(owner, xmas).Ok)
        Assert.AreEqual(0, studio.ListClosedDates(True).Count)

        ' Every change left an audit row with the user who made it.
        Assert.AreEqual(2L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'CLIENT_CREATED'")))
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'CLIENT_ARCHIVED' AND user_id IS NOT NULL")))
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'PACKAGE_DEACTIVATED'")))
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'CLOSED_DATE_REMOVED'")))
    End Sub

    <TestMethod>
    Public Sub DailyLimits_OnRealServer_UpgradeInPlace_AndTheSaveRefusesAFullDay()
        Dim staff As SessionUser = Nothing, owner As SessionUser = Nothing, tue As DateTime
        Dim db = SeedStudio(staff, owner, tue)   ' two active sessions on tue (9:00, 11:00), one cancelled

        ' A v1.5 database: no day_limits table, no studio_profile.max_sessions_per_day. Probing upgrades it in place.
        Scalar("DROP TABLE day_limits")
        Scalar("ALTER TABLE studio_profile DROP COLUMN max_sessions_per_day")
        Dim probe = New ConnectionService(New ConfigStore(IO.Path.GetTempPath())).Probe(_settings)
        Assert.IsTrue(probe.CanContinue, probe.Title)
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'day_limits'")))

        Dim clock As New FixedClock(db.ServerNow())
        Dim studio As New StudioService(New StudioRepository(db), clock)
        Dim appts As New AppointmentService(New AppointmentRepository(db), New CatalogRepository(db), New ClientRepository(db), clock)
        Dim avail As New AvailabilityService(New AppointmentRepository(db), clock)
        Dim family = appts.ListPackages().Single(Function(p) p.Name = "Family / Barkada")
        Dim clientId = Convert.ToInt32(Scalar("SELECT MIN(client_id) FROM clients"))
        Dim at = Function(hh As Integer) New AppointmentInput With {.ClientId = clientId, .PackageId = family.PackageId, .PaxCount = 4, .StartAt = tue.AddHours(hh)}

        Assert.IsTrue(studio.SaveMaxSessionsPerDay(owner, 2).Ok)
        Assert.AreEqual(2, studio.GetProfile().MaxSessionsPerDay)
        Dim prof = studio.GetProfile()
        Assert.IsTrue(studio.SaveProfile(owner, prof).Ok)
        Assert.AreEqual(2, studio.GetProfile().MaxSessionsPerDay, "Saving the profile form keeps the limit.")
        Assert.IsTrue(avail.GetMonth(tue, 30).DayOf(tue).LimitReached, "The cancelled session doesn't count; the two active ones do.")
        Dim refused = appts.Create(staff, at(13))
        Assert.IsFalse(refused.Ok)
        Assert.AreEqual("time", refused.Field)

        Assert.IsTrue(studio.SetDayLimit(owner, tue, 3, "Busy Tuesday").Ok)
        Assert.AreEqual("Busy Tuesday", studio.ListDayLimits(False).Single().Note)
        Assert.IsTrue(appts.Create(staff, at(13)).Ok, "The date limit raises that day to 3.")
        Assert.IsFalse(appts.Create(staff, at(16)).Ok)
        Assert.IsTrue(studio.RemoveDayLimit(owner, tue).Ok)
        Assert.IsTrue(studio.SaveMaxSessionsPerDay(owner, Nothing).Ok)
        Assert.IsTrue(appts.Create(staff, at(16)).Ok, "No limit: only the hours decide.")
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'DAY_LIMIT_REMOVED'")))
        Dim threw = False
        Try
            Scalar($"INSERT INTO day_limits (limit_date, max_sessions) VALUES ('{tue:yyyy-MM-dd}', 0)")
        Catch ex As MySqlConnector.MySqlException
            threw = True
        End Try
        Assert.IsTrue(threw, "The CHECK constraint refuses a limit of 0.")
    End Sub

    ''' <summary>A set-up studio with one client and three Family bookings on a coming Tuesday (one cancelled).</summary>
    Private Function SeedStudio(ByRef staff As SessionUser, ByRef owner As SessionUser, ByRef tue As DateTime) As Db
        Assert.IsTrue(New ConnectionService(New ConfigStore(IO.Path.GetTempPath())).Install(_settings).Ok)
        Dim db As New Db(_settings)
        owner = New SetupService(New StudioRepository(db)).Complete(New SetupInput With {
            .Profile = New StudioProfile With {.StudioName = "Harbor Light", .RefPrefix = "LS"}, .Hours = BusinessHour.Defaults(),
            .OwnerFullName = "Studio Owner", .OwnerUsername = "owner", .OwnerPassword = "lensync26", .OwnerPasswordConfirm = "lensync26"}).Value
        staff = New SessionUser(owner.UserId, "Studio Owner", "owner", UserRole.Owner, False)
        Dim clock As New FixedClock(db.ServerNow())
        tue = Bench.NextDow(clock.Now.Date.AddDays(3), DayOfWeek.Tuesday)
        Dim clientId = New ClientService(New ClientRepository(db)).Save(staff, New ClientInput With {.FullName = "Rhea Agustin", .Mobile = "09175550140"}).Value
        Dim appts As New AppointmentService(New AppointmentRepository(db), New CatalogRepository(db), New ClientRepository(db), clock)
        Dim family = appts.ListPackages().Single(Function(p) p.Name = "Family / Barkada")
        Dim ids As New List(Of Integer)
        For Each hh In {9, 11, 15}
            Dim r = appts.Create(staff, New AppointmentInput With {.ClientId = clientId, .PackageId = family.PackageId, .PaxCount = 4, .StartAt = tue.AddHours(hh)})
            Assert.IsTrue(r.Ok, r.Message)
            ids.Add(r.Value.AppointmentId)
        Next
        Assert.IsTrue(appts.Cancel(staff, ids(2), "Did not arrive").Ok)
        Return db
    End Function

    <TestMethod>
    Public Sub Reports_OnRealServer_EveryQueryRunsUnderStrictMode()
        Dim staff As SessionUser = Nothing, owner As SessionUser = Nothing, tue As DateTime
        Dim db = SeedStudio(staff, owner, tue)
        Dim reports As New ReportService(New ReportRepository(db), New StudioRepository(db), New FixedClock(db.ServerNow()))
        For Each k In ReportService.Available(owner)
            Dim r = reports.Build(owner, New ReportRequest With {.Kind = k, .FromDate = tue.AddDays(-1), .ToDate = tue.AddDays(1), .IncludeArchived = True})
            Assert.IsTrue(r.Ok, k.ToString() & ": " & r.Message)
        Next
        Dim cancellations = reports.Build(owner, New ReportRequest With {.Kind = ReportKind.Cancellations, .FromDate = tue, .ToDate = tue}).Value
        Dim row = cancellations.DataSets("Rows").Cast(Of CancellationRow)().Single()
        Assert.AreEqual("Did not arrive", row.Reason)
        StringAssert.Contains(row.CancelledText, "by Studio Owner")
        StringAssert.Contains(cancellations.SummaryText, "1 Cancelled")
        Dim directory = reports.Build(owner, New ReportRequest With {.Kind = ReportKind.ClientDirectory}).Value
        Dim client = directory.DataSets("Rows").Cast(Of DirectoryRow)().Single()
        Assert.AreEqual(2, client.Booked)
        Assert.AreEqual(1, client.Cancelled)
        Dim log = reports.Build(owner, New ReportRequest With {.Kind = ReportKind.ActivityLog, .FromDate = Date.Today.AddDays(-1), .ToDate = Date.Today.AddDays(1)}).Value
        Assert.IsTrue(log.RowCount("Rows") >= 4, "setup, client and bookings are in the log")
    End Sub

    <TestMethod>
    Public Sub Staff_OnRealServer_CreateSignInWithTempPassword_ResetAndTurnOff()
        Dim staff As SessionUser = Nothing, owner As SessionUser = Nothing, tue As DateTime
        Dim db = SeedStudio(staff, owner, tue)
        Dim users As New UserRepository(db)
        Dim svc As New StaffService(users)
        Dim auth As New AuthService(users, New AuditService(New AuditRepository(db)))
        Dim created = svc.Create(owner, New StaffInput With {.FullName = "Mika Santos", .Username = "mika", .Role = UserRole.Staff})
        Assert.IsTrue(created.Ok, created.Message)
        Assert.AreEqual("username", svc.Create(owner, New StaffInput With {.FullName = "Other", .Username = "MIKA"}).Field)
        Dim login = auth.Login("mika", created.Value.TempPassword)
        Assert.AreEqual(LoginOutcome.Success, login.Outcome)
        Assert.IsTrue(login.User.MustChangePassword)
        Dim reset = svc.ResetPassword(owner, created.Value.UserId)
        Assert.IsTrue(reset.Ok)
        Assert.AreEqual(LoginOutcome.InvalidCredentials, auth.Login("mika", created.Value.TempPassword).Outcome)
        Assert.IsTrue(svc.SetActive(owner, created.Value.UserId, False).Ok)
        Assert.AreEqual(LoginOutcome.Inactive, auth.Login("mika", reset.Value.TempPassword).Outcome)
        Assert.IsFalse(svc.SetActive(owner, owner.UserId, False).Ok)
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'STAFF_CREATED'")))
        Assert.AreEqual(0L, Convert.ToInt64(Scalar($"SELECT COUNT(*) FROM audit_log WHERE details LIKE '%{created.Value.TempPassword}%'")), "no password in the log")
    End Sub

    <TestMethod>
    Public Sub Backup_OnRealServer_DumpsAndRestoresWithXamppTools()
        If BackupService.ResolveToolsFolder(Nothing) Is Nothing Then Assert.Inconclusive("XAMPP's mysqldump.exe / mysql.exe aren't on this PC.")
        Dim staff As SessionUser = Nothing, owner As SessionUser = Nothing, tue As DateTime
        Dim db = SeedStudio(staff, owner, tue)
        Dim folder = IO.Path.Combine(IO.Path.GetTempPath(), "lensync-it-bk-" & Guid.NewGuid().ToString("N").Substring(0, 8))
        Try
            Dim config As New ConfigStore(IO.Path.Combine(folder, "cfg"))
            config.SaveBackupSettings(New BackupSettings With {.BackupFolder = IO.Path.Combine(folder, "files")})
            Dim backup As New BackupService(_settings, New StudioRepository(db), config, New ProcessRunner(), New AuditService(New AuditRepository(db)))
            Dim made = backup.BackupNow(owner)
            Assert.IsTrue(made.Ok, made.Message)
            Assert.IsTrue(BackupService.CheckDumpFile(made.Value.FilePath).Ok, "the dump is a complete LenSync backup")
            Assert.IsNotNull(New StudioRepository(db).GetProfile().LastBackupAt)

            ' Change the data, then restore: the change is gone and a safety copy exists.
            Scalar("UPDATE clients SET full_name = 'Changed After Backup'")
            Dim restored = backup.Restore(owner, made.Value.FilePath)
            Assert.IsTrue(restored.Ok, restored.Message)
            Assert.AreEqual("Rhea Agustin", CStr(Scalar("SELECT full_name FROM clients LIMIT 1")))
            Assert.IsTrue(BackupService.ListFiles(IO.Path.Combine(folder, "files")).Any(Function(f) f.FileName.Contains("before-restore")))
            Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'DATABASE_RESTORED'")))
        Finally
            Try
                IO.Directory.Delete(folder, True)
            Catch
            End Try
        End Try
    End Sub

    <TestMethod>
    Public Sub FrontDesk_OnRealServer_DayTotals_Week_Month_Confirmations_AndSlip()
        Assert.IsTrue(New ConnectionService(New ConfigStore(IO.Path.GetTempPath())).Install(_settings).Ok)
        Dim db As New Db(_settings)
        Dim owner = New SetupService(New StudioRepository(db)).Complete(New SetupInput With {
            .Profile = New StudioProfile With {.StudioName = "Harbor Light", .RefPrefix = "LS", .Address = "Rizal St., Aparri"}, .Hours = BusinessHour.Defaults(),
            .OwnerFullName = "Studio Owner", .OwnerUsername = "owner", .OwnerPassword = "lensync26", .OwnerPasswordConfirm = "lensync26"}).Value
        Dim staff As New SessionUser(owner.UserId, "Front Desk", "staff", UserRole.Staff, False)
        Dim serverNow = db.ServerNow()
        Dim clock As New FixedClock(serverNow)
        Dim tue = Bench.NextDow(serverNow.Date.AddDays(3), DayOfWeek.Tuesday)
        Dim clientId = New ClientService(New ClientRepository(db)).Save(staff, New ClientInput With {.FullName = "Rhea Agustin", .Mobile = "09175550140"}).Value
        Dim appts As New AppointmentService(New AppointmentRepository(db), New CatalogRepository(db), New ClientRepository(db), clock)
        Dim desk As New FrontDeskService(New AppointmentRepository(db), New StudioRepository(db), clock)
        Dim family = appts.ListPackages().Single(Function(p) p.Name = "Family / Barkada")
        Dim book = Function(hh As Integer) appts.Create(staff, New AppointmentInput With {.ClientId = clientId, .PackageId = family.PackageId, .PaxCount = 4, .StartAt = tue.AddHours(hh)})

        Dim a = book(9) : Assert.IsTrue(a.Ok, a.Message)
        Dim b = book(11) : Assert.IsTrue(b.Ok, b.Message)
        Dim c = book(15) : Assert.IsTrue(c.Ok, c.Message)
        Assert.IsTrue(appts.Cancel(staff, c.Value.AppointmentId, "Client asked to cancel").Ok)

        ' The GROUP BY query runs under the strict session sql_mode (ONLY_FULL_GROUP_BY).
        Dim totals = New AppointmentRepository(db).DayTotals(tue, tue.AddDays(1))

        Assert.AreEqual(2, totals.Single(Function(t) t.Status = AppointmentStatus.Pending).Count)
        Assert.AreEqual(30, totals.Single(Function(t) t.Status = AppointmentStatus.Cancelled).Minutes)
        Assert.AreEqual(tue, totals(0).Day)

        Dim m = desk.GetMonth(tue)
        Assert.AreEqual(2, m.DayOf(tue).Sessions)
        Assert.AreEqual(1, m.DayOf(tue).Cancelled)
        Assert.IsTrue(m.DayOf(tue.AddDays(-1)).IsClosed)

        Dim week = desk.GetWeek(tue)
        Assert.AreEqual(tue.AddDays(-1), week(0).Date)
        CollectionAssert.AreEqual({a.Value.RefCode, b.Value.RefCode}, week(1).Items.Select(Function(x) x.RefCode).ToArray())
        Assert.AreEqual("Family / Barkada", week(1).Items(0).PackageName)

        Dim slip = desk.GetSlip(b.Value.AppointmentId)
        Assert.AreEqual("Harbor Light", slip.StudioName)
        Assert.AreEqual("0917 555 0140", slip.ClientMobile)
        StringAssert.Contains(desk.ConfirmationText(b.Value.AppointmentId), b.Value.RefCode)
        Assert.IsNotNull(desk.GetKpis())
    End Sub

    <TestMethod>
    Public Sub Scheduling_OnRealServer_Book_Conflict_Reschedule_Cancel_AndTwoPcRace()
        Assert.IsTrue(New ConnectionService(New ConfigStore(IO.Path.GetTempPath())).Install(_settings).Ok)
        Dim db As New Db(_settings)
        Dim owner = New SetupService(New StudioRepository(db)).Complete(New SetupInput With {
            .Profile = New StudioProfile With {.StudioName = "Harbor Light", .RefPrefix = "LS"}, .Hours = BusinessHour.Defaults(),
            .OwnerFullName = "Studio Owner", .OwnerUsername = "owner", .OwnerPassword = "lensync26", .OwnerPasswordConfirm = "lensync26"}).Value
        Dim staff As New SessionUser(owner.UserId, "Front Desk", "staff", UserRole.Staff, False)
        Dim serverNow = db.ServerNow()
        Dim clock As New FixedClock(serverNow)
        Dim tue = Bench.NextDow(serverNow.Date.AddDays(3), DayOfWeek.Tuesday)       ' default hours: 9 AM–6 PM
        Dim clientId = New ClientService(New ClientRepository(db)).Save(staff, New ClientInput With {.FullName = "Rhea Agustin", .Mobile = "09175550140"}).Value
        Dim makeService = Function() New AppointmentService(New AppointmentRepository(db), New CatalogRepository(db), New ClientRepository(db), clock)
        Dim appts = makeService()
        Dim avail As New AvailabilityService(New AppointmentRepository(db), clock)
        Dim family = appts.ListPackages().Single(Function(p) p.Name = "Family / Barkada")
        Dim add10 = appts.ListAddons().Single(Function(a) a.Name = "Additional 10 minutes")
        Dim input = Function(hh As Integer, mm As Integer) New AppointmentInput With {.ClientId = clientId, .PackageId = family.PackageId, .PaxCount = 4, .StartAt = tue.AddHours(hh).AddMinutes(mm)}
        Dim yymm = serverNow.ToString("yyMM")

        ' 1. Book 9:00–9:30; with the 5-minute buffer the next 30-minute start is 9:35.
        Dim first = appts.Create(staff, input(9, 0))
        Assert.IsTrue(first.Ok, first.Message)
        Assert.AreEqual($"LS-{yymm}-0001", first.Value.RefCode)
        Dim clash = appts.Create(staff, input(9, 30))
        Assert.IsFalse(clash.Ok)
        Assert.AreEqual("time", clash.Field)
        StringAssert.Contains(clash.Message, first.Value.RefCode)
        Dim withAddon = input(9, 35)
        withAddon.Addons.Add(New AddonChoice With {.AddonId = add10.AddonId, .Qty = 2})
        Dim second = appts.Create(staff, withAddon)
        Assert.IsTrue(second.Ok, second.Message)
        Assert.AreEqual($"LS-{yymm}-0002", second.Value.RefCode)
        Assert.AreEqual(tue.AddHours(10).AddMinutes(25), second.Value.EndAt, "30 + 2 × 10 minutes.")
        Assert.AreEqual(1000D, Convert.ToDecimal(Scalar($"SELECT quoted_total FROM appointments WHERE appointment_id = {second.Value.AppointmentId}")))
        Assert.AreEqual(100D, Convert.ToDecimal(Scalar($"SELECT unit_price FROM appointment_addons WHERE appointment_id = {second.Value.AppointmentId}")))

        ' 2. The month view (one query) agrees with the bookings.
        Dim m = avail.GetMonth(tue, 30)
        Dim day = m.DayOf(tue)
        Assert.IsFalse(day.FreeStarts.Contains(tue.AddHours(9).AddMinutes(30)))
        Assert.AreEqual(tue.AddHours(10).AddMinutes(30), day.FreeStarts.First())
        Assert.AreEqual(DayState.Closed, m.DayOf(tue.AddDays(-1)).State, "Mondays are closed.")

        ' 3. Reschedule: new code, old one Rescheduled, both linked, all logged.
        Dim moved = appts.Reschedule(staff, first.Value.AppointmentId, input(14, 0))
        Assert.IsTrue(moved.Ok, moved.Message)
        Assert.AreEqual($"LS-{yymm}-0003", moved.Value.RefCode)
        Assert.AreEqual("RESCHEDULED", CStr(Scalar($"SELECT status FROM appointments WHERE appointment_id = {first.Value.AppointmentId}")))
        Assert.AreEqual(CLng(first.Value.AppointmentId), Convert.ToInt64(Scalar($"SELECT rescheduled_from_id FROM appointments WHERE appointment_id = {moved.Value.AppointmentId}")))
        Dim oldDetail = appts.GetDetail(first.Value.AppointmentId)
        Assert.AreEqual(moved.Value.RefCode, oldDetail.RescheduledToRef)
        CollectionAssert.AreEqual({AppointmentStatus.Pending, AppointmentStatus.Rescheduled}, oldDetail.Log.Select(Function(l) l.ToStatus).ToArray())
        Assert.AreEqual("Studio Owner", oldDetail.Log.Last().ChangedByName, "The log names the user account that made the change.")
        Assert.IsTrue(avail.GetDay(tue, 30).FreeStarts.Contains(tue.AddHours(9)), "The old 9:00 hold no longer blocks.")

        ' 4. Cancel with a reason.
        Assert.IsTrue(appts.Cancel(staff, moved.Value.AppointmentId, "Did not arrive").Ok)
        Assert.AreEqual("Did not arrive", CStr(Scalar($"SELECT cancel_reason FROM appointments WHERE appointment_id = {moved.Value.AppointmentId}")))
        Assert.IsFalse(appts.Complete(staff, moved.Value.AppointmentId).Ok, "Cancelled is final.")

        ' 5. Search by code and by client name.
        Assert.AreEqual(1, appts.Search(second.Value.RefCode, AppointmentPeriod.All, Nothing).Count)
        Assert.AreEqual(3, appts.Search("rhea", AppointmentPeriod.All, Nothing).Count)
        Assert.AreEqual(1, appts.Search("", AppointmentPeriod.All, {AppointmentStatus.Cancelled}).Count)

        ' 6. Two PCs press Save for the same time at the same moment: exactly one wins (studio row lock).
        For round = 0 To 3
            Dim startHour = 12 + round
            Dim results(1) As Result(Of BookingOutcome)
            Using gate As New Threading.Barrier(2)
                Dim workers = Enumerable.Range(0, 2).Select(
                    Function(i) Threading.Tasks.Task.Run(
                        Sub()
                            Dim pc = makeService()                     ' its own connections, like another PC
                            gate.SignalAndWait()
                            results(i) = pc.Create(staff, input(startHour, 15))
                        End Sub)).ToArray()
                Threading.Tasks.Task.WaitAll(workers)
            End Using
            Assert.AreEqual(1, results.Count(Function(r) r.Ok), $"Round {round}: exactly one PC may book {startHour}:15.")
            Assert.AreEqual("time", results.Single(Function(r) Not r.Ok).Field)
            Assert.AreEqual(1L, Convert.ToInt64(Scalar($"SELECT COUNT(*) FROM appointments WHERE status = 'PENDING' AND start_at = '{tue.AddHours(startHour).AddMinutes(15):yyyy-MM-dd HH:mm:ss}'")))
        Next

        ' Every booking and status change left a log row and an audit row; ref codes never repeat.
        Assert.AreEqual(7L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM appointments")))
        Assert.AreEqual(7L, Convert.ToInt64(Scalar("SELECT COUNT(DISTINCT ref_code) FROM appointments")))
        Assert.AreEqual(7L, Convert.ToInt64(Scalar("SELECT last_no FROM ref_counters WHERE yymm = '" & yymm & "'")))
        Assert.AreEqual(6L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'APPOINTMENT_CREATED'")))
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'APPOINTMENT_RESCHEDULED'")))
        Assert.AreEqual(0L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE details LIKE '%{ref}%'")))
        Assert.AreEqual(9L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM appointment_status_log")))
    End Sub

    <TestMethod>
    Public Sub AnotherAppsDatabase_IsReported_AndNeverChanged()
        ' Mimic the billing app's database: it has its own users/packages/bookings tables.
        Using conn = New Db(_settings).Open(withDatabase:=False)
            Using cmd = Db.Command(conn, "CREATE DATABASE `" & _settings.Database & "` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci")
                cmd.ExecuteNonQuery()
            End Using
        End Using
        Scalar("CREATE TABLE users (id INT PRIMARY KEY, login VARCHAR(20))")
        Scalar("CREATE TABLE bookings (id INT PRIMARY KEY)")
        Dim connection As New ConnectionService(New ConfigStore(IO.Path.GetTempPath()))

        Dim probe = connection.Probe(_settings)
        Assert.AreEqual(ConnectionState.ForeignDatabase, probe.State)
        Assert.IsFalse(probe.CanInstall)
        Assert.IsFalse(probe.CanContinue)
        StringAssert.Contains(probe.Detail, "bookings")

        Assert.IsFalse(connection.Install(_settings).Ok)
        Assert.AreEqual(2L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE()")), "Nothing may be added to another app's database.")
    End Sub

    <TestMethod>
    Public Sub StrictSessionMode_RejectsTooLongText()
        Assert.IsTrue(New ConnectionService(New ConfigStore(IO.Path.GetTempPath())).Install(_settings).Ok)
        Dim mode = CStr(Scalar("SELECT @@SESSION.sql_mode"))
        StringAssert.Contains(mode, "STRICT_TRANS_TABLES")
        Dim threw = False
        Try
            Scalar("INSERT INTO closed_dates (closed_date, reason) VALUES ('2026-12-25', REPEAT('x', 300))")
        Catch ex As MySqlException
            threw = True
        End Try
        Assert.IsTrue(threw, "XAMPP's lenient mode would silently cut the text; the app's session mode must reject it.")
    End Sub

    <TestMethod>
    Public Sub CheckConstraints_AreEnforced()
        Assert.IsTrue(New ConnectionService(New ConfigStore(IO.Path.GetTempPath())).Install(_settings).Ok)
        Dim threw = False
        Try
            Scalar("INSERT INTO business_hours (weekday, opens_at, closes_at, is_closed) VALUES (3, '18:00', '09:00', 0)")
        Catch ex As MySqlException
            threw = True
        End Try
        Assert.IsTrue(threw, "Closing before opening must be rejected by the CHECK constraint.")
        threw = False
        Try
            Scalar("INSERT INTO business_hours (weekday, opens_at, closes_at, is_closed) VALUES (8, '09:00', '18:00', 0)")
        Catch ex As MySqlException
            threw = True
        End Try
        Assert.IsTrue(threw, "Weekday 8 must be rejected.")
    End Sub

    <TestMethod>
    Public Sub ClientProfile_CountsABookingAsASession_AndListsVisits()
        Assert.IsTrue(New ConnectionService(New ConfigStore(IO.Path.GetTempPath())).Install(_settings).Ok)
        Dim db As New Db(_settings)
        Dim owner = New SetupService(New StudioRepository(db)).Complete(New SetupInput With {
            .Profile = New StudioProfile With {.StudioName = "Harbor Light", .RefPrefix = "LS"}, .Hours = BusinessHour.Defaults(),
            .OwnerFullName = "Studio Owner", .OwnerUsername = "owner", .OwnerPassword = "lensync26", .OwnerPasswordConfirm = "lensync26"}).Value
        Dim staff As New SessionUser(owner.UserId, "Front Desk", "staff", UserRole.Staff, False)
        Dim clock As New FixedClock(db.ServerNow())
        Dim tue = Bench.NextDow(clock.Now.Date.AddDays(3), DayOfWeek.Tuesday)
        Dim clients As New ClientService(New ClientRepository(db), clock)
        Dim clientId = clients.Save(staff, New ClientInput With {.FullName = "Rhea Agustin", .Mobile = "09175550140"}).Value
        Dim appts As New AppointmentService(New AppointmentRepository(db), New CatalogRepository(db), New ClientRepository(db), clock)
        Dim solo = appts.ListPackages().Single(Function(x) x.Name = "Self-Love / Solo")
        Dim book = Function(hh As Integer) appts.Create(staff, New AppointmentInput With {.ClientId = clientId, .PackageId = solo.PackageId, .PaxCount = 1, .StartAt = tue.AddHours(hh)})

        ' The v1.6 bug: one booking showed "0 sessions" because only Completed ones were counted.
        Dim first = book(10) : Assert.IsTrue(first.Ok, first.Message)
        Dim p = clients.GetProfile(clientId)
        Assert.AreEqual(1, p.Sessions, "A booked (Pending) session counts.")
        Assert.AreEqual(0, p.Completed)
        Assert.AreEqual(0, p.Cancelled)
        Assert.AreEqual(1, p.Upcoming)
        Assert.AreEqual(0, p.Visits.Count)
        Assert.AreEqual(1, clients.Search("rhea", False).Single().Sessions, "The Clients list counts it too.")

        ' A cancelled booking is not a session; a completed one is, and it is a visit.
        Dim second = book(11) : Assert.IsTrue(second.Ok, second.Message)
        Assert.IsTrue(appts.Cancel(staff, second.Value.AppointmentId, "Client asked to cancel").Ok)
        Dim third = book(14) : Assert.IsTrue(third.Ok, third.Message)
        Scalar($"UPDATE appointments SET status = 'COMPLETED' WHERE appointment_id = {first.Value.AppointmentId}")
        p = clients.GetProfile(clientId)
        Assert.AreEqual(2, p.Sessions, "Completed + Pending")
        Assert.AreEqual(1, p.Completed)
        Assert.AreEqual(1, p.Cancelled)
        Assert.AreEqual(1, p.Upcoming)
        Assert.AreEqual(1, p.Visits.Count)
        Assert.AreEqual(tue.AddHours(10), p.Visits(0).StartAt)
        Assert.AreEqual(tue.AddHours(10).AddMinutes(solo.DurationMin), p.Visits(0).EndAt)
        Assert.AreEqual("Self-Love / Solo", p.Visits(0).PackageName)
        Assert.AreEqual(3, p.History.Count)
        Assert.AreEqual(2, clients.Search("rhea", False).Single().Sessions)
    End Sub

    <TestMethod>
    Public Sub PackageCards_OnRealServer_SeedPhotoRoundTrip_AndUpgradeFromV16()
        Assert.IsTrue(New ConnectionService(New ConfigStore(IO.Path.GetTempPath())).Install(_settings).Ok)
        Dim db As New Db(_settings)
        Dim catalog As New CatalogService(New CatalogRepository(db))
        Dim created = New SetupService(New StudioRepository(db)).Complete(New SetupInput With {
            .Profile = New StudioProfile With {.StudioName = "Harbor Light", .RefPrefix = "LS"}, .Hours = BusinessHour.Defaults(),
            .OwnerFullName = "Studio Owner", .OwnerUsername = "owner", .OwnerPassword = "lensync26", .OwnerPasswordConfirm = "lensync26"}).Value
        Dim owner As New SessionUser(created.UserId, "Studio Owner", "owner", UserRole.Owner, False)

        ' Seed: Self-Love / Solo as on the studio's poster.
        Dim solo = catalog.ListPackages(True).Single(Function(x) x.Name = "Self-Love / Solo")
        Assert.AreEqual(1, solo.PrintsIncluded)
        Assert.AreEqual(10, solo.EnhancedPhotos)
        Assert.IsTrue(solo.RawSoftcopy)
        Assert.IsFalse(solo.HasPhoto)

        ' Photo round trip; a later edit without a new photo keeps it; Remove photo clears it.
        Dim jpg As Byte()
        Using bmp As New Drawing.Bitmap(60, 80), ms As New IO.MemoryStream()
            bmp.Save(ms, Drawing.Imaging.ImageFormat.Jpeg)
            jpg = ms.ToArray()
        End Using
        solo.Photo = jpg : solo.PhotoChanged = True : solo.EnhancedPhotos = 12
        Assert.IsTrue(catalog.SavePackage(owner, solo).Ok)
        Dim again = catalog.ListPackages(True).Single(Function(x) x.Name = "Self-Love / Solo")
        Assert.IsTrue(again.HasPhoto)
        Assert.IsNull(again.Photo, "Lists never carry the photo itself.")
        Assert.AreEqual(12, again.EnhancedPhotos)
        CollectionAssert.AreEqual(jpg, catalog.GetPackagePhoto(again.PackageId))
        again.BasePrice = 320D
        Assert.IsTrue(catalog.SavePackage(owner, again).Ok)
        CollectionAssert.AreEqual(jpg, catalog.GetPackagePhoto(again.PackageId))
        Assert.AreEqual(1, catalog.ListPackagePhotos().Count)
        again.PhotoChanged = True : again.Photo = Nothing
        Assert.IsTrue(catalog.SavePackage(owner, again).Ok)
        Assert.IsNull(catalog.GetPackagePhoto(again.PackageId))

        ' Back to the v1.6 shape: no new columns; Self-Love at its old seed values, Birthday Treat edited by the Owner.
        Scalar("ALTER TABLE packages DROP COLUMN photo, DROP COLUMN raw_softcopy, DROP COLUMN enhanced_photos")
        Scalar("UPDATE packages SET base_price = 300.00, prints_included = 0 WHERE name = 'Self-Love / Solo'")
        Scalar("UPDATE packages SET prints_included = 0 WHERE name = 'Birthday Treat'")
        Dim repo As New SchemaRepository(db)
        Dim info = repo.Inspect()
        Assert.AreEqual(3, info.MissingColumns.Count)
        Assert.IsTrue(info.OnlyNeedsUpgrade)
        repo.Upgrade()
        Assert.AreEqual(0, repo.Inspect().MissingColumns.Count)
        Dim upgraded = catalog.ListPackages(True)
        Dim s2 = upgraded.Single(Function(x) x.Name = "Self-Love / Solo")
        Assert.AreEqual(1, s2.PrintsIncluded, "The untouched seed row gets its poster inclusions.")
        Assert.AreEqual(10, s2.EnhancedPhotos)
        Assert.IsTrue(s2.RawSoftcopy)
        Dim bt = upgraded.Single(Function(x) x.Name = "Birthday Treat")
        Assert.AreEqual(0, bt.EnhancedPhotos, "Other packages start with none.")
        Assert.IsTrue(bt.RawSoftcopy)
        Assert.AreEqual(7, upgraded.Count, "Nothing is deleted.")
    End Sub

    <TestMethod>
    Public Sub SlipTerms_OnRealServer_RoundTrip_AndUpgradeFromV16()
        Assert.IsTrue(New ConnectionService(New ConfigStore(IO.Path.GetTempPath())).Install(_settings).Ok)
        Dim db As New Db(_settings)
        Dim created = New SetupService(New StudioRepository(db)).Complete(New SetupInput With {
            .Profile = New StudioProfile With {.StudioName = "Harbor Light", .RefPrefix = "LS"}, .Hours = BusinessHour.Defaults(),
            .OwnerFullName = "Studio Owner", .OwnerUsername = "owner", .OwnerPassword = "lensync26", .OwnerPasswordConfirm = "lensync26"}).Value
        Dim owner As New SessionUser(created.UserId, "Studio Owner", "owner", UserRole.Owner, False)
        Dim studio As New StudioService(New StudioRepository(db))
        Assert.IsNull(studio.GetProfile().TermsText, "Setup leaves the terms NULL (standard text).")
        Assert.IsTrue(IsDBNull(Scalar("SELECT terms_text FROM studio_profile WHERE profile_id = 1")))

        Dim own = "1. Pay a ₱100 downpayment to book." & Environment.NewLine & "2. Be on time."
        Dim prof = studio.GetProfile()
        prof.TermsText = own
        Assert.IsTrue(studio.SaveProfile(owner, prof).Ok)
        Assert.AreEqual(own, studio.GetProfile().TermsText)
        StringAssert.Contains(CStr(Scalar("SELECT details FROM audit_log WHERE action = 'STUDIO_UPDATED' ORDER BY audit_id DESC LIMIT 1")), "own terms")
        prof.TermsText = StudioTerms.Standard
        Assert.IsTrue(studio.SaveProfile(owner, prof).Ok)
        Assert.IsTrue(IsDBNull(Scalar("SELECT terms_text FROM studio_profile WHERE profile_id = 1")), "The standard text is stored as NULL.")

        ' Back to the v1.6 shape: no terms_text. The upgrade adds it (NULL) and keeps the profile.
        Scalar("ALTER TABLE studio_profile DROP COLUMN terms_text")
        Dim repo As New SchemaRepository(db)
        Assert.IsTrue(repo.Inspect().MissingColumns.Contains("studio_profile.terms_text"))
        repo.Upgrade()
        Assert.AreEqual(0, repo.Inspect().MissingColumns.Count)
        Dim after = studio.GetProfile()
        Assert.AreEqual("Harbor Light", after.StudioName)
        Assert.IsNull(after.TermsText)
    End Sub

    <TestMethod>
    Public Sub V17Upgrade_TurnsConfirmedAndCheckedInIntoPending_ThenNarrowsTheEnums()
        Assert.IsTrue(New ConnectionService(New ConfigStore(IO.Path.GetTempPath())).Install(_settings).Ok)
        Dim db As New Db(_settings)
        Dim owner = New SetupService(New StudioRepository(db)).Complete(New SetupInput With {
            .Profile = New StudioProfile With {.StudioName = "Harbor Light", .RefPrefix = "LS"}, .Hours = BusinessHour.Defaults(),
            .OwnerFullName = "Studio Owner", .OwnerUsername = "owner", .OwnerPassword = "lensync26", .OwnerPasswordConfirm = "lensync26"}).Value
        Dim staff As New SessionUser(owner.UserId, "Front Desk", "staff", UserRole.Staff, False)
        Dim clock As New FixedClock(db.ServerNow())
        Dim tue = Bench.NextDow(clock.Now.Date.AddDays(3), DayOfWeek.Tuesday)
        Dim clientId = New ClientService(New ClientRepository(db)).Save(staff, New ClientInput With {.FullName = "Rhea Agustin", .Mobile = "09175550140"}).Value
        Dim appts As New AppointmentService(New AppointmentRepository(db), New CatalogRepository(db), New ClientRepository(db), clock)
        Dim solo = appts.ListPackages().Single(Function(p) p.Name = "Self-Love / Solo")
        Dim ids = {9, 11}.Select(Function(hh) appts.Create(staff, New AppointmentInput With {.ClientId = clientId, .PackageId = solo.PackageId, .PaxCount = 1, .StartAt = tue.AddHours(hh)}).Value.AppointmentId).ToArray()

        ' Put the database back into its v1.6 shape: wide ENUMs, one Confirmed and one Checked-in booking with their log rows.
        Const wide As String = "ENUM('PENDING','CONFIRMED','CHECKED_IN','COMPLETED','CANCELLED','RESCHEDULED')"
        Scalar($"ALTER TABLE appointments MODIFY COLUMN status {wide} NOT NULL DEFAULT 'PENDING'")
        Scalar($"ALTER TABLE appointment_status_log MODIFY COLUMN from_status {wide} NULL, MODIFY COLUMN to_status {wide} NOT NULL")
        Scalar($"UPDATE appointments SET status = 'CONFIRMED' WHERE appointment_id = {ids(0)}")
        Scalar($"UPDATE appointments SET status = 'CHECKED_IN' WHERE appointment_id = {ids(1)}")
        Scalar($"INSERT INTO appointment_status_log (appointment_id, from_status, to_status, changed_by) VALUES ({ids(0)}, 'PENDING', 'CONFIRMED', {owner.UserId})")
        Scalar($"INSERT INTO appointment_status_log (appointment_id, from_status, to_status, changed_by) VALUES ({ids(1)}, 'CONFIRMED', 'CHECKED_IN', {owner.UserId})")
        Dim logRows = Convert.ToInt64(Scalar("SELECT COUNT(*) FROM appointment_status_log"))

        ' Old rows already read as Pending before the upgrade.
        Assert.AreEqual(AppointmentStatus.Pending, appts.GetDetail(ids(1)).Status)

        Dim repo As New SchemaRepository(db)
        Dim info = repo.Inspect()
        Assert.AreEqual(3, info.OutdatedColumns.Count)
        Assert.IsTrue(info.OnlyNeedsUpgrade, "The connection probe upgrades this in place.")
        repo.Upgrade()

        Assert.AreEqual(0L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM appointments WHERE status <> 'PENDING'")))
        Assert.AreEqual(logRows, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM appointment_status_log")), "No log row is deleted.")
        Assert.AreEqual("Confirmed (before v1.7)", CStr(Scalar($"SELECT remark FROM appointment_status_log WHERE appointment_id = {ids(0)} ORDER BY log_id DESC LIMIT 1")))
        Assert.AreEqual("Checked in (before v1.7)", CStr(Scalar($"SELECT remark FROM appointment_status_log WHERE appointment_id = {ids(1)} ORDER BY log_id DESC LIMIT 1")))
        StringAssert.StartsWith(CStr(Scalar($"SELECT COLUMN_TYPE FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = '{_settings.Database}' AND TABLE_NAME = 'appointments' AND COLUMN_NAME = 'status'")),
                                "enum('PENDING','COMPLETED','CANCELLED','RESCHEDULED')")
        Dim after = repo.Inspect()
        Assert.AreEqual(0, after.OutdatedColumns.Count)
        Assert.IsFalse(after.OnlyNeedsUpgrade)

        ' The converted bookings still hold their time and can be completed or cancelled.
        Assert.IsTrue(appts.Cancel(staff, ids(0), "Client asked to cancel").Ok)
        Assert.AreEqual(AppointmentStatus.Pending, appts.GetDetail(ids(1)).Status)
    End Sub

End Class
