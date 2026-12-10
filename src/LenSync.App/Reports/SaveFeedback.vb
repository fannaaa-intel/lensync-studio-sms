Option Strict On
Option Explicit On
Option Infer On

Imports System.Diagnostics
Imports System.IO
Imports System.Security
Imports LenSync.App.Kit
Imports LenSync.Core.Common

Namespace Reports

    ''' <summary>
    ''' What the user sees after saving a report or slip to a file: a success box that names the folder and stays
    ''' until closed (with "Show in folder"), or a plain-English reason when the save fails.
    ''' </summary>
    Public NotInheritable Class SaveFeedback

        Private Sub New()
        End Sub

        ' Windows error codes carried in IOException.HResult.
        Private Const SharingViolation As Integer = &H80070020
        Private Const LockViolation As Integer = &H80070021
        Private Const DiskFull As Integer = &H80070070
        Private Const HandleDiskFull As Integer = &H80070027
        Private Const NotReady As Integer = &H80070015

        ''' <summary>Tells the user where the file went; "Show in folder" opens Explorer with the file selected.</summary>
        Public Shared Sub ShowSaved(owner As IWin32Window, fullPath As String, Optional title As String = "Your file is saved.", Optional note As String = Nothing)
            Dim folder = Path.GetDirectoryName(fullPath)
            Dim message = $"File: {Path.GetFileName(fullPath)}{Environment.NewLine}Folder: {ShortFolder(folder)}" &
                          If(String.IsNullOrWhiteSpace(note), "", Environment.NewLine & note)
            If Not LsDialog.SuccessChoice(owner, title, message, "Show in folder", "Done") Then Return
            Try
                Process.Start("explorer.exe", $"/select,""{fullPath}""")
            Catch ex As Exception
                AppLog.Error("The saved file's folder couldn't be opened.", ex)
                LsDialog.Warning(owner, "The folder couldn't be opened.", "Your file is saved here:" & Environment.NewLine & folder)
            End Try
        End Sub

        ''' <summary>A short title and a plain-English "what happened, what to do" for a failed save.</summary>
        Public Shared Function Describe(ex As Exception) As (Title As String, Message As String)
            Const title = "The file wasn't saved."
            If TypeOf ex Is UnauthorizedAccessException OrElse TypeOf ex Is SecurityException Then
                Return (title, "Windows didn't allow LenSync to save in that folder. Try again and choose another folder, such as Desktop. " &
                               "If it keeps happening, Windows Security (Controlled folder access) or the antivirus may be blocking LenSync.")
            End If
            If TypeOf ex Is PathTooLongException Then
                Return (title, "The folder path or file name is too long. Try again with a shorter file name, or save to Desktop.")
            End If
            If TypeOf ex Is DirectoryNotFoundException OrElse TypeOf ex Is DriveNotFoundException Then
                Return (title, "That folder can't be found. It may have been moved or renamed, or be on a drive that isn't connected. Try again and choose another folder, such as Desktop.")
            End If
            If TypeOf ex Is IOException Then
                Select Case ex.HResult
                    Case SharingViolation, LockViolation
                        Return (title, "A file with that name is open in another program (Excel, Word or a PDF viewer). Close it, or save with a different name, and try again.")
                    Case DiskFull, HandleDiskFull
                        Return (title, "The drive is full. Free up some space or choose another drive, then try again.")
                    Case NotReady
                        Return (title, "That drive isn't ready. If it's a USB drive, check that it's plugged in, or choose another folder such as Desktop.")
                End Select
                Return (title, "Windows couldn't write the file. Try again, or choose another folder such as Desktop.")
            End If
            Return ("LenSync couldn't create the file.", "Something went wrong while building the file. Please try again. If it keeps happening, print it instead and tell the studio Owner (the details are in the LenSync log).")
        End Function

        ''' <summary>Logs the failure and shows the friendly reason.</summary>
        Public Shared Sub ShowFailed(owner As IWin32Window, logMessage As String, ex As Exception)
            AppLog.Error(logMessage, ex)
            Dim d = Describe(ex)
            LsDialog.Error(owner, d.Title, d.Message)
        End Sub

        ''' <summary>Keeps a long folder readable in the dialog: drive, "…", then the last folders that fit.</summary>
        Public Shared Function ShortFolder(folder As String, Optional maxChars As Integer = 52) As String
            If String.IsNullOrEmpty(folder) OrElse folder.Length <= maxChars Then Return folder
            Dim root = Path.GetPathRoot(folder)
            Dim parts = folder.Substring(root.Length).Split(Path.DirectorySeparatorChar)
            Dim tail = parts(parts.Length - 1)
            For i = parts.Length - 2 To 0 Step -1
                Dim candidate = parts(i) & Path.DirectorySeparatorChar & tail
                If root.Length + 2 + candidate.Length > maxChars Then Exit For
                tail = candidate
            Next
            Return root & "…" & Path.DirectorySeparatorChar & tail
        End Function

    End Class

End Namespace
