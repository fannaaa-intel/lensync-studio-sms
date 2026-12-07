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
            If Permissions.Allows(user, Permission.ManageStudio) Then tabSections.AddTab("email", "Email")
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
                Case "email" : Return New EmailPage(Svc, User)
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

    ''' <summary>
    ''' One section of Settings. Pages lay out their cards from (0, 0) in <see cref="ArrangeContent"/> within
    ''' <see cref="ContentWidth"/>; the base centers the result across wide windows and scrolls it with the kit's
    ''' thin <see cref="LsScrollBar"/> when the window is short (no grey Windows scrollbar).
    ''' </summary>
    Public MustInherit Class SettingsPage
        Inherits Panel

        Private Const WM_SETREDRAW As Integer = &HB
        <Runtime.InteropServices.DllImport("user32.dll")>
        Private Shared Function SendMessage(hWnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As IntPtr) As IntPtr
        End Function

        Protected ReadOnly Svc As AppServices
        Protected ReadOnly User As SessionUser

        Private ReadOnly sbPage As New LsScrollBar()
        Private ReadOnly _hooked As New HashSet(Of Control)
        Private _arranging As Boolean
        Private _scrollY As Integer
        Private _shiftX As Integer
        Private _shiftY As Integer

        Protected Sub New(svc As AppServices, user As SessionUser)
            Me.Svc = svc
            Me.User = user
            BackColor = Theme.Snow
            DoubleBuffered = True
            sbPage.Visible = False
            Controls.Add(sbPage)
            AddHandler sbPage.ValueChanged, Sub(s, e) ScrollTo(sbPage.Value)
        End Sub

        ''' <summary>Space kept free on each side of the content; the scrollbar sits in the right one.</summary>
        Private Shared ReadOnly Property Gutter As Integer
            Get
                Return Theme.Dpi(18)
            End Get
        End Property

        ''' <summary>Width the page's cards may use.</summary>
        Protected ReadOnly Property ContentWidth As Integer
            Get
                Return Math.Max(Theme.Dpi(200), ClientSize.Width - Gutter * 2)
            End Get
        End Property

        ''' <summary>Places the page's cards, starting at (0, 0) and no wider than <see cref="ContentWidth"/>.</summary>
        Protected MustOverride Sub ArrangeContent()

        Protected NotOverridable Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            If _arranging Then Return
            _arranging = True
            Try
                ' Back to unshifted positions, so a card the page doesn't move never drifts.
                ShiftChildren(-_shiftX, -_shiftY)
                _shiftX = 0 : _shiftY = 0
                ArrangeContent()
                Dim right = 0, bottom = 0
                For Each c As Control In Controls
                    If c Is sbPage OrElse (Visible AndAlso Not c.Visible) Then Continue For
                    right = Math.Max(right, c.Right)
                    bottom = Math.Max(bottom, c.Bottom)
                Next
                Dim viewH = Math.Max(1, ClientSize.Height)
                Dim contentH = bottom + Theme.Dpi(Theme.Pad)
                _scrollY = Math.Max(0, Math.Min(_scrollY, contentH - viewH))
                sbPage.Maximum = contentH
                sbPage.LargeChange = viewH
                sbPage.Value = _scrollY
                sbPage.Bounds = New Rectangle(ClientSize.Width - sbPage.Width - Theme.Dpi(2), 0, sbPage.Width, viewH)
                sbPage.Visible = sbPage.IsNeeded
                sbPage.BringToFront()
                ' Center the content when the window is wider than it.
                Dim x = Math.Max(Gutter, (ClientSize.Width - right) \ 2)
                ShiftChildren(x, -_scrollY)
                _shiftX = x : _shiftY = -_scrollY
                HookFocus(Me)
            Finally
                _arranging = False
            End Try
        End Sub

        Private Sub ShiftChildren(dx As Integer, dy As Integer)
            If dx = 0 AndAlso dy = 0 Then Return
            For Each c As Control In Controls
                If c Is sbPage Then Continue For
                c.Location = New Point(c.Left + dx, c.Top + dy)
            Next
        End Sub

        Private Sub ScrollTo(y As Integer)
            If _arranging Then Return
            y = Math.Max(0, Math.Min(sbPage.MaxValue, y))
            If y = _scrollY Then Return
            Dim dy = _scrollY - y
            _scrollY = y
            Dim redraw = IsHandleCreated
            If redraw Then SendMessage(Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero)
            _arranging = True
            Try
                ShiftChildren(0, dy)
                _shiftY += dy
                sbPage.Value = y
            Finally
                _arranging = False
                If redraw Then
                    SendMessage(Handle, WM_SETREDRAW, New IntPtr(1), IntPtr.Zero)
                    Refresh()
                End If
            End Try
        End Sub

        Protected Overrides Sub OnMouseWheel(e As MouseEventArgs)
            MyBase.OnMouseWheel(e)
            If Not sbPage.IsNeeded Then Return
            ScrollTo(_scrollY - e.Delta * Theme.Dpi(72) \ 120)
            Dim h = TryCast(e, HandledMouseEventArgs)
            If h IsNot Nothing Then h.Handled = True
        End Sub

        Protected Overrides Sub OnVisibleChanged(e As EventArgs)
            MyBase.OnVisibleChanged(e)
            If Visible Then PerformLayout()
        End Sub

        ''' <summary>Tabbing to a field below the fold scrolls it into view.</summary>
        Private Sub HookFocus(parent As Control)
            For Each c As Control In parent.Controls
                If c Is sbPage Then Continue For
                If _hooked.Add(c) Then AddHandler c.Enter, AddressOf ChildEntered
                HookFocus(c)
            Next
        End Sub

        Private Sub ChildEntered(sender As Object, e As EventArgs)
            Dim c = TryCast(sender, Control)
            If c Is Nothing OrElse c.Controls.Count > 0 OrElse Not sbPage.IsNeeded Then Return
            Dim r = RectangleToClient(c.RectangleToScreen(c.ClientRectangle))
            Dim above = Theme.Dpi(Theme.FieldLabelHeight + 12)
            Dim below = Theme.Dpi(Theme.FieldErrorHeight + 12)
            If r.Top - above < 0 Then
                ScrollTo(_scrollY + r.Top - above)
            ElseIf r.Bottom + below > ClientSize.Height Then
                ScrollTo(_scrollY + r.Bottom + below - ClientSize.Height)
            End If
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
