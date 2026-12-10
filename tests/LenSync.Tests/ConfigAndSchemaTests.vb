Option Strict On
Option Explicit On
Option Infer On

Imports System.IO
Imports System.Text.RegularExpressions
Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models
Imports Microsoft.VisualStudio.TestTools.UnitTesting

<TestClass>
Public Class ConfigStoreTests

    Private _folder As String

    <TestInitialize>
    Public Sub Setup()
        _folder = Path.Combine(Path.GetTempPath(), "lensync-test-" & Guid.NewGuid().ToString("N"))
    End Sub

    <TestCleanup>
    Public Sub Cleanup()
        If Directory.Exists(_folder) Then Directory.Delete(_folder, True)
    End Sub

    <TestMethod>
    Public Sub NoFile_LoadsNothing()
        Assert.IsNull(New ConfigStore(_folder).Load())
    End Sub

    <TestMethod>
    Public Sub RoundTrip_KeepsValues_AndNeverStoresPlainPassword()
        Dim store As New ConfigStore(_folder)
        Dim secret = "S3cret-pass!" & Guid.NewGuid().ToString("N").Substring(0, 6)
        store.Save(New ConnectionSettings With {.Host = "192.168.1.10", .Port = 3307, .Database = "lensync_sms_db", .User = "lensync_app", .Password = secret})
        Dim raw = File.ReadAllText(store.FilePath)
        Assert.IsFalse(raw.Contains(secret), "The password must be DPAPI-encrypted on disk.")
        StringAssert.Contains(raw, "dpapi-machine")
        Dim back = store.Load()
        Assert.AreEqual("192.168.1.10", back.Host)
        Assert.AreEqual(3307, back.Port)
        Assert.AreEqual("lensync_sms_db", back.Database)
        Assert.AreEqual("lensync_app", back.User)
        Assert.AreEqual(secret, back.Password)
    End Sub

    <TestMethod>
    Public Sub EmptyPassword_RoundTrips()
        Dim store As New ConfigStore(_folder)
        store.Save(New ConnectionSettings With {.Password = ""})
        Assert.AreEqual(String.Empty, store.Load().Password)
    End Sub

    <TestMethod>
    Public Sub CorruptFile_LoadsNothing()
        Directory.CreateDirectory(_folder)
        File.WriteAllText(Path.Combine(_folder, ConfigStore.FileName), "<not xml")
        Assert.IsNull(New ConfigStore(_folder).Load())
    End Sub

    <TestMethod>
    Public Sub Describe_ShowsNoSecrets()
        Dim s As New ConnectionSettings With {.Host = "srv", .Port = 3306, .Database = "lensync_sms_db", .User = "root", .Password = "pw123456"}
        Assert.AreEqual("srv:3306 · lensync_sms_db", s.Describe())
    End Sub

End Class

<TestClass>
Public Class SchemaScriptTests

    Private Shared ReadOnly Schema As String = SqlScripts.ReadResource(SqlScripts.SchemaResource)
    Private Shared ReadOnly Seed As String = SqlScripts.ReadResource(SqlScripts.SeedResource)

    <TestMethod>
    Public Sub Schema_CreatesEveryRequiredTable()
        For Each t In SqlScripts.RequiredTables
            StringAssert.Contains(Schema, "CREATE TABLE IF NOT EXISTS " & t & " (", t)
        Next
        Assert.AreEqual(SqlScripts.RequiredTables.Length, Regex.Matches(Schema, "CREATE TABLE").Count)
    End Sub

    <TestMethod>
    Public Sub Schema_OneStudio_NoSets_NoNoShow()
        Dim lower = Schema.ToLowerInvariant()
        Assert.IsFalse(lower.Contains("studio_sets"), "v1.2: no studio sets.")
        Assert.IsFalse(lower.Contains("set_id"), "v1.2: no set_id.")
        Assert.IsFalse(lower.Contains("no_show"), "v1.2: no No-show status.")
    End Sub

    <TestMethod>
    Public Sub Schema_NoPhotographers_ButAnOldTableIsStillOurs()
        Dim tables = String.Join(Environment.NewLine, SqlScripts.TableStatements(Schema)).ToLowerInvariant()
        Assert.IsFalse(tables.Contains("photographer"), "v1.5: no photographers table or column.")
        CollectionAssert.DoesNotContain(SqlScripts.RequiredTables, "photographers")
        CollectionAssert.Contains(SqlScripts.LegacyTables, "photographers", "A database not yet migrated must not look like another app's.")
    End Sub

    <TestMethod>
    Public Sub Schema_StatusEnum_MatchesModel()
        Dim m = Regex.Match(Schema, "status\s+ENUM\(([^)]*)\)")
        Assert.IsTrue(m.Success)
        Dim values = m.Groups(1).Value.Split(","c).Select(Function(v) v.Trim().Trim("'"c)).ToArray()
        Dim expected = [Enum].GetValues(GetType(AppointmentStatus)).Cast(Of AppointmentStatus)().Select(Function(s) StatusCodes.ToDb(s)).ToArray()
        CollectionAssert.AreEqual(expected, values)
    End Sub

    <TestMethod>
    Public Sub Schema_EveryTableUsesPortableCollation()
        Dim tables = Regex.Matches(Schema, "\) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;").Count
        Assert.AreEqual(SqlScripts.RequiredTables.Length, tables)
        Assert.IsFalse(Schema.Contains("0900_ai_ci"), "MySQL-8-only collation would break restores on MariaDB.")
    End Sub

    <TestMethod>
    Public Sub Schema_NoTimestampColumns()
        Assert.IsFalse(Regex.IsMatch(Schema, "\sTIMESTAMP\b"), "Use DATETIME (VERIFY S13).")
    End Sub

    <TestMethod>
    Public Sub TableStatements_SkipDatabaseHeader()
        Dim stmts = SqlScripts.TableStatements(Schema)
        Assert.AreEqual(SqlScripts.RequiredTables.Length, stmts.Count)
        Assert.IsTrue(stmts.All(Function(s) s.StartsWith("CREATE TABLE", StringComparison.Ordinal)))
        Assert.IsFalse(stmts.Any(Function(s) s.Contains("USE lensync_sms_db")))
        Assert.IsFalse(stmts.Any(Function(s) s.TrimEnd().EndsWith(";")))
    End Sub

    <TestMethod>
    Public Sub Seed_HasSevenPackagesAndSevenAddons()
        Dim stmts = SqlScripts.TableStatements(Seed)
        Assert.AreEqual(2, stmts.Count)
        Assert.AreEqual(7, Regex.Matches(stmts(0), "^\s*\('", RegexOptions.Multiline).Count)
        Assert.AreEqual(7, Regex.Matches(stmts(1), "^\s*\('", RegexOptions.Multiline).Count)
        StringAssert.Contains(stmts(0), "'Family / Barkada', 'Family', 800.00, 30, 4, 6")
    End Sub

    <TestMethod>
    Public Sub SplitStatements_HandlesCommentsAndTail()
        Dim s = SqlScripts.SplitStatements("-- note" & vbLf & "SELECT 1;" & vbLf & vbLf & "SELECT" & vbLf & " 2;" & vbLf & "SELECT 3")
        CollectionAssert.AreEqual({"SELECT 1", "SELECT" & vbCrLf & " 2", "SELECT 3"}, s)
    End Sub

    <TestMethod>
    Public Sub StatusCodes_RoundTrip()
        For Each s In [Enum].GetValues(GetType(AppointmentStatus)).Cast(Of AppointmentStatus)()
            Assert.AreEqual(s, StatusCodes.FromDb(StatusCodes.ToDb(s)))
        Next
        CollectionAssert.AreEqual({AppointmentStatus.Pending}, StatusCodes.Active)
    End Sub

    <TestMethod>
    Public Sub StatusCodes_RetiredCodesReadAsPending()
        ' v1.7: an unmigrated database or an older backup may still hold these.
        Assert.AreEqual(AppointmentStatus.Pending, StatusCodes.FromDb("CONFIRMED"))
        Assert.AreEqual(AppointmentStatus.Pending, StatusCodes.FromDb("checked_in"))
        Assert.ThrowsException(Of ArgumentOutOfRangeException)(Function() StatusCodes.FromDb("NO_SHOW"))
    End Sub

    <TestMethod>
    Public Sub Schema_StatusEnumsHoldOnlyTheFourStatuses()
        Dim schema = SqlScripts.ReadResource(SqlScripts.SchemaResource)
        StringAssert.Contains(schema, SqlScripts.StatusEnum)
        Assert.IsFalse(schema.Contains("CONFIRMED") OrElse schema.Contains("CHECKED_IN"), "schema.sql still lists a retired status.")
        Assert.AreEqual(3, SqlScripts.UpgradeEnums.Length)
        For Each c In SqlScripts.UpgradeEnums
            StringAssert.StartsWith(c.Definition, SqlScripts.StatusEnum)
        Next
        ' The data step runs before the ALTERs and only ever UPDATEs (never deletes).
        Assert.IsTrue(SqlScripts.RetireStatusStatements.All(Function(s) s.StartsWith("UPDATE ", StringComparison.Ordinal)))
    End Sub

End Class
