Option Strict On
Option Explicit On
Option Infer On

Imports System.IO
Imports System.Security.Cryptography
Imports System.Text
Imports System.Xml.Linq

Namespace Common

    ''' <summary>
    ''' Reads and writes <c>lensync.config</c> (XML) in <c>%ProgramData%\LenSync</c>.
    ''' The password is encrypted with Windows DPAPI, LocalMachine scope plus app entropy, so any Windows user
    ''' on this PC can open LenSync but the file is useless if copied to another PC (PLAN.md §6.7, VERIFY R15).
    ''' </summary>
    Public NotInheritable Class ConfigStore

        Public Const FileName As String = "lensync.config"
        Private Shared ReadOnly Entropy As Byte() = Encoding.UTF8.GetBytes("LenSync.Studio.SMS/config/v1")

        Public ReadOnly Property FolderPath As String

        Public Sub New(Optional folder As String = Nothing)
            FolderPath = If(folder, DefaultFolder)
        End Sub

        ''' <summary>
        ''' <c>%ProgramData%\LenSync</c>, or the folder in the LENSYNC_CONFIG_DIR environment variable
        ''' (used by tests and demos so they never touch the PC's real config).
        ''' </summary>
        Public Shared ReadOnly Property DefaultFolder As String
            Get
                Dim overrideDir = Environment.GetEnvironmentVariable("LENSYNC_CONFIG_DIR")
                If Not String.IsNullOrWhiteSpace(overrideDir) Then Return overrideDir
                Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "LenSync")
            End Get
        End Property

        Public ReadOnly Property FilePath As String
            Get
                Return Path.Combine(FolderPath, FileName)
            End Get
        End Property

        Public ReadOnly Property Exists As Boolean
            Get
                Return File.Exists(FilePath)
            End Get
        End Property

        ''' <summary>Returns the saved settings, or Nothing when there is no usable config file yet.</summary>
        Public Function Load() As ConnectionSettings
            If Not Exists Then Return Nothing
            Try
                Dim doc = XDocument.Load(FilePath)
                Dim db = doc.Root.Element("database")
                If db Is Nothing Then Return Nothing
                Dim s As New ConnectionSettings With {
                    .Host = ReadText(db, "host", ConnectionSettings.DefaultHost),
                    .Database = ReadText(db, "name", ConnectionSettings.DefaultDatabase),
                    .User = ReadText(db, "user", ConnectionSettings.DefaultUser)
                }
                Dim port As Integer
                s.Port = If(Integer.TryParse(ReadText(db, "port", ""), port) AndAlso port > 0 AndAlso port < 65536, port, ConnectionSettings.DefaultPort)
                Dim protectedPw = ReadText(db, "password", "")
                s.Password = If(protectedPw.Length = 0, String.Empty, Unprotect(protectedPw))
                Return s
            Catch ex As Exception
                AppLog.Error("lensync.config could not be read.", ex)
                Return Nothing
            End Try
        End Function

        Public Sub Save(settings As ConnectionSettings)
            If settings Is Nothing Then Throw New ArgumentNullException(NameOf(settings))
            Directory.CreateDirectory(FolderPath)
            Dim pw = If(String.IsNullOrEmpty(settings.Password), String.Empty, Protect(settings.Password))
            Dim keepBackup = ReadBackupElement()
            Dim doc As New XDocument(
                New XComment(" LenSync database connection. The password is encrypted for this PC only (Windows DPAPI). "),
                New XElement("lensync",
                    New XAttribute("version", "1"),
                    New XElement("database",
                        New XElement("host", settings.Host),
                        New XElement("port", settings.Port),
                        New XElement("name", settings.Database),
                        New XElement("user", settings.User),
                        New XElement("password", New XAttribute("protection", "dpapi-machine"), pw))))
            If keepBackup IsNot Nothing Then doc.Root.Add(keepBackup)
            WriteAtomically(doc)
        End Sub

        Private Sub WriteAtomically(doc As XDocument)
            Directory.CreateDirectory(FolderPath)
            Dim tmp = FilePath & ".tmp"
            doc.Save(tmp)
            If File.Exists(FilePath) Then File.Delete(FilePath)
            File.Move(tmp, FilePath)
        End Sub

        Private Function ReadBackupElement() As XElement
            If Not Exists Then Return Nothing
            Try
                Dim e = XDocument.Load(FilePath).Root.Element("backup")
                Return If(e Is Nothing, Nothing, New XElement(e))
            Catch ex As Exception
                Return Nothing
            End Try
        End Function

        ''' <summary>This PC's backup folders (Sprint 5). Empty values mean "use the defaults".</summary>
        Public Function LoadBackupSettings() As Models.BackupSettings
            Dim e = ReadBackupElement()
            If e Is Nothing Then Return New Models.BackupSettings()
            Return New Models.BackupSettings With {
                .ToolsFolder = Validators.Clean(CStr(e.Element("tools"))),
                .BackupFolder = Validators.Clean(CStr(e.Element("folder")))}
        End Function

        Public Sub SaveBackupSettings(b As Models.BackupSettings)
            If b Is Nothing Then Throw New ArgumentNullException(NameOf(b))
            Dim doc As XDocument
            If Exists Then
                doc = XDocument.Load(FilePath)
            Else
                doc = New XDocument(New XElement("lensync", New XAttribute("version", "1")))
            End If
            Dim old = doc.Root.Element("backup")
            If old IsNot Nothing Then old.Remove()
            doc.Root.Add(New XElement("backup",
                             New XElement("tools", If(b.ToolsFolder, String.Empty)),
                             New XElement("folder", If(b.BackupFolder, String.Empty))))
            WriteAtomically(doc)
        End Sub

        Private Shared Function ReadText(parent As XElement, name As String, fallback As String) As String
            Dim e = parent.Element(name)
            If e Is Nothing Then Return fallback
            Dim v = e.Value.Trim()
            Return If(v.Length = 0 AndAlso fallback.Length > 0, fallback, v)
        End Function

        Friend Shared Function Protect(plain As String) As String
            Dim bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.LocalMachine)
            Return Convert.ToBase64String(bytes)
        End Function

        Friend Shared Function Unprotect(cipher As String) As String
            Dim bytes = ProtectedData.Unprotect(Convert.FromBase64String(cipher), Entropy, DataProtectionScope.LocalMachine)
            Return Encoding.UTF8.GetString(bytes)
        End Function

    End Class

End Namespace
