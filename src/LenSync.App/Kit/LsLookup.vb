Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>
    ''' Type-ahead field: an <see cref="LsInput"/> that asks its host for matches while the user types
    ''' (<see cref="SearchRequested"/>) and shows them in a list under the box. Down moves into the list, Enter
    ''' picks, Esc closes. Typing after a pick clears it, so <see cref="SelectedValue"/> is always a real choice.
    ''' </summary>
    Public Class LsLookup
        Inherits LsInput

        Private ReadOnly _items As New List(Of LsSelectItem)
        Private ReadOnly _timer As New Timer With {.Interval = 220}
        Private _popup As ToolStripDropDown
        Private _list As ListBox
        Private _selected As LsSelectItem
        Private _suppress As Boolean

        ''' <summary>Raised (debounced) with the current text; answer with <see cref="SetResults"/>.</summary>
        Public Event SearchRequested(text As String)
        Public Event SelectionChanged As EventHandler

        Public Sub New()
            Glyph = Glyphs.Search
            AddHandler ValueChanged, AddressOf OnTyped
            AddHandler _timer.Tick, Sub(s, e)
                                        _timer.Stop()
                                        RaiseEvent SearchRequested(Text)
                                    End Sub
            AddHandler InnerBox.KeyDown, AddressOf BoxKeyDown
            AddHandler InnerBox.Leave, Sub(s, e) BeginInvoke(New Action(AddressOf CloseIfFocusLeft))
        End Sub

        Public ReadOnly Property SelectedItem As LsSelectItem
            Get
                Return _selected
            End Get
        End Property

        Public ReadOnly Property SelectedValue As Object
            Get
                Return If(_selected Is Nothing, Nothing, _selected.Value)
            End Get
        End Property

        ''' <summary>Shows a choice without searching (edit forms, a client just added).</summary>
        Public Sub SetSelected(item As LsSelectItem)
            _suppress = True
            Try
                _selected = item
                Text = If(item Is Nothing, String.Empty, item.Text)
            Finally
                _suppress = False
            End Try
            ClosePopup()
            RaiseEvent SelectionChanged(Me, EventArgs.Empty)
        End Sub

        Private Sub OnTyped(sender As Object, e As EventArgs)
            If _suppress Then Return
            If _selected IsNot Nothing Then
                _selected = Nothing
                RaiseEvent SelectionChanged(Me, EventArgs.Empty)
            End If
            _timer.Stop()
            _timer.Start()
        End Sub

        ''' <summary>Shows matches under the box (nothing shows when the list is empty and nothing is typed).</summary>
        Public Sub SetResults(items As IEnumerable(Of LsSelectItem), Optional emptyText As String = Nothing)
            _items.Clear()
            _items.AddRange(items)
            If Not InnerBox.Focused Then Return
            If _items.Count = 0 AndAlso (String.IsNullOrWhiteSpace(Text) OrElse emptyText Is Nothing) Then
                ClosePopup()
                Return
            End If
            OpenPopup(emptyText)
        End Sub

        Private Sub OpenPopup(emptyText As String)
            If _popup Is Nothing Then BuildPopup()
            _list.Items.Clear()
            If _items.Count = 0 Then
                _list.Items.Add(New LsSelectItem(emptyText, Nothing))
            Else
                For Each it In _items
                    _list.Items.Add(it)
                Next
            End If
            _list.ItemHeight = Theme.Dpi(36)
            Dim boxTop = If(LabelText.Length > 0, Theme.Dpi(Theme.FieldLabelHeight), 0)
            _list.Size = New Size(Width, Math.Min(_list.Items.Count, 7) * _list.ItemHeight + 2)
            _list.SelectedIndex = -1
            If Not _popup.Visible Then
                _popup.Show(Me, New Point(0, boxTop + Theme.Dpi(BoxHeight96) + Theme.Dpi(2)))
                InnerBox.Focus()
            Else
                _popup.Size = New Size(_list.Width + 2, _list.Height + 2)
            End If
        End Sub

        Private Sub BuildPopup()
            _list = New ListBox With {.BorderStyle = BorderStyle.None, .DrawMode = DrawMode.OwnerDrawFixed, .IntegralHeight = False,
                                      .Font = Theme.Body, .BackColor = Theme.White, .TabStop = False}
            AddHandler _list.DrawItem, AddressOf DrawListItem
            AddHandler _list.MouseClick, Sub(s, e) CommitFromList()
            AddHandler _list.KeyDown, Sub(s, e)
                                          If e.KeyCode = Keys.Enter Then
                                              CommitFromList()
                                              e.Handled = True
                                          ElseIf e.KeyCode = Keys.Escape Then
                                              ClosePopup()
                                              InnerBox.Focus()
                                              e.Handled = True
                                          ElseIf e.KeyCode = Keys.Up AndAlso _list.SelectedIndex <= 0 Then
                                              InnerBox.Focus()
                                              e.Handled = True
                                          End If
                                      End Sub
            AddHandler _list.Leave, Sub(s, e) BeginInvoke(New Action(AddressOf CloseIfFocusLeft))
            Dim host As New ToolStripControlHost(_list) With {.Margin = Padding.Empty, .Padding = Padding.Empty, .AutoSize = False}
            ' AutoClose off: the user keeps typing in the box while the list is open.
            _popup = New ToolStripDropDown With {.Padding = New Padding(1), .AutoClose = False, .DropShadowEnabled = True, .BackColor = Theme.Silver}
            _popup.Items.Add(host)
            AddHandler _popup.Opening, Sub(s, e) host.Size = _list.Size
        End Sub

        Private Sub CloseIfFocusLeft()
            If IsDisposed Then Return
            If InnerBox.Focused OrElse (_list IsNot Nothing AndAlso _list.Focused) Then Return
            ClosePopup()
        End Sub

        Public Sub ClosePopup()
            If _popup IsNot Nothing AndAlso _popup.Visible Then _popup.Close()
        End Sub

        Private Sub CommitFromList()
            If _list.SelectedIndex < 0 Then Return
            Dim it = TryCast(_list.SelectedItem, LsSelectItem)
            If it Is Nothing OrElse it.Value Is Nothing Then Return
            SetSelected(it)
            InnerBox.Focus()
            InnerBox.SelectionStart = InnerBox.TextLength
        End Sub

        Private Sub BoxKeyDown(sender As Object, e As KeyEventArgs)
            If _popup Is Nothing OrElse Not _popup.Visible Then Return
            If e.KeyCode = Keys.Down AndAlso _list.Items.Count > 0 Then
                _list.Focus()
                _list.SelectedIndex = 0
                e.Handled = True
                e.SuppressKeyPress = True
            ElseIf e.KeyCode = Keys.Enter AndAlso _items.Count = 1 Then
                SetSelected(_items(0))
                e.Handled = True
                e.SuppressKeyPress = True
            ElseIf e.KeyCode = Keys.Escape Then
                ClosePopup()
                e.Handled = True
                e.SuppressKeyPress = True
            End If
        End Sub

        Private Sub DrawListItem(sender As Object, e As DrawItemEventArgs)
            If e.Index < 0 Then Return
            Dim it = DirectCast(_list.Items(e.Index), LsSelectItem)
            Dim selected = (e.State And DrawItemState.Selected) = DrawItemState.Selected AndAlso it.Value IsNot Nothing
            Using b As New SolidBrush(If(selected, Theme.Ink, Theme.White))
                e.Graphics.FillRectangle(b, e.Bounds)
            End Using
            Dim r As New Rectangle(e.Bounds.X + Theme.Dpi(12), e.Bounds.Y, e.Bounds.Width - Theme.Dpi(24), e.Bounds.Height)
            Gfx.Text(e.Graphics, it.Text, Theme.Body, If(it.Value Is Nothing, Theme.Slate, If(selected, Color.White, Theme.Ink)), r)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                _timer.Dispose()
                If _popup IsNot Nothing Then _popup.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
