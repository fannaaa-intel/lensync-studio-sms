Option Strict On
Option Explicit On
Option Infer On

Imports System.ComponentModel

Namespace Kit

    Public Class LsSideNavItem
        Public ReadOnly Property Key As String
        Public ReadOnly Property Text As String
        Public ReadOnly Property Glyph As String
        ''' <summary>Hidden items take no row (role-based menus); the services still refuse what a role may not do.</summary>
        Public Property Visible As Boolean = True
        Friend Property Bounds As Rectangle

        Public Sub New(key As String, text As String, Optional glyph As String = Nothing)
            Me.Key = key
            Me.Text = text
            Me.Glyph = If(glyph, String.Empty)
        End Sub
    End Class

    ''' <summary>
    ''' Vertical module menu for the shell's left sidebar (PLAN.md §5, v1.5). Full-width rows with a glyph and a
    ''' left-aligned name; hover lifts a row, the active row gets a glass fill, a gold glyph, viewfinder brackets and a
    ''' gold bar on its left edge that glides between rows. <see cref="Collapsed"/> shows glyphs only, with the
    ''' module name in a navy tooltip. The bottom row collapses or expands the sidebar. Up/Down move between rows.
    ''' </summary>
    <DefaultEvent("SelectedChanged")>
    Public Class LsSideNav
        Inherits Control

        Private ReadOnly _items As New List(Of LsSideNavItem)
        Private _selected As Integer = -1
        Private _hover As Integer = -1
        Private _hoverToggle As Boolean
        Private _collapsed As Boolean
        Private _toggleRect As Rectangle
        ' The gold bar glides from the old row to the new one.
        Private ReadOnly _slide As New Timer With {.Interval = Theme.FrameMs}
        Private _slideStart As DateTime
        Private _fromRect As RectangleF
        Private _indicator As RectangleF
        Private ReadOnly _tip As New ToolTip With {.OwnerDraw = True, .InitialDelay = 250, .ReshowDelay = 100, .ShowAlways = True}
        Private _tipFor As Integer = -2

        Public Event SelectedChanged As EventHandler
        ''' <summary>The bottom row was clicked: the host widens or narrows the sidebar and sets <see cref="Collapsed"/>.</summary>
        Public Event CollapseToggled As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable Or ControlStyles.SupportsTransparentBackColor, True)
            BackColor = Theme.Ink
            Font = Theme.Nav
            TabStop = True
            AddHandler _slide.Tick, Sub(s, e)
                                        Dim t = Theme.EaseOut((DateTime.Now - _slideStart).TotalMilliseconds / Theme.SlideMs)
                                        Dim target = TargetRect()
                                        _indicator = New RectangleF(target.X, CSng(_fromRect.Y + (target.Y - _fromRect.Y) * t),
                                                                    target.Width, CSng(_fromRect.Height + (target.Height - _fromRect.Height) * t))
                                        If t >= 1 Then _slide.Stop()
                                        Invalidate()
                                    End Sub
            AddHandler _tip.Draw, AddressOf DrawTip
            AddHandler _tip.Popup, Sub(s, e)
                                       Dim sz = Gfx.MeasureLine(_tip.GetToolTip(Me), Theme.Label)
                                       e.ToolTipSize = New Size(sz.Width + Theme.Dpi(24), sz.Height + Theme.Dpi(14))
                                   End Sub
        End Sub

        ' ---------------------------------------------------------------- items
        Public Sub AddItem(key As String, text As String, Optional glyph As String = Nothing)
            _items.Add(New LsSideNavItem(key, text, glyph))
            LayoutItems()
        End Sub

        ''' <summary>Shows or hides a module's row (role-based menus).</summary>
        Public Sub SetItemVisible(key As String, visible As Boolean)
            Dim it = _items.FirstOrDefault(Function(i) i.Key = key)
            If it Is Nothing OrElse it.Visible = visible Then Return
            it.Visible = visible
            LayoutItems()
        End Sub

        Public ReadOnly Property Count As Integer
            Get
                Return _items.Count
            End Get
        End Property

        Public ReadOnly Property SelectedKey As String
            Get
                Return If(_selected >= 0, _items(_selected).Key, Nothing)
            End Get
        End Property

        Public Sub SelectKey(key As String)
            Dim i = _items.FindIndex(Function(it) it.Key = key)
            If i >= 0 Then SelectIndex(i)
        End Sub

        ''' <summary>Selects the <paramref name="i"/>-th visible row (Ctrl+1…Ctrl+8 count visible rows only).</summary>
        Public Sub SelectVisibleIndex(i As Integer)
            Dim shown = _items.Where(Function(it) it.Visible).ToList()
            If i < 0 OrElse i >= shown.Count Then Return
            SelectIndex(_items.IndexOf(shown(i)))
        End Sub

        Public Sub SelectIndex(i As Integer)
            If i < 0 OrElse i >= _items.Count OrElse i = _selected OrElse Not _items(i).Visible Then Return
            Dim had = _selected >= 0 AndAlso _indicator.Height > 0
            _fromRect = If(had, _indicator, RectangleF.Empty)
            _selected = i
            If had Then
                _slideStart = DateTime.Now
                _slide.Start()
            Else
                _indicator = TargetRect()
            End If
            Invalidate()
            RaiseEvent SelectedChanged(Me, EventArgs.Empty)
        End Sub

        ''' <summary>Glyphs only, names in tooltips. The host sets the width to match.</summary>
        Public Property Collapsed As Boolean
            Get
                Return _collapsed
            End Get
            Set(value As Boolean)
                If value = _collapsed Then Return
                _collapsed = value
                _tip.Hide(Me)
                _tipFor = -2
                LayoutItems()
            End Set
        End Property

        ' ---------------------------------------------------------------- layout
        Private Shared ReadOnly Property RowHeight As Integer
            Get
                Return Theme.Dpi(44)
            End Get
        End Property

        Private Shared ReadOnly Property SideInset As Integer
            Get
                Return Theme.Dpi(12)
            End Get
        End Property

        Private ReadOnly Property ListTop As Integer
            Get
                ' Room for the "MENU" caption when expanded.
                Return If(_collapsed, Theme.Dpi(14), Theme.Dpi(40))
            End Get
        End Property

        Private Sub LayoutItems()
            Dim y = ListTop
            Dim w = Math.Max(0, Width - SideInset * 2)
            For Each it In _items
                If Not it.Visible Then
                    it.Bounds = Rectangle.Empty
                    Continue For
                End If
                it.Bounds = New Rectangle(SideInset, y, w, RowHeight)
                y += RowHeight + Theme.Dpi(4)
            Next
            _toggleRect = New Rectangle(SideInset, Math.Max(y + Theme.Dpi(8), Height - RowHeight - Theme.Dpi(10)), w, RowHeight)
            If Not _slide.Enabled Then _indicator = TargetRect()
            Invalidate()
        End Sub

        ''' <summary>The gold bar: a short vertical pill on the active row's left edge.</summary>
        Private Function TargetRect() As RectangleF
            If _selected < 0 Then Return RectangleF.Empty
            Dim b = _items(_selected).Bounds
            If b.IsEmpty Then Return RectangleF.Empty
            Dim barW = Theme.DpiF(Theme.AccentRule) + Theme.DpiF(1)
            Return New RectangleF(Theme.DpiF(2), b.Top + Theme.DpiF(10), barW, b.Height - Theme.DpiF(20))
        End Function

        Protected Overrides Sub OnSizeChanged(e As EventArgs)
            MyBase.OnSizeChanged(e)
            LayoutItems()
        End Sub

        ' ---------------------------------------------------------------- mouse and keys
        Private Function HitItem(p As Point) As Integer
            Return _items.FindIndex(Function(it) it.Visible AndAlso it.Bounds.Contains(p))
        End Function

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim i = HitItem(e.Location)
            Dim onToggle = _toggleRect.Contains(e.Location)
            If i <> _hover OrElse onToggle <> _hoverToggle Then
                _hover = i
                _hoverToggle = onToggle
                Cursor = If(i >= 0 OrElse onToggle, Cursors.Hand, Cursors.Default)
                Invalidate()
            End If
            ' Collapsed rows say their name in a tooltip (-1 = the expand row, -2 = nothing to say).
            Dim tipKey = If(Not _collapsed, -2, If(onToggle, -1, If(i >= 0, i, -2)))
            If tipKey <> _tipFor Then
                _tipFor = tipKey
                If tipKey = -2 Then
                    _tip.Hide(Me)
                    _tip.SetToolTip(Me, Nothing)
                Else
                    _tip.SetToolTip(Me, If(tipKey = -1, "Expand menu", _items(tipKey).Text))
                End If
            End If
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hover = -1
            _hoverToggle = False
            _tipFor = -2
            _tip.Hide(Me)
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            If e.Button <> MouseButtons.Left Then Return
            If _toggleRect.Contains(e.Location) Then
                RaiseEvent CollapseToggled(Me, EventArgs.Empty)
                Return
            End If
            Dim i = HitItem(e.Location)
            If i >= 0 Then SelectIndex(i)
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            If keyData = Keys.Up OrElse keyData = Keys.Down Then Return True
            Return MyBase.IsInputKey(keyData)
        End Function

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            Dim stepBy = If(e.KeyCode = Keys.Down, 1, If(e.KeyCode = Keys.Up, -1, 0))
            If stepBy = 0 Then Return
            Dim i = _selected + stepBy
            While i >= 0 AndAlso i < _items.Count AndAlso Not _items(i).Visible
                i += stepBy
            End While
            If i >= 0 AndAlso i < _items.Count Then SelectIndex(i)
        End Sub

        Protected Overrides Sub OnGotFocus(e As EventArgs)
            Invalidate()
            MyBase.OnGotFocus(e)
        End Sub

        Protected Overrides Sub OnLostFocus(e As EventArgs)
            Invalidate()
            MyBase.OnLostFocus(e)
        End Sub

        ' ---------------------------------------------------------------- paint
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            ' Paint the parent's background through (the sidebar is a gradient).
            If BackColor.A = 255 Then g.Clear(BackColor)
            If Not _collapsed Then
                Gfx.Text(g, "MENU", Theme.Caption, Theme.OnInkMuted, New Rectangle(SideInset + Theme.Dpi(14), Theme.Dpi(12), Width, Theme.Dpi(20)))
            End If
            For i = 0 To _items.Count - 1
                Dim it = _items(i)
                If Not it.Visible Then Continue For
                Dim active = i = _selected
                Dim r = it.Bounds
                Dim pill As New RectangleF(r.X, r.Y, r.Width, r.Height)
                If active Then
                    Gfx.FillRounded(g, Theme.GlassOnInk, pill, Theme.DpiF(Theme.RadiusSmall))
                ElseIf i = _hover Then
                    Gfx.FillRounded(g, Color.FromArgb(14, Color.White), pill, Theme.DpiF(Theme.RadiusSmall))
                End If
                Dim fore = If(active OrElse i = _hover, Color.White, Theme.OnInkMuted)
                If _collapsed Then
                    Gfx.Glyph(g, it.Glyph, 12.0F, If(active, Theme.Gold, fore), r)
                Else
                    Gfx.Glyph(g, it.Glyph, 11.0F, If(active, Theme.Gold, fore), New Rectangle(r.X + Theme.Dpi(12), r.Y, Theme.Dpi(24), r.Height))
                    Dim tx = r.X + Theme.Dpi(48)
                    Dim hint = If(i = _hover AndAlso Not active, ShortcutFor(i), Nothing)
                    Dim hintW = If(hint Is Nothing, 0, Gfx.MeasureLine(hint, Theme.Hint).Width + Theme.Dpi(12))
                    Gfx.Text(g, it.Text, Font, fore, New Rectangle(tx, r.Y, r.Right - tx - hintW - Theme.Dpi(8), r.Height),
                             TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix)
                    If hint IsNot Nothing Then
                        Gfx.Text(g, hint, Theme.Hint, Theme.OnInkMuted, New Rectangle(r.Right - hintW - Theme.Dpi(4), r.Y, hintW, r.Height), TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)
                    End If
                End If
                If active AndAlso Not _slide.Enabled Then
                    ' Viewfinder brackets mark the active row once the bar has arrived.
                    Gfx.Viewfinder(g, pill, Theme.Gold, Theme.DpiF(6), Theme.DpiF(1.5F))
                End If
                If Focused AndAlso ShowFocusCues AndAlso active Then
                    Using p As New Pen(Theme.OnInkMuted, 1) With {.DashStyle = Drawing2D.DashStyle.Dot}
                        g.DrawRectangle(p, r.X + 3, r.Y + 3, r.Width - 7, r.Height - 7)
                    End Using
                End If
            Next
            ' Gold bar on the active row's left edge; it glides between rows.
            If _indicator.Height > 1 Then
                Dim ind = _indicator
                Gfx.Glow(g, New PointF(ind.X, ind.Y + ind.Height / 2), ind.Height * 0.9F, Theme.Gold, 50)
                Gfx.FillRounded(g, Theme.Gold, ind, ind.Width / 2)
            End If
            PaintToggle(g)
        End Sub

        Private Function ShortcutFor(index As Integer) As String
            Dim n = _items.Take(index + 1).Count(Function(it) it.Visible)
            Return If(n >= 1 AndAlso n <= 8, "Ctrl+" & n, Nothing)
        End Function

        Private Sub PaintToggle(g As Graphics)
            Dim r = _toggleRect
            Using p As New Pen(Theme.InkLine, 1)
                g.DrawLine(p, r.X, r.Y - Theme.Dpi(6), r.Right, r.Y - Theme.Dpi(6))
            End Using
            If _hoverToggle Then Gfx.FillRounded(g, Color.FromArgb(14, Color.White), New RectangleF(r.X, r.Y, r.Width, r.Height), Theme.DpiF(Theme.RadiusSmall))
            Dim fore = If(_hoverToggle, Color.White, Theme.OnInkMuted)
            If _collapsed Then
                Gfx.Glyph(g, Glyphs.ChevronRight, 9.0F, fore, r)
            Else
                Gfx.Glyph(g, Glyphs.ChevronLeft, 9.0F, fore, New Rectangle(r.X + Theme.Dpi(12), r.Y, Theme.Dpi(24), r.Height))
                Gfx.Text(g, "Collapse menu", Theme.Small, fore, New Rectangle(r.X + Theme.Dpi(48), r.Y, r.Width - Theme.Dpi(52), r.Height),
                         TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.EndEllipsis)
            End If
        End Sub

        ''' <summary>Navy tooltip with white text (no grey Windows tooltip).</summary>
        Private Sub DrawTip(sender As Object, e As DrawToolTipEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Using b As New SolidBrush(Theme.InkDeep)
                g.FillRectangle(b, e.Bounds)
            End Using
            Using p As New Pen(Theme.Gold, 1)
                g.DrawLine(p, e.Bounds.Left, e.Bounds.Top, e.Bounds.Left, e.Bounds.Bottom)
            End Using
            Gfx.Text(g, e.ToolTipText, Theme.Label, Color.White, e.Bounds, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                _slide.Dispose()
                _tip.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
