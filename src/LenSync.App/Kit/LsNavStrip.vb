Option Strict On
Option Explicit On
Option Infer On

Imports System.ComponentModel

Namespace Kit

    Public Class LsNavItem
        Public ReadOnly Property Key As String
        Public ReadOnly Property Text As String
        Friend Property Bounds As Rectangle

        Public Sub New(key As String, text As String)
            Me.Key = key
            Me.Text = text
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

        Public Event SelectedChanged As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable, True)
            BackColor = Theme.Ink
            Font = Theme.Nav
            TabStop = True
        End Sub

        Public Sub AddItem(key As String, text As String)
            _items.Add(New LsNavItem(key, text))
            LayoutItems()
        End Sub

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
            _selected = i
            Invalidate()
            RaiseEvent SelectedChanged(Me, EventArgs.Empty)
        End Sub

        Public ReadOnly Property Count As Integer
            Get
                Return _items.Count
            End Get
        End Property

        ''' <summary>Width the tabs need.</summary>
        Public Function PreferredStripWidth() As Integer
            Return _items.Sum(Function(it) ItemWidth(it))
        End Function

        Private Function ItemWidth(it As LsNavItem) As Integer
            Return Gfx.MeasureLine(it.Text, Font).Width + Theme.Dpi(32)
        End Function

        Private Sub LayoutItems()
            Dim x = 0
            For Each it In _items
                Dim w = ItemWidth(it)
                it.Bounds = New Rectangle(x, 0, w, Height)
                x += w
            Next
            Invalidate()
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
            g.Clear(BackColor)
            For i = 0 To _items.Count - 1
                Dim it = _items(i)
                Dim active = i = _selected
                Dim fore = If(active OrElse i = _hover, Color.White, Theme.OnInkMuted)
                Gfx.Text(g, it.Text, Font, fore, it.Bounds, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
                If active Then
                    Dim tw = Gfx.MeasureLine(it.Text, Font).Width
                    Dim th = Gfx.MeasureLine(it.Text, Font).Height
                    Dim cx = it.Bounds.Left + it.Bounds.Width / 2.0F
                    Dim cy = it.Bounds.Top + it.Bounds.Height / 2.0F
                    Dim fr As New RectangleF(cx - tw / 2.0F - Theme.DpiF(10), cy - th / 2.0F - Theme.DpiF(8), tw + Theme.DpiF(20), th + Theme.DpiF(16))
                    Gfx.Viewfinder(g, fr, Theme.Gold, Theme.DpiF(6), Theme.DpiF(1.75F))
                    ' Gold bar along the strip's bottom edge under the active tab.
                    Dim barH = Theme.Dpi(Theme.AccentRule)
                    Using b As New SolidBrush(Theme.Gold)
                        g.FillRectangle(b, it.Bounds.Left + Theme.Dpi(6), Height - barH, it.Bounds.Width - Theme.Dpi(12), barH)
                    End Using
                End If
                If Focused AndAlso ShowFocusCues AndAlso active Then
                    Using p As New Pen(Theme.OnInkMuted, 1) With {.DashStyle = Drawing2D.DashStyle.Dot}
                        g.DrawRectangle(p, it.Bounds.X + 2, 4, it.Bounds.Width - 5, Height - 9)
                    End Using
                End If
            Next
        End Sub

    End Class

End Namespace
