Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports MySqlConnector

Namespace Data

    ''' <summary>What the connection test found on the server.</summary>
    Public Class SchemaInfo
        Public Property ServerVersion As String = String.Empty
        Public Property DatabaseExists As Boolean
        Public Property TablesFound As Integer
        Public Property MissingTables As New List(Of String)
        ''' <summary>Tables LenSync doesn't own: the database belongs to another app (e.g. the billing app's lensync_db).</summary>
        Public Property ForeignTables As New List(Of String)
        Public Property HasActiveOwner As Boolean
        Public Property ServerNow As DateTime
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
                Dim own As New HashSet(Of String)(SqlScripts.RequiredTables, StringComparer.OrdinalIgnoreCase)
                info.ForeignTables.AddRange(present.Where(Function(t) Not own.Contains(t)).OrderBy(Function(t) t))
            End Using
            If info.DatabaseExists AndAlso info.MissingTables.Count = 0 AndAlso info.ForeignTables.Count = 0 Then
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
                For Each stmt In SqlScripts.TableStatements(SqlScripts.ReadResource(SqlScripts.SeedResource))
                    Using cmd = Db.Command(conn, stmt)
                        cmd.ExecuteNonQuery()
                    End Using
                Next
            End Using
        End Sub

    End Class

End Namespace
