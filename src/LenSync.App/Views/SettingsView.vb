Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Views

    ''' <summary>
    ''' Settings (PLAN.md §6.7): Studio profile · Hours &amp; closed dates · Photographers · Staff (Owner) ·
    ''' Backup (Owner) · My account. Staff can see the studio pages but change only their own password.
    ''' </summary>
    Public NotInheritable Class SettingsView
        Inherits ModuleView

        Private ReadOnly tabSections As New LsTabs()
        Private ReadOnly _pages As New Dictionary(Of String, SettingsPage)
        Private ReadOnly _help As New TextInspector()
        Private _current As SettingsPage

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            Title = "Settings"
            Dim canEdit = Permissions.Allows(user, Permission.ManageStudio)
            Subtitle = If(canEdit, "Studio details, opening hours and people.", "Studio details and hours. Only the Owner can change them.")
            Inspector = _help

            tabSections.AddTab("profile", "Studio profile")
            tabSections.AddTab("hours", "Hours & closed dates")
            tabSections.AddTab("photographers", "Photographers")
            ' Staff accounts and backups are Owner-only (PLAN.md §4); the services refuse them to Staff as well.
            If Permissions.Allows(user, Permission.ManageStaff) Then tabSections.AddTab("staff", "Staff")
            If Permissions.Allows(user, Permission.BackupRestore) Then tabSections.AddTab("backup", "Backup")
            tabSections.AddTab("account", "My account")
            Body.Controls.Add(tabSections)
            AddHandler tabSections.SelectedChanged, Sub(s, e) ShowPage(tabSections.SelectedKey)
            AddHandler Body.Resize, Sub(s, e) LayoutBody()
            tabSections.SelectKey("profile")
        End Sub

        Private Function CreatePage(key As String) As SettingsPage
            Select Case key
                Case "profile" : Return New StudioProfilePage(Svc, User)
                Case "hours" : Return New HoursPage(Svc, User)
                Case "photographers" : Return New PhotographersPage(Svc, User)
                Case "staff" : Return New StaffPage(Svc, User)
                Case "backup" : Return New BackupPage(Svc, User)
                Case Else : Return New MyAccountPage(Svc, User)
            End Select
        End Function

        Private Sub ShowPage(key As String)
            Dim page As SettingsPage = Nothing
            If Not _pages.TryGetValue(key, page) Then
                page = CreatePage(key)
                _pages(key) = page
                Body.Controls.Add(page)
                page.LoadData()
            End If
            If _current IsNot Nothing Then _current.Visible = False
            _current = page
            page.Visible = True
            LayoutBody()
            _help.ShowText(page.HelpTitle, page.HelpText)
        End Sub

        Private Sub LayoutBody()
            Dim w = Body.ClientSize.Width
            tabSections.Bounds = New Rectangle(0, 0, w, tabSections.Height)
            If _current IsNot Nothing Then
                Dim top = tabSections.Bottom + Theme.Dpi(18)
                _current.Bounds = New Rectangle(0, top, w, Math.Max(0, Body.ClientSize.Height - top))
            End If
        End Sub

        Public Overrides Sub RefreshView()
            If _current IsNot Nothing Then _current.LoadData()
        End Sub

        ''' <summary>Opens a section from elsewhere (the backup reminder opens "backup").</summary>
        Public Sub ShowSection(key As String)
            tabSections.SelectKey(key)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _help.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

    ''' <summary>One section of Settings. Scrolls if the window is short.</summary>
    Public MustInherit Class SettingsPage
        Inherits Panel

        Protected ReadOnly Svc As AppServices
        Protected ReadOnly User As SessionUser

        Protected Sub New(svc As AppServices, user As SessionUser)
            Me.Svc = svc
            Me.User = user
            BackColor = Theme.Snow
            AutoScroll = True
            DoubleBuffered = True
        End Sub

        Public MustOverride ReadOnly Property HelpTitle As String
        Public MustOverride ReadOnly Property HelpText As String()
        Public MustOverride Sub LoadData()

        Protected ReadOnly Property CanEdit As Boolean
            Get
                Return Permissions.Allows(User, Permission.ManageStudio)
            End Get
        End Property

        Protected Function TryRun(work As Action, failureTitle As String) As Boolean
            Try
                Cursor.Current = Cursors.WaitCursor
                work()
                Return True
            Catch ex As Exception
                AppLog.Error(failureTitle, ex)
                LsDialog.Error(FindForm(), failureTitle, "LenSync couldn't reach the database. Check that MySQL is running in XAMPP, then press F5.")
                Return False
            Finally
                Cursor.Current = Cursors.Default
            End Try
        End Function

        Protected Sub Toast(message As String, Optional kind As LsToastKind = LsToastKind.Success)
            Dim f = FindForm()
            If f IsNot Nothing Then LsToast.Pop(f, message, kind)
        End Sub

        ''' <summary>Shows a service result: success toast, or a warning dialog.</summary>
        Protected Function Report(r As Result) As Boolean
            If r.Ok Then
                If r.Message.Length > 0 Then Toast(r.Message)
                Return True
            End If
            LsDialog.Warning(FindForm(), "Not saved", r.Message)
            Return False
        End Function

    End Class

End Namespace
