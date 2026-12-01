Option Strict On
Option Explicit On
Option Infer On

Imports System.IO
Imports System.Text

Namespace Common

    ''' <summary>
    ''' Plain-text error log in <c>%LocalAppData%\LenSync\logs</c>, one file per day.
    ''' Never pass passwords or connection strings here (CLAUDE.md).
    ''' </summary>
    Public NotInheritable Class AppLog

        Private Sub New()
        End Sub

        Private Shared ReadOnly Gate As New Object()

        Public Shared ReadOnly Property LogFolder As String
            Get
                Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LenSync", "logs")
            End Get
        End Property

        Public Shared Sub Info(message As String)
            Write("INFO ", message, Nothing)
        End Sub

        Public Shared Sub [Error](message As String, Optional ex As Exception = Nothing)
            Write("ERROR", message, ex)
        End Sub

        Private Shared Sub Write(level As String, message As String, ex As Exception)
            Try
                Dim sb As New StringBuilder()
                sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append(" ").Append(level).Append(" ").AppendLine(message)
                If ex IsNot Nothing Then sb.AppendLine(ex.ToString())
                SyncLock Gate
                    Directory.CreateDirectory(LogFolder)
                    File.AppendAllText(Path.Combine(LogFolder, "lensync-" & DateTime.Now.ToString("yyyyMMdd") & ".log"), sb.ToString(), Encoding.UTF8)
                End SyncLock
            Catch
                ' Logging must never take the app down.
            End Try
        End Sub

    End Class

End Namespace
