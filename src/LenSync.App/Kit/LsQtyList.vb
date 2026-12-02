Option Strict On
Option Explicit On
Option Infer On

Namespace Kit

    ''' <summary>One line of an <see cref="LsQtyList"/>.</summary>
    Public NotInheritable Class LsQtyRow
        Public Property Key As Integer
        Public Property Title As String = String.Empty
        Public Property Detail As String = String.Empty
        Public Property Qty As Integer
    End Class

    ''' <summary>
    ''' A list of items with a − / + quantity stepper on each line (appointment add-ons). Lines with a quantity
    ''' are shown in semibold with an Ink count; zero shows a dash. Keyboard: Up/Down choose a line, + / − or
    ''' Right / Left change it.
    ''' </summary>
    Public Class LsQtyList
        Inherits Control

        Private ReadOnly _rows As New List(Of LsQtyRow)
        Private _focusRow As Integer
        Private _hover As (Row As Integer, Part As Integer) = (-1, 0)

        Public Property MaxQty As Integer = 20
        Public Property EmptyText As String = "Nothing to add."
        Public Event QuantityChanged As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable, True)
            BackColor = Theme.White
            TabStop = True
            Width = Theme.Dpi(360)
            Height = PreferredHeight()
        End Sub

        Public Sub SetRows(rows As IEnumerable(Of LsQtyRow))
            _rows.Clear()
            _rows.AddRange(rows)
            _focusRow = 0
            Height = PreferredHeight()
            Invalidate()
        End Sub

        Public ReadOnly Property Rows As IReadOnlyList(Of LsQtyRow)
            Get
                Return _rows
            End Get
        End Property

        Public Sub SetQty(key As Integer, qty As Integer)
            Dim r = _rows.FirstOrDefault(Function(x) x.Key = key)
            If r Is Nothing Then Return
            r.Qty = Math.Max(0, Math.Min(MaxQty, qty))
            Invalidate()
        End Sub

        Public Function PreferredHeight() As Integer
            Return Math.Max(1, _rows.Count) * RowH + 1
        End Function

        Private ReadOnly Property RowH As Integer
            Get
                Return Theme.Dpi(46)
            End Get
        End Property

        Private Function MinusRect(i As Integer) As Rectangle
            Dim s = Theme.Dpi(30)
            Return New Rectangle(Width - Theme.Dpi(8) - s * 2 - Theme.Dpi(32), i * RowH + (RowH - s) \ 2, s, s)
        End Function

        Private Function PlusRect(i As Integer) As Rectangle
            Dim s = Theme.Dpi(30)
            Return New Rectangle(Width - Theme.Dpi(8) - s, i * RowH + (RowH - s) \ 2, s, s)
        End Function

        Private Sub Change(i As Integer, delta As Integer)
            If i < 0 OrElse i >= _rows.Count Then Return
            Dim r = _rows(i)
            Dim q = Math.Max(0, Math.Min(MaxQty, r.Qty + delta))
            If q = r.Qty Then Return
            r.Qty = q
            Invalidate()
            RaiseEvent QuantityChanged(Me, EventArgs.Empty)
        End Sub

        Private Function HitTest(p As Point) As (Row As Integer, Part As Integer)
            Dim i = p.Y \ RowH
            If i < 0 OrElse i >= _rows.Count Then Return (-1, 0)
            If MinusRect(i).Contains(p) Then Return (i, -1)
            If PlusRect(i).Contains(p) Then Return (i, 1)
            Return (i, 0)
        End Function

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            Focus()
            Dim h = HitTest(e.Location)
            If h.Row < 0 Then Return
            _focusRow = h.Row
            ' A click on the name adds one when there is none yet (the quickest way to pick an add-on).
            Change(h.Row, If(h.Part = 0, If(_rows(h.Row).Qty = 0, 1, 0), h.Part))
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim h = HitTest(e.Location)
            If h.Row <> _hover.Row OrElse h.Part <> _hover.Part Then
                _hover = h
                Invalidate()
            End If
            Cursor = If(h.Row >= 0, Cursors.Hand, Cursors.Default)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hover = (-1, 0)
            Invalidate()
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Select Case keyData
                Case Keys.Up, Keys.Down, Keys.Left, Keys.Right, Keys.Add, Keys.Subtract, Keys.Oemplus, Keys.OemMinus
                    Return True
            End Select
            Return MyBase.IsInputKey(keyData)
        End Function

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            Select Case e.KeyCode
                Case Keys.Up : _focusRow = Math.Max(0, _focusRow - 1)
                Case Keys.Down : _focusRow = Math.Min(_rows.Count - 1, _focusRow + 1)
                Case Keys.Right, Keys.Add, Keys.Oemplus : Change(_focusRow, 1)
                Case Keys.Left, Keys.Subtract, Keys.OemMinus : Change(_focusRow, -1)
                Case Else : Return
            End Select
            e.Handled = True
            Invalidate()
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
            Dim outer As New RectangleF(0, 0, Width - 1, Height - 1)
            Gfx.DrawRounded(g, Theme.Mist, outer, Theme.DpiF(Theme.RadiusSmall))
            If _rows.Count = 0 Then
                Gfx.Text(g, EmptyText, Theme.Small, Theme.Slate, New Rectangle(Theme.Dpi(14), 0, Width - Theme.Dpi(28), RowH))
                Return
            End If
            For i = 0 To _rows.Count - 1
                Dim r = _rows(i)
                Dim y = i * RowH
                If i > 0 Then
                    Using p As New Pen(Theme.Mist, 1)
                        g.DrawLine(p, Theme.Dpi(12), y, Width - Theme.Dpi(12), y)
                    End Using
                End If
                If Focused AndAlso i = _focusRow Then
                    Gfx.DrawRounded(g, Theme.Charcoal, New RectangleF(3, y + 3, Width - 7, RowH - 6), Theme.DpiF(4), Theme.DpiF(1), dashed:=True)
                End If
                Dim textW = MinusRect(i).Left - Theme.Dpi(24)
                Gfx.Text(g, r.Title, If(r.Qty > 0, Theme.BodyBold, Theme.Body), Theme.Ink, New Rectangle(Theme.Dpi(14), y + Theme.Dpi(5), textW, Theme.Dpi(20)))
                Gfx.Text(g, r.Detail, Theme.Hint, Theme.Slate, New Rectangle(Theme.Dpi(14), y + Theme.Dpi(25), textW, Theme.Dpi(16)))
                PaintStep(g, MinusRect(i), "−", r.Qty > 0, _hover.Row = i AndAlso _hover.Part = -1)
                PaintStep(g, PlusRect(i), "+", r.Qty < MaxQty, _hover.Row = i AndAlso _hover.Part = 1)
                Dim qr As New Rectangle(MinusRect(i).Right, y, PlusRect(i).Left - MinusRect(i).Right, RowH)
                Gfx.Text(g, If(r.Qty > 0, r.Qty.ToString(), "–"), If(r.Qty > 0, Theme.BodyBold, Theme.Body), If(r.Qty > 0, Theme.Ink, Theme.Silver),
                         qr, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Next
        End Sub

        Private Shared Sub PaintStep(g As Graphics, r As Rectangle, sign As String, enabled As Boolean, hover As Boolean)
            Dim radius = Theme.DpiF(Theme.RadiusSmall)
            If hover AndAlso enabled Then Gfx.FillRounded(g, Theme.SnowHover, r, radius)
            Gfx.DrawRounded(g, If(enabled, Theme.Silver, Theme.Mist), r, radius)
            Gfx.Text(g, sign, Theme.TitleSmall, If(enabled, Theme.Ink, Theme.Mist), r, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
        End Sub

    End Class

End Namespace
