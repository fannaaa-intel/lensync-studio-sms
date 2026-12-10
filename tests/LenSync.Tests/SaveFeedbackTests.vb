Option Strict On
Option Explicit On
Option Infer On

Imports System.IO
Imports LenSync.App.Reports
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>Failed saves explain themselves in plain English; long folders stay readable.</summary>
<TestClass>
Public Class SaveFeedbackTests

    <TestMethod>
    Public Sub BlockedFolder_SaysWindowsBlockedIt()
        Dim d = SaveFeedback.Describe(New UnauthorizedAccessException("Access to the path is denied."))
        Assert.AreEqual("The file wasn't saved.", d.Title)
        StringAssert.Contains(d.Message, "Controlled folder access")
    End Sub

    <TestMethod>
    Public Sub FileOpenElsewhere_SaysCloseIt()
        Dim d = SaveFeedback.Describe(New IOException("in use", &H80070020))
        StringAssert.Contains(d.Message, "open in another program")
    End Sub

    <TestMethod>
    Public Sub DiskFull_SaysDriveIsFull()
        StringAssert.Contains(SaveFeedback.Describe(New IOException("full", &H80070070)).Message, "drive is full")
    End Sub

    <TestMethod>
    Public Sub MissingFolder_SaysItCantBeFound()
        StringAssert.Contains(SaveFeedback.Describe(New DirectoryNotFoundException()).Message, "can't be found")
    End Sub

    <TestMethod>
    Public Sub RenderFailure_SaysLenSyncCouldntCreateIt()
        Assert.AreEqual("LenSync couldn't create the file.", SaveFeedback.Describe(New InvalidOperationException()).Title)
    End Sub

    <TestMethod>
    Public Sub ShortFolder_KeepsDriveAndLastFolders()
        Assert.AreEqual("C:\Users\Rhea\Documents", SaveFeedback.ShortFolder("C:\Users\Rhea\Documents"))
        Dim s = SaveFeedback.ShortFolder("C:\Users\Rhea Agustin\OneDrive - Studio\Documents\LenSync Exports\December 2026")
        Assert.IsTrue(s.Length <= 52, s)
        Assert.IsTrue(s.StartsWith("C:\…\"), s)
        Assert.IsTrue(s.EndsWith("\LenSync Exports\December 2026"), s)
    End Sub

End Class
