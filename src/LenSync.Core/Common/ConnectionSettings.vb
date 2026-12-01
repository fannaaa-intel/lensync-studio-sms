Option Strict On
Option Explicit On
Option Infer On

Imports MySqlConnector

Namespace Common

    ''' <summary>Where the studio database lives. Saved in <c>lensync.config</c> by <see cref="ConfigStore"/>.</summary>
    Public NotInheritable Class ConnectionSettings

        Public Const DefaultHost As String = "localhost"
        Public Const DefaultPort As Integer = 3306
        Public Const DefaultDatabase As String = "lensync_sms_db"
        Public Const DefaultUser As String = "root"

        Public Property Host As String = DefaultHost
        Public Property Port As Integer = DefaultPort
        Public Property Database As String = DefaultDatabase
        Public Property User As String = DefaultUser
        ''' <summary>Plain text in memory only. On disk it is DPAPI-encrypted.</summary>
        Public Property Password As String = String.Empty

        Public Function Clone() As ConnectionSettings
            Return DirectCast(MemberwiseClone(), ConnectionSettings)
        End Function

        ''' <summary>"localhost:3306 · lensync_sms_db", safe to show on screen (no user or password).</summary>
        Public Function Describe() As String
            Return $"{Host}:{Port} · {Database}"
        End Function

        ''' <summary>Builds the connection string. Pass <paramref name="withDatabase"/>=False to connect to the server only.</summary>
        Public Function BuildConnectionString(Optional withDatabase As Boolean = True) As String
            Dim b As New MySqlConnectionStringBuilder With {
                .Server = Host,
                .Port = CUInt(Port),
                .UserID = User,
                .Password = If(Password, String.Empty),
                .CharacterSet = "utf8mb4",
                .ConnectionTimeout = 8,
                .DefaultCommandTimeout = 30,
                .AllowPublicKeyRetrieval = True,
                .SslMode = MySqlSslMode.Preferred,
                .TreatTinyAsBoolean = True,
                .ConvertZeroDateTime = True
            }
            If withDatabase Then b.Database = Database
            Return b.ConnectionString
        End Function

    End Class

End Namespace
