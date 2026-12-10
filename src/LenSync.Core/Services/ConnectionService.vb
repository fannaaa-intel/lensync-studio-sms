Option Strict On
Option Explicit On
Option Infer On

Imports System.Net.Sockets
Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports MySqlConnector

Namespace Services

    Public Enum ConnectionState
        ''' <summary>Nothing answered at host:port.</summary>
        Unreachable
        ''' <summary>The server answered but refused the user name or password.</summary>
        AccessDenied
        ''' <summary>Any other error.</summary>
        Failed
        ''' <summary>Connected, but the database doesn't exist yet.</summary>
        DatabaseMissing
        ''' <summary>The database exists but some LenSync tables are missing.</summary>
        TablesMissing
        ''' <summary>The database holds another app's tables. LenSync won't touch it.</summary>
        ForeignDatabase
        ''' <summary>Everything is there, but no Owner yet: run the setup wizard.</summary>
        NeedsSetup
        ''' <summary>Ready to sign in.</summary>
        Ready
    End Enum

    ''' <summary>Result of <see cref="ConnectionService.Probe"/>, worded for the front desk.</summary>
    Public Class ConnectionProbe
        Public Property State As ConnectionState
        Public Property Title As String = String.Empty
        Public Property Detail As String = String.Empty
        Public Property ServerVersion As String = String.Empty
        Public Property ServerNow As DateTime?

        Public ReadOnly Property CanInstall As Boolean
            Get
                Return State = ConnectionState.DatabaseMissing OrElse State = ConnectionState.TablesMissing
            End Get
        End Property

        Public ReadOnly Property CanContinue As Boolean
            Get
                Return State = ConnectionState.NeedsSetup OrElse State = ConnectionState.Ready
            End Get
        End Property

        Public ReadOnly Property IsProblem As Boolean
            Get
                Return State = ConnectionState.Unreachable OrElse State = ConnectionState.AccessDenied OrElse State = ConnectionState.Failed OrElse State = ConnectionState.ForeignDatabase
            End Get
        End Property
    End Class

    ''' <summary>Tests the database connection, creates the tables on request and saves lensync.config.</summary>
    Public NotInheritable Class ConnectionService

        Private ReadOnly _store As ConfigStore

        Public Sub New(store As ConfigStore)
            _store = store
        End Sub

        Public ReadOnly Property Store As ConfigStore
            Get
                Return _store
            End Get
        End Property

        ''' <summary>Checks the fields before connecting. <see cref="Result.Field"/> names the bad input.</summary>
        Public Shared Function Validate(s As ConnectionSettings) As Result
            If String.IsNullOrWhiteSpace(s.Host) Then Return Result.Fail("Enter the server name or IP address.", "host")
            If s.Port < 1 OrElse s.Port > 65535 Then Return Result.Fail("Use a port between 1 and 65535 (XAMPP uses 3306).", "port")
            If Not Validators.IsValidDatabaseName(s.Database) Then Return Result.Fail("Use letters, numbers and underscores only.", "database")
            If String.IsNullOrWhiteSpace(s.User) Then Return Result.Fail("Enter the database user.", "user")
            Return Result.Success()
        End Function

        Public Function Probe(s As ConnectionSettings) As ConnectionProbe
            Dim where = $"{s.Host}:{s.Port}"
            Try
                Dim repo As New SchemaRepository(New Db(s))
                Dim info = repo.Inspect()
                If info.OnlyNeedsUpgrade Then
                    ' v1.3 → v1.4 (staff emails, reset codes): add them in place so nobody has to visit this screen.
                    Try
                        repo.Upgrade()
                        AppLog.Info("Database upgraded in place on " & s.Describe() & ".")
                        info = repo.Inspect()
                    Catch ex As Exception
                        AppLog.Error("The automatic database update failed.", ex)
                    End Try
                End If
                Dim p As New ConnectionProbe With {.ServerVersion = info.ServerVersion, .ServerNow = info.ServerNow}
                If info.ForeignTables.Count > 0 Then
                    p.State = ConnectionState.ForeignDatabase
                    p.Title = $"{s.Database} belongs to another app."
                    p.Detail = "It already has tables LenSync doesn't use (" & String.Join(", ", info.ForeignTables.Take(4)) &
                               If(info.ForeignTables.Count > 4, ", …", "") & "). LenSync won't change it. Use a different database name, like " &
                               ConnectionSettings.DefaultDatabase & "."
                ElseIf Not info.DatabaseExists Then
                    p.State = ConnectionState.DatabaseMissing
                    p.Title = $"Connected. The database {s.Database} doesn't exist yet."
                    p.Detail = "Choose Create tables to set it up now, or run schema.sql in phpMyAdmin (see README)."
                ElseIf info.OnlyNeedsUpgrade Then
                    p.State = ConnectionState.TablesMissing
                    p.Title = "Connected. The database needs a small update for this version."
                    p.Detail = $"LenSync adds the columns and tables this version needs and moves Confirmed and Checked-in appointments to Pending; nothing is deleted. Choose Create tables (user {s.User} must be allowed to change tables, like root on XAMPP)."
                ElseIf info.MissingTables.Count = SqlScripts.RequiredTables.Length Then
                    p.State = ConnectionState.TablesMissing
                    p.Title = $"Connected. {s.Database} is empty."
                    p.Detail = "Choose Create tables to add LenSync's tables and starting price list."
                ElseIf info.MissingTables.Count > 0 OrElse info.MissingColumns.Count > 0 OrElse info.OutdatedColumns.Count > 0 Then
                    p.State = ConnectionState.TablesMissing
                    p.Title = $"Connected, but {info.MissingTables.Count} table(s) are missing."
                    p.Detail = "Missing: " & String.Join(", ", info.MissingTables) & ". Create tables adds only what's missing."
                ElseIf Not info.HasActiveOwner Then
                    p.State = ConnectionState.NeedsSetup
                    p.Title = "Connected. The database is ready."
                    p.Detail = "No Owner account yet, so first-run setup comes next."
                Else
                    p.State = ConnectionState.Ready
                    p.Title = "Connected. Everything is ready."
                    p.Detail = $"Server {ShortVersion(info.ServerVersion)} · {s.Database}."
                End If
                Return p
            Catch ex As MySqlException When ex.ErrorCode = MySqlErrorCode.AccessDenied OrElse ex.ErrorCode = MySqlErrorCode.DatabaseAccessDenied
                Return New ConnectionProbe With {
                    .State = ConnectionState.AccessDenied,
                    .Title = $"The server at {where} refused user {s.User}.",
                    .Detail = "Check the user name and password. XAMPP's default is user root with no password."}
            Catch ex As Exception When IsUnreachable(ex)
                Return New ConnectionProbe With {
                    .State = ConnectionState.Unreachable,
                    .Title = $"Can't reach {where}.",
                    .Detail = "Check that MySQL is running in the XAMPP Control Panel on the server PC, the port is right, and both PCs are on the same network."}
            Catch ex As Exception
                AppLog.Error("Connection test failed.", ex)
                Return New ConnectionProbe With {
                    .State = ConnectionState.Failed,
                    .Title = "The connection test failed.",
                    .Detail = ex.Message}
            End Try
        End Function

        ''' <summary>Creates the database and tables. Needs a user allowed to CREATE (root on XAMPP).</summary>
        Public Function Install(s As ConnectionSettings) As Result
            Try
                Dim repo As New SchemaRepository(New Db(s))
                repo.Install()
                AppLog.Info("Database installed on " & s.Describe() & ".")
                Return Result.Success("Tables created and the starting price list added.")
            Catch ex As MySqlException When ex.ErrorCode = MySqlErrorCode.DatabaseAccessDenied OrElse ex.ErrorCode = MySqlErrorCode.TableAccessDenied OrElse ex.ErrorCode = MySqlErrorCode.AccessDenied
                Return Result.Fail($"User {s.User} isn't allowed to create tables. Sign in as root once, or run schema.sql in phpMyAdmin.")
            Catch ex As InvalidOperationException
                Return Result.Fail(ex.Message)
            Catch ex As Exception
                AppLog.Error("Database install failed.", ex)
                Return Result.Fail("Creating the tables failed: " & ex.Message)
            End Try
        End Function

        Public Function Load() As ConnectionSettings
            Return _store.Load()
        End Function

        Public Function Save(s As ConnectionSettings) As Result
            Try
                _store.Save(s)
                Return Result.Success()
            Catch ex As Exception
                AppLog.Error("lensync.config could not be saved.", ex)
                Return Result.Fail("The settings couldn't be saved to " & _store.FilePath & ". " & ex.Message)
            End Try
        End Function

        Private Shared Function IsUnreachable(ex As Exception) As Boolean
            Dim e As Exception = ex
            While e IsNot Nothing
                If TypeOf e Is SocketException OrElse TypeOf e Is TimeoutException Then Return True
                Dim m = TryCast(e, MySqlException)
                If m IsNot Nothing AndAlso m.ErrorCode = MySqlErrorCode.UnableToConnectToHost Then Return True
                e = e.InnerException
            End While
            Return False
        End Function

        Private Shared Function ShortVersion(v As String) As String
            If String.IsNullOrEmpty(v) Then Return "MySQL"
            Return If(v.IndexOf("MariaDB", StringComparison.OrdinalIgnoreCase) >= 0, "MariaDB " & v.Split("-"c)(0), "MySQL " & v)
        End Function

    End Class

End Namespace
