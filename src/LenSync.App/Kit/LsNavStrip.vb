Option Strict On
Option Explicit On
Option Infer On

Imports System.ComponentModel

Namespace Kit

    Public Class LsNavItem
        Public ReadOnly Property Key As String
        Public ReadOnly Property Text As String
        Public ReadOnly Property Glyph As String
        Friend Property Bounds As Rectangle

        Public Sub New(key As String, text As String, Optional glyph As String = Nothing)
            Me.Key = key
            Me.Text = text
            Me.Glyph = If(glyph, String.Empty)
        End Sub
    End Class

    ''' <summary>
    ''' Text tabs on the dark top strip (PLAN.md §5). The active tab is white with viewfinder brackets around it;
    ''' others are grey and turn white on hover. Left/Right move between tabs when the strip has focus.
    ''' </summary>
    <DefaultEvent("SelectedChanged")>
    Public Class LsNavStrip
        Inherits Control

        Private ReadOnly _items As New List(Of LsNavItem)
        Private _selected As Integer = -1
        Private _hover As Integer = -1
        Private _showGlyphs As Boolean = True
        ' The gold indicator glides from the old tab to the new one.
        Private ReadOnly _slide As New Timer With {.Interval = Theme.FrameMs}
        Private _slideStart As DateTime
        Private _fromRect As RectangleF
        Private _indicator As RectangleF

        Public Event SelectedChanged As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable Or ControlStyles.SupportsTransparentBackColor, True)
            BackColor = Theme.Ink
            Font = Theme.Nav
            TabStop = True
            AddHandler _slide.Tick, Sub(s, e)
                                        Dim t = Theme.EaseOut((DateTime.Now - _slideStart).TotalMilliseconds / Theme.SlideMs)
                                        Dim target = TargetRect()
                                        _indicator = New RectangleF(CSng(_fromRect.X + (target.X - _fromRect.X) * t), target.Y,
                                                                    CSng(_fromRect.Width + (target.Width - _fromRect.Width) * t), target.Height)
                                        If t >= 1 Then _slide.Stop()
                                        Invalidate()
                                    End Sub
        End Sub

        Public Sub AddItem(key As String, text As String, Optional glyph As String = Nothing)
            _items.Add(New LsNavItem(key, text, glyph))
            LayoutItems()
        End Sub

        ''' <summary>Glyphs beside the tab names; the shell turns them off when the window is too narrow.</summary>
        Public Property ShowGlyphs As Boolean
            Get
                Return _showGlyphs
            End Get
            Set(value As Boolean)
                If value = _showGlyphs Then Return
                _showGlyphs = value
                LayoutItems()
            End Set
        End Property

        ''' <summary>Width the tabs need with glyphs shown.</summary>
        Public Function PreferredStripWidth(withGlyphs As Boolean) As Integer
            Return _items.Sum(Function(it) ItemWidth(it, withGlyphs))
        End Function

        Private Function TargetRect() As RectangleF
            If _selected < 0 Then Return RectangleF.Empty
            Dim b = _items(_selected).Bounds
            Dim barH = Theme.Dpi(Theme.AccentRule)
            Return New RectangleF(b.Left + Theme.Dpi(14), Height - barH, b.Width - Theme.Dpi(28), barH)
        End Function

        Public ReadOnly Property SelectedKey As String
            Get
                Return If(_selected >= 0, _items(_selected).Key, Nothing)
            End Get
        End Property

        Public Sub SelectKey(key As String)
            Dim i = _items.FindIndex(Function(it) it.Key = key)
            If i >= 0 Then SelectIndex(i)
        End Sub

        Public Sub SelectIndex(i As Integer)
            If i < 0 OrElse i >= _items.Count OrElse i = _selected Then Return
            Dim had = _selected >= 0 AndAlso _indicator.Width > 0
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

        Public ReadOnly Property Count As Integer
            Get
                Return _items.Count
            End Get
        End Property

        ''' <summary>Width the tabs need as they are drawn now.</summary>
        Public Function PreferredStripWidth() As Integer
            Return PreferredStripWidth(_showGlyphs)
        End Function

        Private Function ItemWidth(it As LsNavItem, withGlyph As Boolean) As Integer
            Return Gfx.MeasureLine(it.Text, Font).Width + Theme.Dpi(32) + If(withGlyph AndAlso it.Glyph.Length > 0, Theme.Dpi(24), 0)
        End Function

        Private Sub LayoutItems()
            Dim x = 0
            For Each it In _items
                Dim w = ItemWidth(it, _showGlyphs)
                it.Bounds = New Rectangle(x, 0, w, Height)
                x += w
            Next
            If Not _slide.Enabled Then _indicator = TargetRect()
            Invalidate()
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _slide.Dispose()
            MyBase.Dispose(disposing)
        End Sub

        Protected Overrides Sub OnSizeChanged(e As EventArgs)
            MyBase.OnSizeChanged(e)
            LayoutItems()
        End Sub

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim i = _items.FindIndex(Function(it) it.Bounds.Contains(e.Location))
            If i <> _hover Then
                _hover = i
                Cursor = If(i >= 0, Cursors.Hand, Cursors.Default)
                Invalidate()
            End If
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hover = -1
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            Dim i = _items.FindIndex(Function(it) it.Bounds.Contains(e.Location))
            If i >= 0 Then SelectIndex(i)
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            If keyData = Keys.Left OrElse keyData = Keys.Right Then Return True
            Return MyBase.IsInputKey(keyData)
        End Function

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Right Then SelectIndex(Math.Min(_items.Count - 1, _selected + 1))
            If e.KeyCode = Keys.Left Then SelectIndex(Math.Max(0, _selected - 1))
        End Sub

        Protected Overrides Sub OnGotFocus(e As EventArgs)
            Invalidate()
            MyBase.OnGotFocus(e)
        End Sub

        Protected Overrides Sub OnLostFocus(e As EventArgs)
            Invalidate()
            MyBase.OnLostFocus(e)
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            ' Paint the parent's background through (the top strip is a gradient).
            If BackColor.A = 255 Then g.Clear(BackColor)
            For i = 0 To _items.Count - 1
                Dim it = _items(i)
                Dim active = i = _selected
                Dim pill As New RectangleF(it.Bounds.Left + Theme.DpiF(4), it.Bounds.Top + Theme.DpiF(12), it.Bounds.Width - Theme.DpiF(8), it.Bounds.Height - Theme.DpiF(24))
                If active Then
                    Gfx.FillRounded(g, Theme.GlassOnInk, pill, Theme.DpiF(Theme.RadiusSmall))
                ElseIf i = _hover Then
                    Gfx.FillRounded(g, Color.FromArgb(12, Color.White), pill, Theme.DpiF(Theme.RadiusSmall))
                End If
                Dim fore = If(active OrElse i = _hover, Color.White, Theme.OnInkMuted)
                Dim tw = Gfx.MeasureLine(it.Text, Font).Width
                Dim th = Gfx.MeasureLine(it.Text, Font).Height
                Dim withGlyph = _showGlyphs AndAlso it.Glyph.Length > 0
                Dim contentW = tw + If(withGlyph, Theme.Dpi(24), 0)
                Dim cx = it.Bounds.Left + (it.Bounds.Width - contentW) \ 2
                If withGlyph Then
                    Gfx.Glyph(g, it.Glyph, 10.5F, If(active, Theme.Gold, fore), New Rectangle(cx, it.Bounds.Top, Theme.Dpi(18), it.Bounds.Height))
                    cx += Theme.Dpi(24)
                End If
                Gfx.Text(g, it.Text, Font, fore, New Rectangle(cx, it.Bounds.Top, tw + Theme.Dpi(4), it.Bounds.Height))
                If active AndAlso Not _slide.Enabled Then
                    ' Viewfinder brackets mark the active tab once the indicator has arrived.
                    Gfx.Viewfinder(g, pill, Theme.Gold, Theme.DpiF(6), Theme.DpiF(1.5F))
                End If
                If Focused AndAlso ShowFocusCues AndAlso active Then
                    Using p As New Pen(Theme.OnInkMuted, 1) With {.DashStyle = Drawing2D.DashStyle.Dot}
                        g.DrawRectangle(p, it.Bounds.X + 2, 4, it.Bounds.Width - 5, Height - 9)
                    End Using
                End If
            Next
            ' Gold indicator along the bottom edge, rounded on top; it slides between tabs.
            If _indicator.Width > 1 Then
                Dim ind = _indicator
                Gfx.Glow(g, New PointF(ind.X + ind.Width / 2, Height), ind.Width * 0.6F, Theme.Gold, 60)
                Gfx.FillRounded(g, Theme.Gold, New RectangleF(ind.X, ind.Y, ind.Width, ind.Height + Theme.DpiF(3)), Theme.DpiF(2))
            End If
        End Sub

    End Class

End Namespace
