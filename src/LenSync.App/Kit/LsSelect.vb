Option Strict On
Option Explicit On
Option Infer On

Imports System.ComponentModel

Namespace Kit

    Public Class LsSelectItem
        Public ReadOnly Property Text As String
        Public ReadOnly Property Value As Object

        Public Sub New(text As String, value As Object)
            Me.Text = text
            Me.Value = value
        End Sub

        Public Overrides Function ToString() As String
            Return Text
        End Function
    End Class

    ''' <summary>
    ''' Owner-drawn drop-down list in the kit style (no stock ComboBox chrome). Click, Enter, Space, F4 or
    ''' Alt+Down opens it; Up/Down change the choice without opening.
    ''' </summary>
    <DefaultEvent("SelectionChanged")>
    Public Class LsSelect
        Inherits Control

        Private ReadOnly _items As New List(Of LsSelectItem)
        Private _index As Integer = -1
        Private _hover As Boolean
        Private _label As String = String.Empty
        Private _placeholder As String = "Choose…"
        Private _popup As ToolStripDropDown
        Private _list As ListBox
        Private _closedAt As DateTime = DateTime.MinValue

        Public Event SelectionChanged As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable, True)
            Font = Theme.Body
            Cursor = Cursors.Hand
            TabStop = True
            Height = PreferredFieldHeight()
            Width = Theme.Dpi(160)
        End Sub

        Public ReadOnly Property Items As List(Of LsSelectItem)
            Get
                Return _items
            End Get
        End Property

        Public Property LabelText As String
            Get
                Return _label
            End Get
            Set(value As String)
                _label = If(value, String.Empty)
                Height = PreferredFieldHeight()
                Invalidate()
            End Set
        End Property

        Public Property Placeholder As String
            Get
                Return _placeholder
            End Get
            Set(value As String)
                _placeholder = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        Public Property SelectedIndex As Integer
            Get
                Return _index
            End Get
            Set(value As Integer)
                Dim v = Math.Max(-1, Math.Min(value, _items.Count - 1))
                If v = _index Then Return
                _index = v
                Invalidate()
                RaiseEvent SelectionChanged(Me, EventArgs.Empty)
            End Set
        End Property

        Public ReadOnly Property SelectedItem As LsSelectItem
            Get
                Return If(_index >= 0 AndAlso _index < _items.Count, _items(_index), Nothing)
            End Get
        End Property

        Public ReadOnly Property SelectedValue As Object
            Get
                Dim it = SelectedItem
                Return If(it Is Nothing, Nothing, it.Value)
            End Get
        End Property

        ''' <summary>Selects the first item whose value equals <paramref name="value"/>.</summary>
        Public Sub SelectValue(value As Object)
            SelectedIndex = _items.FindIndex(Function(i) Object.Equals(i.Value, value))
        End Sub

        Public Function PreferredFieldHeight() As Integer
            Return Theme.Dpi(Theme.InputHeight) + If(_label.Length > 0, Theme.Dpi(Theme.FieldLabelHeight), 0)
        End Function

        Private ReadOnly Property BoxRect As Rectangle
            Get
                Dim top = If(_label.Length > 0, Theme.Dpi(Theme.FieldLabelHeight), 0)
                Return New Rectangle(0, top, Width - 1, Theme.Dpi(Theme.InputHeight))
            End Get
        End Property

        ' ---------------------------------------------------------------- popup
        Private Sub OpenPopup()
            If _items.Count = 0 OrElse Not Enabled Then Return
            ' A click that closed the popup shouldn't immediately reopen it.
            If (DateTime.Now - _closedAt).TotalMilliseconds < 200 Then Return
            If _popup Is Nothing Then BuildPopup()
            _list.Items.Clear()
            For Each it In _items
                _list.Items.Add(it)
            Next
            _list.ItemHeight = Theme.Dpi(32)
            Dim visible = Math.Min(_items.Count, 9)
            _list.Size = New Size(BoxRect.Width, visible * _list.ItemHeight + 2)
            _list.SelectedIndex = Math.Max(0, _index)
            _list.TopIndex = Math.Max(0, _list.SelectedIndex - 3)
            _popup.Show(Me, New Point(BoxRect.Left, BoxRect.Bottom + Theme.Dpi(2)))
            _list.Focus()
        End Sub

        Private Sub BuildPopup()
            _list = New ListBox With {
                .BorderStyle = BorderStyle.None,
                .DrawMode = DrawMode.OwnerDrawFixed,
                .IntegralHeight = False,
                .Font = Theme.Body,
                .BackColor = Theme.White
            }
            AddHandler _list.DrawItem, AddressOf DrawListItem
            AddHandler _list.MouseClick, Sub(s, e) CommitFromList()
            AddHandler _list.KeyDown, Sub(s, e)
                                          If e.KeyCode = Keys.Enter OrElse e.KeyCode = Keys.Space Then
                                              CommitFromList()
                                              e.Handled = True
                                          ElseIf e.KeyCode = Keys.Escape Then
                                              _popup.Close()
                                              e.Handled = True
                                          End If
                                      End Sub
            Dim host As New ToolStripControlHost(_list) With {.Margin = Padding.Empty, .Padding = Padding.Empty, .AutoSize = False}
            _popup = New ToolStripDropDown With {.Padding = New Padding(1), .AutoClose = True, .DropShadowEnabled = True, .BackColor = Theme.Silver}
            _popup.Items.Add(host)
            AddHandler _popup.Opening, Sub(s, e) host.Size = _list.Size
            AddHandler _popup.Closed, Sub(s, e)
                                          _closedAt = DateTime.Now
                                          Invalidate()
                                      End Sub
        End Sub

        Private Sub CommitFromList()
            If _list.SelectedIndex >= 0 Then SelectedIndex = _list.SelectedIndex
            _popup.Close()
            Focus()
        End Sub

        Private Sub DrawListItem(sender As Object, e As DrawItemEventArgs)
            If e.Index < 0 Then Return
            Dim selected = (e.State And DrawItemState.Selected) = DrawItemState.Selected
            Using b As New SolidBrush(If(selected, Theme.Ink, Theme.White))
                e.Graphics.FillRectangle(b, e.Bounds)
            End Using
            Dim r As New Rectangle(e.Bounds.X + Theme.Dpi(12), e.Bounds.Y, e.Bounds.Width - Theme.Dpi(36), e.Bounds.Height)
            Gfx.Text(e.Graphics, _items(e.Index).Text, Theme.Body, If(selected, Color.White, Theme.Ink), r)
            If e.Index = _index Then
                Gfx.Glyph(e.Graphics, Glyphs.Check, 9.0F, If(selected, Color.White, Theme.Ink), New Rectangle(e.Bounds.Right - Theme.Dpi(30), e.Bounds.Y, Theme.Dpi(20), e.Bounds.Height))
            End If
        End Sub

        ' ---------------------------------------------------------------- input
        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            If e.Button = MouseButtons.Left AndAlso BoxRect.Contains(e.Location) Then
                Focus()
                OpenPopup()
            End If
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Select Case keyData And Keys.KeyCode
                Case Keys.Up, Keys.Down, Keys.Enter, Keys.Space
                    Return True
            End Select
            Return MyBase.IsInputKey(keyData)
        End Function

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.F4 OrElse (e.Alt AndAlso e.KeyCode = Keys.Down) OrElse e.KeyCode = Keys.Space OrElse e.KeyCode = Keys.Enter Then
                OpenPopup()
                e.Handled = True
            ElseIf e.KeyCode = Keys.Down Then
                SelectedIndex = Math.Min(_items.Count - 1, _index + 1)
                e.Handled = True
            ElseIf e.KeyCode = Keys.Up Then
                SelectedIndex = Math.Max(0, _index - 1)
                e.Handled = True
            End If
        End Sub

        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            _hover = True
            Invalidate()
            MyBase.OnMouseEnter(e)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            _hover = False
            Invalidate()
            MyBase.OnMouseLeave(e)
        End Sub

        Protected Overrides Sub OnGotFocus(e As EventArgs)
            Invalidate()
            MyBase.OnGotFocus(e)
        End Sub

        Protected Overrides Sub OnLostFocus(e As EventArgs)
            Invalidate()
            MyBase.OnLostFocus(e)
        End Sub

        Protected Overrides Sub OnEnabledChanged(e As EventArgs)
            Invalidate()
            MyBase.OnEnabledChanged(e)
        End Sub

        ' ---------------------------------------------------------------- paint
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Theme.White))
            If _label.Length > 0 Then
                Gfx.Text(g, _label, Theme.Label, Theme.Charcoal, New Rectangle(0, 0, Width, Theme.Dpi(Theme.FieldLabelHeight) - Theme.Dpi(4)), TextFormatFlags.Left Or TextFormatFlags.Bottom)
            End If
            Dim b = BoxRect
            Dim isOpen = _popup IsNot Nothing AndAlso _popup.Visible
            Gfx.FillRounded(g, If(Enabled, Theme.White, Theme.Snow), b, Theme.DpiF(Theme.RadiusSmall))
            Dim border = If(Not Enabled, Theme.Mist, If(Focused OrElse isOpen, Theme.Ink, If(_hover, Theme.Slate, Theme.Silver)))
            Gfx.DrawRounded(g, border, b, Theme.DpiF(Theme.RadiusSmall), If(Focused OrElse isOpen, Theme.DpiF(1.5F), Theme.DpiF(1)))
            Dim it = SelectedItem
            Dim textColor = If(Not Enabled, Theme.Silver, If(it Is Nothing, Theme.Slate, Theme.Ink))
            Gfx.Text(g, If(it Is Nothing, _placeholder, it.Text), Theme.Body, textColor, New Rectangle(b.Left + Theme.Dpi(12), b.Top, b.Width - Theme.Dpi(44), b.Height))
            Gfx.Glyph(g, Glyphs.ChevronDown, 8.0F, If(Enabled, Theme.Charcoal, Theme.Silver), New Rectangle(b.Right - Theme.Dpi(34), b.Top, Theme.Dpi(24), b.Height))
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                If _popup IsNot Nothing Then _popup.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
