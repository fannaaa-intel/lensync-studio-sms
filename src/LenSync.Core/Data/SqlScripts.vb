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
            ("studio_profile", "max_sessions_per_day", "TINYINT UNSIGNED NULL AFTER idle_lock_min")}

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
