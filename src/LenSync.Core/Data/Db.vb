Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports MySqlConnector

Namespace Data

    ''' <summary>
    ''' Opens MySqlConnector connections for the configured database. Every connection gets the same strict
    ''' session <c>sql_mode</c>, so XAMPP's lenient MariaDB behaves like MySQL 8 (VERIFY S2/R6).
    ''' All SQL in LenSync is parameterized; use <see cref="Param"/> to add values.
    ''' </summary>
    Public NotInheritable Class Db

        Public Const SessionSqlMode As String =
            "STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION"

        Private ReadOnly _settings As ConnectionSettings

        Public Sub New(settings As ConnectionSettings)
            If settings Is Nothing Then Throw New ArgumentNullException(NameOf(settings))
            _settings = settings.Clone()
        End Sub

        Public ReadOnly Property Settings As ConnectionSettings
            Get
                Return _settings.Clone()
            End Get
        End Property

        ''' <summary>Opens a connection to the configured database (or to the server only).</summary>
        Public Function Open(Optional withDatabase As Boolean = True) As MySqlConnection
            Dim conn As New MySqlConnection(_settings.BuildConnectionString(withDatabase))
            Try
                conn.Open()
                Using cmd As New MySqlCommand("SET SESSION sql_mode = '" & SessionSqlMode & "'", conn)
                    cmd.ExecuteNonQuery()
                End Using
                Return conn
            Catch
                conn.Dispose()
                Throw
            End Try
        End Function

        ''' <summary>Runs <paramref name="work"/> inside one transaction; commits on success, rolls back on any error.</summary>
        Public Sub InTransaction(work As Action(Of MySqlConnection, MySqlTransaction))
            Using conn = Open()
                Using tx = conn.BeginTransaction()
                    Try
                        work(conn, tx)
                        tx.Commit()
                    Catch
                        Try
                            tx.Rollback()
                        Catch
                            ' The original error matters more than a failed rollback.
                        End Try
                        Throw
                    End Try
                End Using
            End Using
        End Sub

        Public Function InTransaction(Of T)(work As Func(Of MySqlConnection, MySqlTransaction, T)) As T
            Dim result As T = Nothing
            InTransaction(Sub(conn As MySqlConnection, tx As MySqlTransaction) result = work(conn, tx))
            Return result
        End Function

        ''' <summary>Creates a command bound to a connection and (optionally) a transaction.</summary>
        Public Shared Function Command(conn As MySqlConnection, sql As String, Optional tx As MySqlTransaction = Nothing) As MySqlCommand
            Return New MySqlCommand(sql, conn, tx)
        End Function

        ''' <summary>Adds a parameter; Nothing becomes SQL NULL.</summary>
        Public Shared Sub Param(cmd As MySqlCommand, name As String, value As Object)
            cmd.Parameters.AddWithValue(name, If(value, DBNull.Value))
        End Sub

        ''' <summary>Runs one write plus its audit row in a transaction. <paramref name="audit"/> may be Nothing.</summary>
        Public Sub WriteWithAudit(write As Action(Of MySqlConnection, MySqlTransaction), audit As Models.AuditEntry)
            InTransaction(Sub(conn As MySqlConnection, tx As MySqlTransaction)
                              write(conn, tx)
                              If audit IsNot Nothing Then AuditRepository.Insert(conn, tx, audit)
                          End Sub)
        End Sub

        ''' <summary>Escapes % _ and \ so user text is matched literally inside LIKE '%…%'.</summary>
        Public Shared Function LikeContains(text As String) As String
            Dim t = If(text, String.Empty).Replace("\", "\\").Replace("%", "\%").Replace("_", "\_")
            Return "%" & t & "%"
        End Function

        ''' <summary>The server's current time, used to keep every PC's clock in step (VERIFY R12).</summary>
        Public Function ServerNow() As DateTime
            Using conn = Open(withDatabase:=False)
                Using cmd = Command(conn, "SELECT NOW()")
                    Return Convert.ToDateTime(cmd.ExecuteScalar())
                End Using
            End Using
        End Function

        ' ---------------------------------------------------------------- reader helpers
        Public Shared Function GetString(r As MySqlDataReader, column As String) As String
            Dim i = r.GetOrdinal(column)
            Return If(r.IsDBNull(i), Nothing, r.GetString(i))
        End Function

        Public Shared Function GetInt(r As MySqlDataReader, column As String) As Integer
            Dim i = r.GetOrdinal(column)
            Return If(r.IsDBNull(i), 0, Convert.ToInt32(r.GetValue(i)))
        End Function

        Public Shared Function GetNullableInt(r As MySqlDataReader, column As String) As Integer?
            Dim i = r.GetOrdinal(column)
            If r.IsDBNull(i) Then Return Nothing
            Return Convert.ToInt32(r.GetValue(i))
        End Function

        Public Shared Function GetBool(r As MySqlDataReader, column As String) As Boolean
            Dim i = r.GetOrdinal(column)
            Return Not r.IsDBNull(i) AndAlso Convert.ToBoolean(r.GetValue(i))
        End Function

        Public Shared Function GetDateTime(r As MySqlDataReader, column As String) As DateTime?
            Dim i = r.GetOrdinal(column)
            If r.IsDBNull(i) Then Return Nothing
            Return r.GetDateTime(i)
        End Function

        Public Shared Function GetTime(r As MySqlDataReader, column As String) As TimeSpan?
            Dim i = r.GetOrdinal(column)
            If r.IsDBNull(i) Then Return Nothing
            Return r.GetTimeSpan(i)
        End Function

    End Class

End Namespace
