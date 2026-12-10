Option Strict On
Option Explicit On
Option Infer On

Imports System.IO
Imports System.Reflection
Imports System.Text

Namespace Data

    ''' <summary>
    ''' The embedded <c>schema.sql</c> and <c>seed.sql</c>. The app runs only the part after the
    ''' <c>-- @@TABLES</c> marker, so the target database name comes from lensync.config, not from the file.
    ''' </summary>
    Public NotInheritable Class SqlScripts

        Private Sub New()
        End Sub

        Public Const SchemaResource As String = "LenSync.Core.schema.sql"
        Public Const SeedResource As String = "LenSync.Core.seed.sql"
        Public Const TablesMarker As String = "-- @@TABLES"

        ''' <summary>Tables a complete LenSync database has (PLAN.md §12, v1.2; password_resets since v1.4).</summary>
        Public Shared ReadOnly RequiredTables As String() = {
            "studio_profile", "business_hours", "closed_dates", "users", "clients", "packages", "addons",
            "appointments", "appointment_addons", "appointment_status_log", "audit_log", "ref_counters",
            "password_resets", "day_limits"}

        ''' <summary>
        ''' Tables older LenSync versions created that this one no longer uses (v1.5 dropped photographers). One may still
        ''' be in a database until migration 002 runs, so it counts as LenSync's own, never as another app's.
        ''' </summary>
        Public Shared ReadOnly LegacyTables As String() = {"photographers"}

        ''' <summary>Tables added after v1.3. A database missing only these is upgraded in place, not re-installed.</summary>
        Public Shared ReadOnly UpgradeTables As String() = {"password_resets", "day_limits"}

        ''' <summary>Columns added after v1.3, as (table, column, definition placed after the named column).</summary>
        Public Shared ReadOnly UpgradeColumns As (Table As String, Column As String, Definition As String)() = {
            ("users", "email", "VARCHAR(120) NULL AFTER full_name"),
            ("studio_profile", "max_sessions_per_day", "TINYINT UNSIGNED NULL AFTER idle_lock_min"),
            ("studio_profile", "terms_text", "TEXT NULL COMMENT 'v1.7: slip terms and conditions, NULL = the standard text' AFTER max_sessions_per_day"),
            ("packages", "enhanced_photos", "TINYINT UNSIGNED NOT NULL DEFAULT 0 COMMENT 'v1.7: edited photos included' AFTER prints_included"),
            ("packages", "raw_softcopy", "TINYINT(1) NOT NULL DEFAULT 1 COMMENT 'v1.7: 1 = soft copy of all raw photos' AFTER enhanced_photos"),
            ("packages", "photo", "MEDIUMBLOB NULL COMMENT 'v1.7: poster photo, JPEG or PNG, at most 1200 px and 1 MB' AFTER description")}

        ''' <summary>
        ''' Statements run once, right after a column in <see cref="UpgradeColumns"/> is added ("table.column" → SQL).
        ''' v1.7: the seeded Self-Love / Solo package gets its poster inclusions (1 printed copy, 10 enhanced photos),
        ''' but only while the row still has the original seed values, so an Owner's own edits are never overwritten.
        ''' </summary>
        Public Shared ReadOnly UpgradeFollowUps As New Dictionary(Of String, String())(StringComparer.OrdinalIgnoreCase) From {
            {"packages.enhanced_photos", {
                "UPDATE packages SET enhanced_photos = 10, prints_included = 1 " &
                "WHERE name = 'Self-Love / Solo' AND base_price = 300.00 AND duration_min = 15 AND pax_included = 1 " &
                "AND prints_included = 0 AND enhanced_photos = 0"}}}

        ''' <summary>v1.7: the four appointment statuses (Confirmed and Checked-in were folded into Pending).</summary>
        Public Const StatusEnum As String = "ENUM('PENDING','COMPLETED','CANCELLED','RESCHEDULED')"

        ''' <summary>Pre-v1.7 status codes. Rows that hold them are turned into PENDING before the ENUMs are narrowed.</summary>
        Public Shared ReadOnly RetiredStatuses As String() = {"CONFIRMED", "CHECKED_IN"}

        ''' <summary>Status columns narrowed in v1.7, as (table, column, full new definition).</summary>
        Public Shared ReadOnly UpgradeEnums As (Table As String, Column As String, Definition As String)() = {
            ("appointments", "status", StatusEnum & " NOT NULL DEFAULT 'PENDING'"),
            ("appointment_status_log", "from_status", StatusEnum & " NULL COMMENT 'NULL on create'"),
            ("appointment_status_log", "to_status", StatusEnum & " NOT NULL")}

        ''' <summary>
        ''' v1.7 data step, run before the ENUMs are narrowed (never deletes a row). A log entry that recorded a
        ''' Confirm or Check-in keeps what happened in its remark, so the history still reads sensibly.
        ''' </summary>
        Public Shared ReadOnly RetireStatusStatements As String() = {
            "UPDATE appointments SET status = 'PENDING' WHERE status IN ('CONFIRMED','CHECKED_IN')",
            "UPDATE appointment_status_log SET " &
            "remark = COALESCE(remark, CASE to_status WHEN 'CONFIRMED' THEN 'Confirmed (before v1.7)' ELSE 'Checked in (before v1.7)' END), " &
            "to_status = 'PENDING' WHERE to_status IN ('CONFIRMED','CHECKED_IN')",
            "UPDATE appointment_status_log SET from_status = 'PENDING' WHERE from_status IN ('CONFIRMED','CHECKED_IN')"}

        Public Shared Function ReadResource(name As String) As String
            Dim asm = GetType(SqlScripts).Assembly
            Using s = asm.GetManifestResourceStream(name)
                If s Is Nothing Then Throw New InvalidOperationException("Missing embedded script " & name & ".")
                Using r As New StreamReader(s, Encoding.UTF8)
                    Return r.ReadToEnd()
                End Using
            End Using
        End Function

        ''' <summary>Statements after the @@TABLES marker, one per entry, comments removed.</summary>
        Public Shared Function TableStatements(script As String) As List(Of String)
            Dim idx = script.IndexOf(TablesMarker, StringComparison.Ordinal)
            Dim body = If(idx >= 0, script.Substring(idx + TablesMarker.Length), script)
            Return SplitStatements(body)
        End Function

        ''' <summary>
        ''' Splits a script on semicolons at the end of a line, dropping whole-line <c>--</c> comments.
        ''' LenSync's own scripts never put a semicolon at a line end inside a string, so this is enough.
        ''' </summary>
        Public Shared Function SplitStatements(script As String) As List(Of String)
            Dim result As New List(Of String)
            Dim current As New StringBuilder()
            For Each rawLine In script.Replace(vbCrLf, vbLf).Split(ChrW(10))
                Dim line = rawLine.TrimEnd()
                If line.TrimStart().StartsWith("--", StringComparison.Ordinal) OrElse line.Trim().Length = 0 Then Continue For
                current.AppendLine(line)
                If line.EndsWith(";", StringComparison.Ordinal) Then
                    Dim stmt = current.ToString().Trim()
                    stmt = stmt.Substring(0, stmt.Length - 1).Trim()
                    If stmt.Length > 0 Then result.Add(stmt)
                    current.Clear()
                End If
            Next
            Dim tail = current.ToString().Trim()
            If tail.Length > 0 Then result.Add(tail)
            Return result
        End Function

    End Class

End Namespace
