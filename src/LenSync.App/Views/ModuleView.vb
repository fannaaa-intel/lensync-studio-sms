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

        ''' <summary>Adds a button to the header's right side (rightmost first).</summary>
        Protected Sub AddHeaderAction(c As Control)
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
            Body.Bounds = New Rectangle(Gutter, HeaderHeight, Math.Max(0, Width - Gutter * 2), Math.Max(0, Height - HeaderHeight - Theme.Dpi(20)))
            Dim x = Width - Gutter
            For Each c In _actions
                If Not c.Visible Then Continue For
                Dim b = TryCast(c, LsButton)
                If b IsNot Nothing Then b.Width = b.PreferredWidth()
                c.Height = Theme.Dpi(Theme.ButtonHeight)
                x -= c.Width
                c.Location = New Point(x, Theme.Dpi(28))
                x -= Theme.Dpi(10)
            Next
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            MyBase.OnPaint(e)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Gfx.Text(g, _title, Theme.Title, Theme.Ink, New Rectangle(Gutter, Theme.Dpi(24), Width \ 2, Theme.Dpi(36)))
            If _subtitle.Length > 0 Then Gfx.Text(g, _subtitle, Theme.Small, Theme.Slate, New Rectangle(Gutter, Theme.Dpi(60), Width \ 2, Theme.Dpi(20)))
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
