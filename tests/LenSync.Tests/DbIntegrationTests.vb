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
        Dim nico = studio.SavePhotographer(owner, New Photographer With {.FullName = "Nico Reyes"})
        Assert.IsTrue(studio.SetPhotographerActive(owner, nico.Value, False).Ok)
        Assert.AreEqual(0, studio.ListPhotographers(False).Count)

        ' Every change left an audit row with the user who made it.
        Assert.AreEqual(2L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'CLIENT_CREATED'")))
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'CLIENT_ARCHIVED' AND user_id IS NOT NULL")))
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'PACKAGE_DEACTIVATED'")))
        Assert.AreEqual(1L, Convert.ToInt64(Scalar("SELECT COUNT(*) FROM audit_log WHERE action = 'CLOSED_DATE_REMOVED'")))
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

End Class
