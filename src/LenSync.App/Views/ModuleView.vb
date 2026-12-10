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
            If Parent IsNot Nothing Then StartIntro()
            If Parent IsNot Nothing AndAlso _stale Then
                _stale = False
                RefreshView()
            End If
        End Sub

        ' ---------------------------------------------------------------- intro motion
        ' Each time the module is shown its title and subtitle fade in and rise into place.
        Private ReadOnly _intro As New Timer With {.Interval = Theme.FrameMs}
        Private _introStart As DateTime
        Private _introT As Double = 1
        Private _band As Bitmap

        Private Sub StartIntro()
            If _intro Is Nothing Then Return
            If Not _introHooked Then
                AddHandler _intro.Tick, Sub(s, ev)
                                            _introT = Math.Min(1.0, (DateTime.Now - _introStart).TotalMilliseconds / (Theme.OpenMs * 2))
                                            If _introT >= 1 Then _intro.Stop()
                                            Invalidate(New Rectangle(0, 0, Width, HeaderHeight))
                                        End Sub
                _introHooked = True
            End If
            _introT = 0
            _introStart = DateTime.Now
            _intro.Start()
        End Sub
        Private _introHooked As Boolean

        Protected Overrides Sub OnSizeChanged(e As EventArgs)
            MyBase.OnSizeChanged(e)
            _band?.Dispose()
            _band = Nothing
        End Sub

        ''' <summary>The navy title band (gradient, warm glow, faint lens rings, gold rule), cached per size.</summary>
        Private Function Band() As Bitmap
            Dim w = Math.Max(1, Width), h = HeaderHeight
            If _band IsNot Nothing AndAlso _band.Width = w AndAlso _band.Height = h Then Return _band
            _band?.Dispose()
            _band = New Bitmap(w, h)
            Using g = Graphics.FromImage(_band)
                Gfx.HighQuality(g)
                Dim rule = Theme.Dpi(Theme.AccentRule)
                Gfx.FillInk(g, New RectangleF(0, 0, w, h - rule))
                Gfx.Glow(g, New PointF(w * 0.78F, -h * 0.4F), h * 2.4F, Theme.Gold, 30)
                Dim c As New PointF(w - Theme.DpiF(60), h * 0.5F)
                For i = 0 To 4
                    Dim r = Theme.DpiF(34) + i * Theme.DpiF(30)
                    Using p As New Pen(If(i = 1, Color.FromArgb(60, Theme.Gold), Color.FromArgb(18, Color.White)), 1.0F)
                        g.DrawEllipse(p, c.X - r, c.Y - r, r * 2, r * 2)
                    End Using
                Next
                Using b As New Drawing2D.LinearGradientBrush(New Rectangle(0, h - rule, w, rule), Theme.Gold, Theme.GoldPressed, Drawing2D.LinearGradientMode.Horizontal)
                    g.FillRectangle(b, 0, h - rule, w, rule)
                End Using
            End Using
            Return _band
        End Function

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                If Svc IsNot Nothing Then RemoveHandler Svc.ScheduleChanged, AddressOf OnScheduleChanged
                _intro.Dispose()
                _band?.Dispose()
                _detailPanel?.Dispose()
            End If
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

        ''' <summary>The control the shell docks into its right panel (Nothing = no panel, full-width body).</summary>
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

        ''' <summary>Height of the navy title band at 96 dpi (the shell's details panel continues it).</summary>
        Public Const HeaderHeight96 As Integer = 88

        Protected ReadOnly Property HeaderHeight As Integer
            Get
                Return Theme.Dpi(HeaderHeight96)
            End Get
        End Property

        Private _captionInset As Integer

        ''' <summary>
        ''' Width the window buttons take at the band's top-right corner (set by the shell while they sit on this view);
        ''' the header actions keep clear of it.
        ''' </summary>
        Public Property CaptionInset As Integer
            Get
                Return _captionInset
            End Get
            Set(value As Integer)
                If _captionInset = value Then Return
                _captionInset = value
                PerformLayout()
            End Set
        End Property

        ''' <summary>Empty space on the title band moves the window; a double-click maximizes or restores it.</summary>
        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            If e.Y < HeaderHeight Then BorderlessWindow.CaptionMouseDown(Me, e)
        End Sub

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

        ' ---------------------------------------------------------------- detail panel
        ' No screen keeps a panel on the right: the body has the full width. A view that shows details (a session,
        ' a client, a package) wraps them once with UseDetailPanel; OpenDetail slides them in when the user picks
        ' something, and Close (or Esc) hides them again.
        Private _detailPanel As BackLinkInspector

        Protected Sub UseDetailPanel(content As Control)
            _detailPanel = New BackLinkInspector(content, "Close", Glyphs.Close)
            AddHandler _detailPanel.BackRequested, Sub(s, e) CloseDetail()
        End Sub

        Protected Sub OpenDetail()
            If _detailPanel IsNot Nothing Then Inspector = _detailPanel
        End Sub

        ''' <summary>Hides the details. Views override it to clear what they highlight, then call the base.</summary>
        Protected Overridable Sub CloseDetail()
            Inspector = Nothing
        End Sub

        Protected ReadOnly Property IsDetailOpen As Boolean
            Get
                Return _detailPanel IsNot Nothing AndAlso Inspector Is _detailPanel
            End Get
        End Property

        ''' <summary>Esc with no drawer open closes the details. True when handled.</summary>
        Public Function TryCloseInspector() As Boolean
            If Not IsDetailOpen Then Return False
            CloseDetail()
            Return True
        End Function

        Public Overridable Sub FocusSearch()
        End Sub

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            Dim top = HeaderHeight + Theme.Dpi(16)   ' breathing room under the gold rule
            Body.Bounds = New Rectangle(Gutter, top, Math.Max(0, Width - Gutter * 2), Math.Max(0, Height - top - Theme.Dpi(20)))
            Dim x = Width - Math.Max(Gutter, CaptionInset)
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
            If Width > 0 Then g.DrawImageUnscaled(Band(), 0, 0)
            Dim pTitle = CSng(Theme.EaseOut(_introT * 1.4))
            Dim pSub = CSng(Theme.EaseOut(_introT * 1.4 - 0.25))
            Dim rise = Function(p As Single) CInt((1 - p) * Theme.Dpi(10))
            Gfx.Text(g, _title, Theme.Title, Theme.Blend(Theme.Ink, Color.White, pTitle), New Rectangle(Gutter, Theme.Dpi(20) + rise(pTitle), Width \ 2, Theme.Dpi(36)))
            If _subtitle.Length > 0 Then Gfx.Text(g, _subtitle, Theme.Small, Theme.Blend(Theme.Ink, Theme.OnInkMuted, pSub), New Rectangle(Gutter, Theme.Dpi(56) + rise(pSub), Width \ 2, Theme.Dpi(20)))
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

End Namespace
