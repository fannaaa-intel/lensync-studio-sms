Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports MySqlConnector

Namespace Data

    ''' <summary>What the connection check found on the server.</summary>
    Public Class SchemaInfo
        Public Property ServerVersion As String = String.Empty
        Public Property DatabaseExists As Boolean
        Public Property TablesFound As Integer
        Public Property MissingTables As New List(Of String)
        ''' <summary>Tables LenSync doesn't own: the database belongs to another app (e.g. the billing app's lensync_db).</summary>
        Public Property ForeignTables As New List(Of String)
        Public Property HasActiveOwner As Boolean
        Public Property ServerNow As DateTime
        ''' <summary>Columns added after v1.3 that this database lacks, as "table.column".</summary>
        Public Property MissingColumns As New List(Of String)
        ''' <summary>v1.7: status columns that still allow the retired Confirmed / Checked-in codes, as "table.column".</summary>
        Public Property OutdatedColumns As New List(Of String)

        ''' <summary>
        ''' True when the database is LenSync's and is only behind by the v1.4 additions (a table and a column), so it
        ''' can be upgraded in place without the connection screen.
        ''' </summary>
        Public ReadOnly Property OnlyNeedsUpgrade As Boolean
            Get
                If Not DatabaseExists OrElse ForeignTables.Count > 0 Then Return False
                If MissingTables.Count = 0 AndAlso MissingColumns.Count = 0 AndAlso OutdatedColumns.Count = 0 Then Return False
                Return MissingTables.All(Function(t) SqlScripts.UpgradeTables.Contains(t, StringComparer.OrdinalIgnoreCase))
            End Get
        End Property
    End Class

    ''' <summary>Reads the database's shape and installs the embedded scripts. Talks to information_schema only.</summary>
    Public NotInheritable Class SchemaRepository

        Private ReadOnly _db As Db

        Public Sub New(db As Db)
            _db = db
        End Sub

        Public Function Inspect() As SchemaInfo
            Dim info As New SchemaInfo()
            Dim dbName = _db.Settings.Database
            Using conn = _db.Open(withDatabase:=False)
                info.ServerVersion = conn.ServerVersion
                Using cmd = Db.Command(conn, "SELECT NOW()")
                    info.ServerNow = Convert.ToDateTime(cmd.ExecuteScalar())
                End Using
                Using cmd = Db.Command(conn, "SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME = @d")
                    Db.Param(cmd, "@d", dbName)
                    info.DatabaseExists = Convert.ToInt32(cmd.ExecuteScalar()) > 0
                End Using
                Dim present As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
                If info.DatabaseExists Then
                    Using cmd = Db.Command(conn, "SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA = @d")
                        Db.Param(cmd, "@d", dbName)
                        Using r = cmd.ExecuteReader()
                            While r.Read()
                                present.Add(r.GetString(0))
                            End While
                        End Using
                    End Using
                End If
                info.TablesFound = SqlScripts.RequiredTables.Count(Function(t) present.Contains(t))
                info.MissingTables.AddRange(SqlScripts.RequiredTables.Where(Function(t) Not present.Contains(t)))
                Dim own As New HashSet(Of String)(SqlScripts.RequiredTables.Concat(SqlScripts.LegacyTables), StringComparer.OrdinalIgnoreCase)
                info.ForeignTables.AddRange(present.Where(Function(t) Not own.Contains(t)).OrderBy(Function(t) t))
                For Each c In SqlScripts.UpgradeColumns
                    If present.Contains(c.Table) AndAlso Not ColumnExists(conn, dbName, c.Table, c.Column) Then info.MissingColumns.Add(c.Table & "." & c.Column)
                Next
                For Each c In SqlScripts.UpgradeEnums
                    If present.Contains(c.Table) AndAlso EnumIsOutdated(conn, dbName, c.Table, c.Column) Then info.OutdatedColumns.Add(c.Table & "." & c.Column)
                Next
            End Using
            If info.DatabaseExists AndAlso info.MissingTables.Count = 0 AndAlso info.ForeignTables.Count = 0 AndAlso info.MissingColumns.Count = 0 AndAlso info.OutdatedColumns.Count = 0 Then
                Using conn = _db.Open()
                    info.HasActiveOwner = UserRepository.CountActiveOwners(conn, Nothing) > 0
                End Using
            End If
            Return info
        End Function

        ''' <summary>
        ''' Creates the database if needed, then runs the table part of schema.sql and seed.sql.
        ''' Every statement is idempotent (IF NOT EXISTS / INSERT IGNORE), so running it twice is harmless.
        ''' </summary>
        Public Sub Install()
            Dim dbName = _db.Settings.Database
            If Not Validators.IsValidDatabaseName(dbName) Then
                Throw New ArgumentException("The database name may only use letters, numbers and underscores.")
            End If
            ' Never add tables to a database another app owns (same-named tables like users/packages would clash).
            Dim existing = Inspect()
            If existing.ForeignTables.Count > 0 Then
                Throw New InvalidOperationException($"The database {dbName} belongs to another app. Choose a different database name.")
            End If
            Using conn = _db.Open(withDatabase:=False)
                ' Identifiers can't be parameters; the name was validated above.
                Using cmd = Db.Command(conn, "CREATE DATABASE IF NOT EXISTS `" & dbName & "` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci")
                    cmd.ExecuteNonQuery()
                End Using
            End Using
            Using conn = _db.Open()
                For Each stmt In SqlScripts.TableStatements(SqlScripts.ReadResource(SqlScripts.SchemaResource))
                    Using cmd = Db.Command(conn, stmt)
                        cmd.ExecuteNonQuery()
                    End Using
                Next
                ' Columns before the seed: seed.sql names the v1.7 package columns, which an older table lacks.
                AddMissingColumns(conn, dbName)
                For Each stmt In SqlScripts.TableStatements(SqlScripts.ReadResource(SqlScripts.SeedResource))
                    Using cmd = Db.Command(conn, stmt)
                        cmd.ExecuteNonQuery()
                    End Using
                Next
                NarrowStatusEnums(conn, dbName)
            End Using
        End Sub

        ''' <summary>
        ''' Brings a v1.3 database up to date: adds the new tables (CREATE TABLE IF NOT EXISTS) and columns. Never
        ''' drops or changes existing data. Needs CREATE and ALTER rights (root on XAMPP).
        ''' </summary>
        Public Sub Upgrade()
            Dim dbName = _db.Settings.Database
            Using conn = _db.Open()
                ' Columns first: the new tables' foreign keys only need users.user_id, but keep users complete before anything else.
                AddMissingColumns(conn, dbName)
                For Each stmt In SqlScripts.TableStatements(SqlScripts.ReadResource(SqlScripts.SchemaResource))
                    Using cmd = Db.Command(conn, stmt)
                        cmd.ExecuteNonQuery()
                    End Using
                Next
                NarrowStatusEnums(conn, dbName)
            End Using
        End Sub

        ''' <summary>
        ''' v1.7: turns Confirmed and Checked-in rows into Pending, then narrows the three status ENUMs to the four
        ''' statuses. The data step always runs first, so the ALTER never drops a value that is still in use.
        ''' </summary>
        Private Shared Sub NarrowStatusEnums(conn As MySqlConnection, dbName As String)
            Dim outdated = SqlScripts.UpgradeEnums.Where(Function(c) EnumIsOutdated(conn, dbName, c.Table, c.Column)).ToList()
            If outdated.Count = 0 Then Return
            For Each stmt In SqlScripts.RetireStatusStatements
                Using cmd = Db.Command(conn, stmt)
                    cmd.ExecuteNonQuery()
                End Using
            Next
            For Each c In outdated
                ' Identifiers and definitions come from the constant list above, never from input.
                Using cmd = Db.Command(conn, $"ALTER TABLE `{c.Table}` MODIFY COLUMN `{c.Column}` {c.Definition}")
                    cmd.ExecuteNonQuery()
                End Using
            Next
        End Sub

        Private Shared Function EnumIsOutdated(conn As MySqlConnection, dbName As String, table As String, column As String) As Boolean
            Using cmd = Db.Command(conn, "SELECT COLUMN_TYPE FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t AND COLUMN_NAME = @c")
                Db.Param(cmd, "@d", dbName)
                Db.Param(cmd, "@t", table)
                Db.Param(cmd, "@c", column)
                Dim type = Convert.ToString(cmd.ExecuteScalar()).ToUpperInvariant()
                Return SqlScripts.RetiredStatuses.Any(Function(code) type.Contains("'" & code & "'"))
            End Using
        End Function

        ' MySQL 8 has no ADD COLUMN IF NOT EXISTS, so check information_schema first (works on MariaDB too).
        Private Shared Sub AddMissingColumns(conn As MySqlConnection, dbName As String)
            For Each c In SqlScripts.UpgradeColumns
                If ColumnExists(conn, dbName, c.Table, c.Column) Then Continue For
                ' Identifiers come from the constant list above, never from input.
                Using cmd = Db.Command(conn, $"ALTER TABLE `{c.Table}` ADD COLUMN `{c.Column}` {c.Definition}")
                    cmd.ExecuteNonQuery()
                End Using
                ' One-time data steps tied to this new column (constant SQL, see SqlScripts.UpgradeFollowUps).
                Dim followUps As String() = Nothing
                If SqlScripts.UpgradeFollowUps.TryGetValue(c.Table & "." & c.Column, followUps) Then
                    For Each stmt In followUps
                        Using cmd = Db.Command(conn, stmt)
                            cmd.ExecuteNonQuery()
                        End Using
                    Next
                End If
            Next
        End Sub

        Private Shared Function ColumnExists(conn As MySqlConnection, dbName As String, table As String, column As String) As Boolean
            Using cmd = Db.Command(conn, "SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = @d AND TABLE_NAME = @t AND COLUMN_NAME = @c")
                Db.Param(cmd, "@d", dbName)
                Db.Param(cmd, "@t", table)
                Db.Param(cmd, "@c", column)
                Return Convert.ToInt32(cmd.ExecuteScalar()) > 0
            End Using
        End Function

    End Class

End Namespace
