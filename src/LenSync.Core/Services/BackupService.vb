Option Strict On
Option Explicit On
Option Infer On

Imports System.Diagnostics
Imports System.Globalization
Imports System.IO
Imports System.Text
Imports System.Threading.Tasks
Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>Result of running an external program.</summary>
    Public Class ProcessOutcome
        Public Property ExitCode As Integer
        Public Property StdErr As String = String.Empty
        Public Property TimedOut As Boolean
    End Class

    ''' <summary>Runs mysqldump / mysql. Faked in unit tests.</summary>
    Public Interface IProcessRunner
        ''' <param name="stdinFile">A file streamed to the program's standard input (restore), or Nothing.</param>
        Function Run(exePath As String, arguments As String, stdinFile As String, timeoutMs As Integer) As ProcessOutcome
    End Interface

    ''' <summary>Starts the program without a console window and collects its error output.</summary>
    Public NotInheritable Class ProcessRunner
        Implements IProcessRunner

        Public Function Run(exePath As String, arguments As String, stdinFile As String, timeoutMs As Integer) As ProcessOutcome Implements IProcessRunner.Run
            Dim psi As New ProcessStartInfo(exePath, arguments) With {
                .UseShellExecute = False, .CreateNoWindow = True,
                .RedirectStandardError = True, .RedirectStandardOutput = True,
                .RedirectStandardInput = stdinFile IsNot Nothing,
                .WorkingDirectory = Path.GetDirectoryName(exePath)}
            Dim err As New StringBuilder()
            Using p As New Process With {.StartInfo = psi}
                AddHandler p.ErrorDataReceived, Sub(s, e) If e.Data IsNot Nothing Then SyncLock err : err.AppendLine(e.Data) : End SyncLock
                AddHandler p.OutputDataReceived, Sub(s, e) Return
                p.Start()
                p.BeginErrorReadLine()
                p.BeginOutputReadLine()
                Dim feed As Task = Nothing
                If stdinFile IsNot Nothing Then
                    feed = Task.Run(Sub()
                                        Try
                                            Using src = File.OpenRead(stdinFile)
                                                src.CopyTo(p.StandardInput.BaseStream)
                                            End Using
                                        Catch ex As IOException
                                            ' The program stopped reading (it failed); its error output says why.
                                        Finally
                                            Try
                                                p.StandardInput.Close()
                                            Catch
                                            End Try
                                        End Try
                                    End Sub)
                End If
                Dim finished = p.WaitForExit(timeoutMs)
                If Not finished Then
                    Try
                        p.Kill()
                    Catch
                    End Try
                    Return New ProcessOutcome With {.ExitCode = -1, .TimedOut = True, .StdErr = err.ToString()}
                End If
                p.WaitForExit()   ' flush the async readers
                If feed IsNot Nothing Then feed.Wait(5000)
                Return New ProcessOutcome With {.ExitCode = p.ExitCode, .StdErr = err.ToString()}
            End Using
        End Function

    End Class

    ''' <summary>
    ''' Backup and restore (PLAN.md §6.7), Owner only. Uses XAMPP's mysqldump.exe and mysql.exe (found at
    ''' C:\xampp\mysql\bin, or a folder the Owner chooses), so it runs on the PC that hosts the database
    ''' (VERIFY R13). Files are timestamped .sql dumps of the LenSync database only. The password goes to the tools
    ''' in a temporary option file that is deleted straight after, never on the command line. A restore checks the
    ''' file is a LenSync dump and makes a safety backup first. The Owner is reminded after 7 days without one.
    ''' </summary>
    Public NotInheritable Class BackupService

        Public Const DefaultToolsFolder As String = "C:\xampp\mysql\bin"
        Public Const DumpExe As String = "mysqldump.exe"
        Public Const ClientExe As String = "mysql.exe"
        Public Const ReminderDays As Integer = 7
        Public Const TimeoutMs As Integer = 10 * 60 * 1000
        ''' <summary>Tables every LenSync dump must create; anything else is refused on restore.</summary>
        Public Shared ReadOnly RequiredTables As String() = {"studio_profile", "users", "clients", "appointments", "audit_log"}

        Private Shared ReadOnly Inv As CultureInfo = CultureInfo.InvariantCulture

        Private ReadOnly _connection As ConnectionSettings
        Private ReadOnly _studio As IStudioSettingsRepository
        Private ReadOnly _config As ConfigStore
        Private ReadOnly _runner As IProcessRunner
        Private ReadOnly _audit As IAuditService
        Private ReadOnly _clock As IClock

        Public Sub New(connection As ConnectionSettings, studio As IStudioSettingsRepository, config As ConfigStore,
                       runner As IProcessRunner, audit As IAuditService, Optional timeSource As IClock = Nothing)
            _connection = connection.Clone()
            _studio = studio
            _config = config
            _runner = runner
            _audit = audit
            _clock = If(timeSource, Common.Clock.Current)
        End Sub

        ' ---------------------------------------------------------------- pure rules
        Public Shared Function IsDue(lastBackupAt As DateTime?, now As DateTime) As Boolean
            Return Not lastBackupAt.HasValue OrElse (now - lastBackupAt.Value).TotalDays >= ReminderDays
        End Function

        ''' <summary>"lensync_sms_db_2026-12-02_1430.sql", or "..._1430_before-restore.sql".</summary>
        Public Shared Function FileNameFor(databaseName As String, at As DateTime, Optional suffix As String = Nothing) As String
            Return $"{databaseName}_{at.ToString("yyyy-MM-dd_HHmm", Inv)}{If(String.IsNullOrEmpty(suffix), "", "_" & suffix)}.sql"
        End Function

        Public Shared ReadOnly Property DefaultBackupFolder As String
            Get
                Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "LenSync Backups")
            End Get
        End Property

        ''' <summary>The [client] option file for mysqldump / mysql. Quoted, with \ and " escaped.</summary>
        Public Shared Function OptionFileText(c As ConnectionSettings) As String
            Dim q = Function(s As String) """" & If(s, String.Empty).Replace("\", "\\").Replace("""", "\""") & """"
            Return "[client]" & vbLf &
                   "host=" & q(c.Host) & vbLf &
                   "port=" & c.Port.ToString(Inv) & vbLf &
                   "user=" & q(c.User) & vbLf &
                   "password=" & q(c.Password) & vbLf
        End Function

        ''' <summary>mysqldump arguments: the option file must come first. One database, consistent snapshot, UTF-8.</summary>
        Public Shared Function DumpArguments(optionFile As String, databaseName As String, resultFile As String) As String
            Return $"--defaults-extra-file=""{optionFile}"" --single-transaction --add-drop-table --default-character-set=utf8mb4 " &
                   $"--result-file=""{resultFile}"" {databaseName}"
        End Function

        Public Shared Function RestoreArguments(optionFile As String, databaseName As String) As String
            Return $"--defaults-extra-file=""{optionFile}"" --default-character-set=utf8mb4 {databaseName}"
        End Function

        ''' <summary>The folder that has both tools: the saved one, else XAMPP's default. Nothing when neither has them.</summary>
        Public Shared Function ResolveToolsFolder(saved As String) As String
            For Each candidate In ToolsCandidates(saved)
                If String.IsNullOrWhiteSpace(candidate) Then Continue For
                Try
                    If File.Exists(Path.Combine(candidate, DumpExe)) AndAlso File.Exists(Path.Combine(candidate, ClientExe)) Then Return candidate
                Catch ex As ArgumentException
                    ' A malformed saved path: try the next place.
                End Try
            Next
            Return Nothing
        End Function

        ''' <summary>
        ''' v1.7: there is no XAMPP folder setting any more, so the tools are found by themselves: a folder saved by an
        ''' older version, C:\xampp, \xampp on the other fixed drives, then the folder of the running MariaDB server.
        ''' </summary>
        Private Shared Iterator Function ToolsCandidates(saved As String) As IEnumerable(Of String)
            Yield saved
            Yield DefaultToolsFolder
            Dim drives As DriveInfo() = {}
            Try
                drives = DriveInfo.GetDrives()
            Catch ex As IOException
            Catch ex As UnauthorizedAccessException
            End Try
            For Each d In drives
                Dim ready = False
                Try
                    ready = d.DriveType = DriveType.Fixed AndAlso d.IsReady
                Catch ex As IOException
                End Try
                If ready Then Yield Path.Combine(d.RootDirectory.FullName, "xampp", "mysql", "bin")
            Next
            For Each name In {"mysqld", "mariadbd"}
                Dim procs As Process() = {}
                Try
                    procs = Process.GetProcessesByName(name)
                Catch ex As InvalidOperationException
                End Try
                For Each p In procs
                    Dim folder As String = Nothing
                    Try
                        folder = Path.GetDirectoryName(p.MainModule.FileName)
                    Catch ex As Exception When TypeOf ex Is ComponentModel.Win32Exception OrElse TypeOf ex Is InvalidOperationException OrElse TypeOf ex Is NotSupportedException
                        ' A service run by another account can't be read: skip it.
                    Finally
                        p.Dispose()
                    End Try
                    If folder IsNot Nothing Then Yield folder
                Next
            Next
        End Function

        ''' <summary>A file can be restored only if it is a mysqldump of LenSync's tables (never another app's database).</summary>
        Public Shared Function CheckDumpFile(filePath As String) As Result
            If String.IsNullOrWhiteSpace(filePath) OrElse Not File.Exists(filePath) Then Return Result.Fail("That file doesn't exist any more.")
            If Not String.Equals(Path.GetExtension(filePath), ".sql", StringComparison.OrdinalIgnoreCase) Then Return Result.Fail("Choose a .sql backup file made by LenSync.")
            If New FileInfo(filePath).Length = 0 Then Return Result.Fail("That backup file is empty.")
            Dim found As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            Dim completed = False
            Using reader As New StreamReader(filePath, Encoding.UTF8, True)
                Dim line As String = reader.ReadLine()
                While line IsNot Nothing
                    If line.StartsWith("CREATE TABLE `", StringComparison.OrdinalIgnoreCase) Then
                        Dim name = line.Substring(14)
                        Dim tick = name.IndexOf("`"c)
                        If tick > 0 Then found.Add(name.Substring(0, tick))
                    ElseIf line.StartsWith("-- Dump completed", StringComparison.Ordinal) Then
                        completed = True
                    End If
                    line = reader.ReadLine()
                End While
            End Using
            Dim missing = RequiredTables.Where(Function(t) Not found.Contains(t)).ToList()
            If missing.Count > 0 Then Return Result.Fail("That file isn't a LenSync backup (it doesn't have the " & String.Join(", ", missing) & " table" & If(missing.Count = 1, "", "s") & ").")
            If Not completed Then Return Result.Fail("That backup file is incomplete: the dump didn't finish. Choose another file.")
            Return Result.Success()
        End Function

        ' ---------------------------------------------------------------- settings and status
        Public Function LoadSettings() As BackupSettings
            Dim s = _config.LoadBackupSettings()
            If String.IsNullOrWhiteSpace(s.BackupFolder) Then s.BackupFolder = DefaultBackupFolder
            Return s
        End Function

        Public Function SaveSettings(session As SessionUser, settings As BackupSettings) As Result
            Dim allowed = Permissions.Check(session, Permission.BackupRestore)
            If Not allowed.Ok Then Return allowed
            If Not String.IsNullOrWhiteSpace(settings.ToolsFolder) AndAlso ResolveToolsFolder(settings.ToolsFolder) <> settings.ToolsFolder Then
                Return Result.Fail($"That folder doesn't have {DumpExe} and {ClientExe}. Choose the bin folder inside XAMPP's mysql folder.", "tools")
            End If
            If String.IsNullOrWhiteSpace(settings.BackupFolder) Then Return Result.Fail("Choose a folder for the backup files.", "folder")
            _config.SaveBackupSettings(settings)
            Return Result.Success("Backup folders saved.")
        End Function

        Public Function GetStatus(session As SessionUser) As Result(Of BackupStatus)
            Dim allowed = Permissions.Check(session, Permission.BackupRestore)
            If Not allowed.Ok Then Return Result(Of BackupStatus).Fail(allowed.Message)
            Dim s = LoadSettings()
            Dim tools = ResolveToolsFolder(s.ToolsFolder)
            Dim profile = _studio.GetProfile()
            Dim last = If(profile Is Nothing, CType(Nothing, DateTime?), profile.LastBackupAt)
            Dim status As New BackupStatus With {
                .ToolsFolder = If(tools, If(s.ToolsFolder, DefaultToolsFolder)), .ToolsFound = tools IsNot Nothing,
                .BackupFolder = s.BackupFolder, .LastBackupAt = last, .IsDue = IsDue(last, _clock.Now)}
            status.Files.AddRange(ListFiles(s.BackupFolder))
            Return Result(Of BackupStatus).Success(status)
        End Function

        ''' <summary>The .sql files in the backup folder, newest first.</summary>
        Public Shared Function ListFiles(folder As String) As List(Of BackupFile)
            Dim list As New List(Of BackupFile)
            If String.IsNullOrWhiteSpace(folder) OrElse Not Directory.Exists(folder) Then Return list
            For Each f In New DirectoryInfo(folder).GetFiles("*.sql").OrderByDescending(Function(x) x.LastWriteTime).Take(50)
                list.Add(New BackupFile With {.FilePath = f.FullName, .FileName = f.Name, .SizeBytes = f.Length, .CreatedAt = f.LastWriteTime})
            Next
            Return list
        End Function

        ''' <summary>True for the Owner when there has been no backup for 7 days (the reminder at sign-in).</summary>
        Public Function ReminderDue(session As SessionUser) As Boolean
            If Not Permissions.Allows(session, Permission.BackupRestore) Then Return False
            Dim p = _studio.GetProfile()
            Return p IsNot Nothing AndAlso IsDue(p.LastBackupAt, _clock.Now)
        End Function

        ' ---------------------------------------------------------------- backup
        Public Function BackupNow(session As SessionUser) As Result(Of BackupFile)
            Dim allowed = Permissions.Check(session, Permission.BackupRestore)
            If Not allowed.Ok Then Return Result(Of BackupFile).Fail(allowed.Message)
            Return MakeBackup(session, Nothing)
        End Function

        Private Function MakeBackup(session As SessionUser, suffix As String) As Result(Of BackupFile)
            Dim s = LoadSettings()
            Dim tools = ResolveToolsFolder(s.ToolsFolder)
            If tools Is Nothing Then Return Result(Of BackupFile).Fail(ToolsMissingMessage(s.ToolsFolder))
            Try
                Directory.CreateDirectory(s.BackupFolder)
            Catch ex As Exception
                AppLog.Error("The backup folder couldn't be created.", ex)
                Return Result(Of BackupFile).Fail($"LenSync can't write to {s.BackupFolder}. Choose another backup folder.")
            End Try
            Dim now = _clock.Now
            Dim target = Path.Combine(s.BackupFolder, FileNameFor(_connection.Database, now, suffix))
            If File.Exists(target) Then target = Path.Combine(s.BackupFolder, Path.GetFileNameWithoutExtension(target) & now.ToString("ss", Inv) & ".sql")
            Dim outcome = RunWithOptionFile(Function(opt) _runner.Run(Path.Combine(tools, DumpExe), DumpArguments(opt, _connection.Database, target), Nothing, TimeoutMs))
            Dim problem = ProblemText(outcome)
            If problem Is Nothing AndAlso Not DumpFinished(target) Then problem = "the backup file is incomplete"
            If problem IsNot Nothing Then
                TryDelete(target)
                AppLog.Error("Backup failed: " & problem, Nothing)
                Return Result(Of BackupFile).Fail("The backup didn't finish: " & problem & ". Check that MySQL is running in XAMPP.")
            End If
            Dim info As New FileInfo(target)
            _studio.MarkBackup(now, CatalogService.Entry(session, AuditActions.BackupCreated, "studio_profile", 1, $"{info.Name} · {SizeText(info.Length)}"))
            Return Result(Of BackupFile).Success(
                New BackupFile With {.FilePath = info.FullName, .FileName = info.Name, .SizeBytes = info.Length, .CreatedAt = now},
                $"Backed up to {info.Name}.")
        End Function

        ' ---------------------------------------------------------------- restore
        ''' <summary>
        ''' Replaces every LenSync table with the backup's contents. Checks the file first and makes a safety backup
        ''' of the current data, so a restore can itself be undone. Everyone should sign in again afterwards.
        ''' </summary>
        Public Function Restore(session As SessionUser, filePath As String) As Result
            Dim allowed = Permissions.Check(session, Permission.BackupRestore)
            If Not allowed.Ok Then Return allowed
            Dim check = CheckDumpFile(filePath)
            If Not check.Ok Then Return check
            Dim s = LoadSettings()
            Dim tools = ResolveToolsFolder(s.ToolsFolder)
            If tools Is Nothing Then Return Result.Fail(ToolsMissingMessage(s.ToolsFolder))

            Dim safety = MakeBackup(session, "before-restore")
            If Not safety.Ok Then Return Result.Fail("Nothing was restored, because LenSync couldn't first save the current data. " & safety.Message)

            Dim outcome = RunWithOptionFile(Function(opt) _runner.Run(Path.Combine(tools, ClientExe), RestoreArguments(opt, _connection.Database), filePath, TimeoutMs))
            Dim problem = ProblemText(outcome)
            If problem IsNot Nothing Then
                AppLog.Error("Restore failed: " & problem, Nothing)
                Return Result.Fail($"The restore stopped: {problem}. The data from before is saved in {safety.Value.FileName}; restore that file to go back.")
            End If
            _audit.Record(session.UserId, AuditActions.DatabaseRestored, "database", Nothing,
                          $"From {Path.GetFileName(filePath)} · safety copy {safety.Value.FileName}")
            Return Result.Success($"Restored from {Path.GetFileName(filePath)}. A copy of the data before the restore is in {safety.Value.FileName}.")
        End Function

        ' ---------------------------------------------------------------- helpers
        ''' <summary>Writes the option file to the user's temp folder, runs, and always deletes it.</summary>
        Private Function RunWithOptionFile(run As Func(Of String, ProcessOutcome)) As ProcessOutcome
            Dim opt = Path.Combine(Path.GetTempPath(), "lensync-" & Guid.NewGuid().ToString("N") & ".cnf")
            Try
                File.WriteAllText(opt, OptionFileText(_connection), New UTF8Encoding(False))
                Return run(opt)
            Catch ex As Exception
                AppLog.Error("The backup tool couldn't start.", ex)
                Return New ProcessOutcome With {.ExitCode = -1, .StdErr = "the tool couldn't start (" & ex.GetType().Name & ")"}
            Finally
                TryDelete(opt)
            End Try
        End Function

        ''' <summary>Nothing on success; otherwise a short reason (the tool's first error line, never a password).</summary>
        Public Shared Function ProblemText(o As ProcessOutcome) As String
            If o Is Nothing Then Return "the tool didn't run"
            If o.TimedOut Then Return "it took longer than 10 minutes and was stopped"
            If o.ExitCode = 0 Then Return Nothing
            Dim first = If(o.StdErr, String.Empty).Split({vbCr, vbLf}, StringSplitOptions.RemoveEmptyEntries).
                FirstOrDefault(Function(l) Not l.TrimStart().StartsWith("Warning", StringComparison.OrdinalIgnoreCase))
            Return If(String.IsNullOrWhiteSpace(first), $"the tool stopped with code {o.ExitCode}", first.Trim().TrimEnd("."c))
        End Function

        ''' <summary>mysqldump ends a complete file with "-- Dump completed on …".</summary>
        Private Shared Function DumpFinished(filePath As String) As Boolean
            If Not File.Exists(filePath) Then Return False
            Using fs = File.OpenRead(filePath)
                If fs.Length = 0 Then Return False
                Dim n = CInt(Math.Min(512, fs.Length))
                fs.Seek(-n, SeekOrigin.End)
                Dim buf(n - 1) As Byte
                fs.Read(buf, 0, n)
                Return Encoding.UTF8.GetString(buf).Contains("-- Dump completed")
            End Using
        End Function

        Private Shared Function ToolsMissingMessage(saved As String) As String
            Return $"LenSync can't find {DumpExe} and {ClientExe} (looked in {If(String.IsNullOrWhiteSpace(saved), DefaultToolsFolder, saved)}). " &
                   "Back up from the PC that runs XAMPP, or choose XAMPP's mysql\bin folder."
        End Function

        Public Shared Function SizeText(bytes As Long) As String
            If bytes < 1024 Then Return $"{bytes} bytes"
            If bytes < 1024 * 1024 Then Return (bytes / 1024.0).ToString("0.#", Inv) & " KB"
            Return (bytes / 1024.0 / 1024.0).ToString("0.#", Inv) & " MB"
        End Function

        Private Shared Sub TryDelete(p As String)
            Try
                If File.Exists(p) Then File.Delete(p)
            Catch ex As Exception
                AppLog.Error("A temporary file couldn't be deleted.", ex)
            End Try
        End Sub

    End Class

End Namespace
