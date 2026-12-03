Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models

Namespace Views

    ''' <summary>
    ''' Base for a module screen inside the shell: page header (title, subtitle, action buttons on the right),
    ''' a body area, and the control the shell shows in its right-hand inspector. F5 calls
    ''' <see cref="RefreshView"/>; Ctrl+F calls <see cref="FocusSearch"/>.
    ''' </summary>
    Public Class ModuleView
        Inherits UserControl

        Protected ReadOnly Svc As AppServices
        Protected ReadOnly User As SessionUser
        Protected ReadOnly Body As New Panel()
        Private ReadOnly _actions As New List(Of Control)
        Private _title As String = String.Empty
        Private _subtitle As String = String.Empty
        Private _inspector As Control

        ''' <summary>Raised when the view wants a different control in the inspector.</summary>
        Public Event InspectorChanged As EventHandler

        ''' <summary>Designer-only constructor.</summary>
        Public Sub New()
            Me.New(Nothing, Nothing)
        End Sub

        Public Sub New(services As AppServices, user As SessionUser)
            Svc = services
            Me.User = user
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw, True)
            BackColor = Theme.Snow
            Dock = DockStyle.Fill
            Font = Theme.Body
            Body.BackColor = Theme.Snow
            Controls.Add(Body)
            If Svc IsNot Nothing Then AddHandler Svc.ScheduleChanged, AddressOf OnScheduleChanged
        End Sub

        Private _stale As Boolean

        ''' <summary>
        ''' True for views that show appointments or free times: they reload when another view saves a booking or the
        ''' hours change. A hidden view reloads the next time it is shown. Off by default, so settings pages never
        ''' lose unsaved edits.
        ''' </summary>
        Protected Overridable ReadOnly Property RefreshOnScheduleChange As Boolean
            Get
                Return False
            End Get
        End Property

        ''' <summary>True when Ctrl+F has a search box to focus in this view.</summary>
        Public Overridable ReadOnly Property HasSearch As Boolean
            Get
                Return False
            End Get
        End Property

        ''' <summary>Ctrl+N inside this view. Returns False when the view can't book, so the shell goes to Appointments.</summary>
        Public Overridable Function TryNewAppointment() As Boolean
            Return False
        End Function

        ''' <summary>Tells other open views that appointments or hours changed (this view has reloaded itself).</summary>
        Protected Sub AnnounceScheduleChange()
            If Svc IsNot Nothing Then Svc.NotifyScheduleChanged(Me)
        End Sub

        Private Sub OnScheduleChanged(source As Object)
            If source Is Me OrElse Not RefreshOnScheduleChange OrElse IsDisposed Then Return
            If Parent IsNot Nothing Then
                RefreshView()
            Else
                _stale = True
            End If
        End Sub

        Protected Overrides Sub OnParentChanged(e As EventArgs)
            MyBase.OnParentChanged(e)
            If Parent IsNot Nothing AndAlso _stale Then
                _stale = False
                RefreshView()
            End If
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing AndAlso Svc IsNot Nothing Then RemoveHandler Svc.ScheduleChanged, AddressOf OnScheduleChanged
            MyBase.Dispose(disposing)
        End Sub

        Public Property Title As String
            Get
                Return _title
            End Get
            Set(value As String)
                _title = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        Public Property Subtitle As String
            Get
                Return _subtitle
            End Get
            Set(value As String)
                _subtitle = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        ''' <summary>The control the shell docks into its inspector panel (Nothing = default hint).</summary>
        Public Property Inspector As Control
            Get
                Return _inspector
            End Get
            Protected Set(value As Control)
                If _inspector Is value Then Return
                _inspector = value
                RaiseEvent InspectorChanged(Me, EventArgs.Empty)
            End Set
        End Property

        Protected ReadOnly Property Gutter As Integer
            Get
                Return Theme.Dpi(32)
            End Get
        End Property

        Protected ReadOnly Property HeaderHeight As Integer
            Get
                Return Theme.Dpi(88)
            End Get
        End Property

        ''' <summary>Adds a button to the header's right side (rightmost first). The header is a navy band, so
        ''' secondary and ghost buttons switch to the on-navy style; primary stays gold.</summary>
        Protected Sub AddHeaderAction(c As Control)
            Dim b = TryCast(c, LsButton)
            If b IsNot Nothing AndAlso b.Kind <> LsButtonKind.Primary Then b.Kind = LsButtonKind.OnDark
            _actions.Add(c)
            Controls.Add(c)
            PerformLayout()
        End Sub

        Public Overridable Sub RefreshView()
        End Sub

        Public Overridable Sub FocusSearch()
        End Sub

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            Dim top = HeaderHeight + Theme.Dpi(16)   ' breathing room under the gold rule
            Body.Bounds = New Rectangle(Gutter, top, Math.Max(0, Width - Gutter * 2), Math.Max(0, Height - top - Theme.Dpi(20)))
            Dim x = Width - Gutter
            For Each c In _actions
                If Not c.Visible Then Continue For
                Dim b = TryCast(c, LsButton)
                If b IsNot Nothing Then b.Width = b.PreferredWidth()
                c.Height = Theme.Dpi(Theme.ButtonHeight)
                x -= c.Width
                c.Location = New Point(x, (HeaderHeight - Theme.Dpi(Theme.AccentRule) - c.Height) \ 2)
                x -= Theme.Dpi(10)
            Next
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            ' Navy title band with a gold rule along its bottom edge.
            Dim rule = Theme.Dpi(Theme.AccentRule)
            Using b As New SolidBrush(Theme.Ink)
                g.FillRectangle(b, 0, 0, Width, HeaderHeight - rule)
            End Using
            Using b As New SolidBrush(Theme.Gold)
                g.FillRectangle(b, 0, HeaderHeight - rule, Width, rule)
            End Using
            Gfx.Text(g, _title, Theme.Title, Color.White, New Rectangle(Gutter, Theme.Dpi(20), Width \ 2, Theme.Dpi(36)))
            If _subtitle.Length > 0 Then Gfx.Text(g, _subtitle, Theme.Small, Theme.OnInkMuted, New Rectangle(Gutter, Theme.Dpi(56), Width \ 2, Theme.Dpi(20)))
        End Sub

        ''' <summary>Runs a data call; on failure logs it and shows a friendly error. Returns False on failure.</summary>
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

    End Class

    ''' <summary>Inspector that shows a heading and a few paragraphs (settings help, empty selection).</summary>
    Public Class TextInspector
        Inherits Panel

        Private _heading As String = String.Empty
        Private _paragraphs As String() = {}

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = Theme.White
            Dock = DockStyle.Fill
        End Sub

        Public Sub ShowText(heading As String, ParamArray paragraphs As String())
            _heading = If(heading, String.Empty)
            _paragraphs = If(paragraphs, New String() {})
            Invalidate()
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(Theme.White)
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, 0, 0, 0, Height)
            End Using
            Dim x = Theme.Dpi(24), w = Width - Theme.Dpi(48), y = Theme.Dpi(28)
            Gfx.Text(g, _heading, Theme.TitleSmall, Theme.Ink, New Rectangle(x, y, w, Theme.Dpi(26)))
            y += Theme.Dpi(40)
            For Each para In _paragraphs
                Dim h = Gfx.MeasureParagraph(para, Theme.Small, w).Height
                Gfx.Paragraph(g, para, Theme.Small, Theme.Charcoal, New Rectangle(x, y, w, h))
                y += h + Theme.Dpi(12)
            Next
        End Sub

    End Class

End Namespace
