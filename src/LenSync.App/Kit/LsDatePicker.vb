Option Strict On
Option Explicit On
Option Infer On

Imports System.ComponentModel
Imports System.Globalization

Namespace Kit

    ''' <summary>
    ''' Small owner-drawn month grid used inside <see cref="LsDatePicker"/>'s pop-up. Days before
    ''' <see cref="MinDate"/> are faded and can't be picked. Keyboard: arrows move, PgUp/PgDn change month, Enter picks.
    ''' </summary>
    Public Class LsMiniCalendar
        Inherits Control

        Private _month As DateTime
        Private _value As DateTime
        Private _cursor As DateTime
        Private _hoverDay As DateTime?
        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")

        Public Property MinDate As DateTime = DateTime.MinValue
        Public Event DatePicked As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable, True)
            BackColor = Theme.White
            Font = Theme.Small
            Size = Theme.Dpi(7 * 38 + 24, 44 + 26 + 6 * 34 + 14)
            Value = DateTime.Today
        End Sub

        Public Property Value As DateTime
            Get
                Return _value
            End Get
            Set(v As DateTime)
                _value = v.Date
                _cursor = _value
                _month = New DateTime(_value.Year, _value.Month, 1)
                Invalidate()
            End Set
        End Property

        Private ReadOnly Property CellW As Integer
            Get
                Return Theme.Dpi(38)
            End Get
        End Property

        Private ReadOnly Property CellH As Integer
            Get
                Return Theme.Dpi(34)
            End Get
        End Property

        Private ReadOnly Property GridTop As Integer
            Get
                Return Theme.Dpi(44 + 26)
            End Get
        End Property

        Private ReadOnly Property GridLeft As Integer
            Get
                Return Theme.Dpi(12)
            End Get
        End Property

        ''' <summary>First cell shown: the Monday on or before the 1st (weeks start Monday, ISO).</summary>
        Private ReadOnly Property FirstCell As DateTime
            Get
                Dim w = CInt(_month.DayOfWeek)
                Dim back = If(w = 0, 6, w - 1)
                Return _month.AddDays(-back)
            End Get
        End Property

        Private Function DayAt(p As Point) As DateTime?
            If p.Y < GridTop OrElse p.X < GridLeft Then Return Nothing
            Dim col = (p.X - GridLeft) \ CellW, row = (p.Y - GridTop) \ CellH
            If col > 6 OrElse row > 5 Then Return Nothing
            Return FirstCell.AddDays(row * 7 + col)
        End Function

        Private ReadOnly Property PrevRect As Rectangle
            Get
                Return New Rectangle(Width - Theme.Dpi(84), Theme.Dpi(8), Theme.Dpi(34), Theme.Dpi(30))
            End Get
        End Property

        Private ReadOnly Property NextRect As Rectangle
            Get
                Return New Rectangle(Width - Theme.Dpi(46), Theme.Dpi(8), Theme.Dpi(34), Theme.Dpi(30))
            End Get
        End Property

        Private Sub ShiftMonth(n As Integer)
            _month = _month.AddMonths(n)
            Invalidate()
        End Sub

        Private Sub Pick(d As DateTime)
            If d < MinDate.Date Then Return
            _value = d
            _cursor = d
            Invalidate()
            RaiseEvent DatePicked(Me, EventArgs.Empty)
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            Focus()
            If PrevRect.Contains(e.Location) Then ShiftMonth(-1) : Return
            If NextRect.Contains(e.Location) Then ShiftMonth(1) : Return
            Dim d = DayAt(e.Location)
            If d.HasValue Then Pick(d.Value)
        End Sub

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim d = DayAt(e.Location)
            If Not Nullable.Equals(d, _hoverDay) Then
                _hoverDay = d
                Invalidate()
            End If
            Cursor = If((d.HasValue AndAlso d.Value >= MinDate.Date) OrElse PrevRect.Contains(e.Location) OrElse NextRect.Contains(e.Location), Cursors.Hand, Cursors.Default)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hoverDay = Nothing
            Invalidate()
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Select Case keyData
                Case Keys.Left, Keys.Right, Keys.Up, Keys.Down, Keys.Enter, Keys.PageUp, Keys.PageDown
                    Return True
            End Select
            Return MyBase.IsInputKey(keyData)
        End Function

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            Dim moved = True
            Select Case e.KeyCode
                Case Keys.Left : _cursor = _cursor.AddDays(-1)
                Case Keys.Right : _cursor = _cursor.AddDays(1)
                Case Keys.Up : _cursor = _cursor.AddDays(-7)
                Case Keys.Down : _cursor = _cursor.AddDays(7)
                Case Keys.PageUp : _cursor = _cursor.AddMonths(-1)
                Case Keys.PageDown : _cursor = _cursor.AddMonths(1)
                Case Keys.Enter
                    Pick(_cursor)
                    moved = False
                Case Else : moved = False
            End Select
            If moved Then
                _month = New DateTime(_cursor.Year, _cursor.Month, 1)
                Invalidate()
                e.Handled = True
            End If
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(Theme.White)
            Gfx.Text(g, _month.ToString("MMMM yyyy", _en), Theme.BodyBold, Theme.Ink, New Rectangle(GridLeft + Theme.Dpi(4), Theme.Dpi(8), Width - Theme.Dpi(110), Theme.Dpi(30)))
            Gfx.Glyph(g, Glyphs.ChevronLeft, 9.0F, Theme.Charcoal, PrevRect)
            Gfx.Glyph(g, Glyphs.ChevronRight, 9.0F, Theme.Charcoal, NextRect)
            Dim names = {"Mo", "Tu", "We", "Th", "Fr", "Sa", "Su"}
            For i = 0 To 6
                Gfx.Text(g, names(i), Theme.Caption, Theme.Slate, New Rectangle(GridLeft + i * CellW, Theme.Dpi(44), CellW, Theme.Dpi(22)), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Next
            Dim today = LenSync.Core.Common.Clock.Today
            For i = 0 To 41
                Dim d = FirstCell.AddDays(i)
                Dim r As New Rectangle(GridLeft + (i Mod 7) * CellW, GridTop + (i \ 7) * CellH, CellW, CellH)
                Dim cell As New RectangleF(r.X + Theme.DpiF(3), r.Y + Theme.DpiF(2), r.Width - Theme.DpiF(6), r.Height - Theme.DpiF(4))
                Dim inMonth = d.Month = _month.Month
                Dim disabled = d < MinDate.Date
                Dim selected = d = _value
                Dim fore = If(disabled, Theme.Mist, If(inMonth, Theme.Ink, Theme.Silver))
                If selected Then
                    Gfx.FillRounded(g, Theme.Ink, cell, Theme.DpiF(6))
                    fore = Color.White
                ElseIf Not disabled AndAlso _hoverDay.HasValue AndAlso _hoverDay.Value = d Then
                    Gfx.FillRounded(g, Theme.SnowHover, cell, Theme.DpiF(6))
                End If
                If d = today AndAlso Not selected Then Gfx.DrawRounded(g, Theme.GoldDeep, cell, Theme.DpiF(6), Theme.DpiF(1.25F))
                If Focused AndAlso d = _cursor AndAlso Not selected Then Gfx.DrawRounded(g, Theme.Slate, cell, Theme.DpiF(6), Theme.DpiF(1), dashed:=True)
                Gfx.Text(g, d.Day.ToString(), If(selected OrElse d = today, Theme.Label, Theme.Small), fore, r, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Next
        End Sub

    End Class

    ''' <summary>
    ''' Date field in the kit style: shows "Dec 25, 2026" with a calendar glyph and opens an
    ''' <see cref="LsMiniCalendar"/> below it. Used for settings and report ranges, never for appointment times
    ''' (those come only from the availability calendar, CLAUDE.md).
    ''' </summary>
    <DefaultEvent("ValueChanged")>
    Public Class LsDatePicker
        Inherits Control

        Private _value As DateTime = DateTime.Today
        Private _label As String = String.Empty
        Private _hover As Boolean
        Private _error As String = String.Empty
        Private _popup As ToolStripDropDown
        Private _cal As LsMiniCalendar
        Private _closedAt As DateTime = DateTime.MinValue

        Public Property MinDate As DateTime = DateTime.MinValue
        Public Event ValueChanged As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable, True)
            Font = Theme.Body
            Cursor = Cursors.Hand
            TabStop = True
            Width = Theme.Dpi(180)
            Height = PreferredFieldHeight()
        End Sub

        Public Property Value As DateTime
            Get
                Return _value
            End Get
            Set(v As DateTime)
                If v.Date = _value Then Return
                _value = v.Date
                _error = String.Empty
                Invalidate()
                RaiseEvent ValueChanged(Me, EventArgs.Empty)
            End Set
        End Property

        Public Property LabelText As String
            Get
                Return _label
            End Get
            Set(v As String)
                _label = If(v, String.Empty)
                Height = PreferredFieldHeight()
                Invalidate()
            End Set
        End Property

        Public Sub SetError(message As String)
            _error = If(message, String.Empty)
            Invalidate()
        End Sub

        Public Function PreferredFieldHeight() As Integer
            Return Theme.Dpi(Theme.InputHeight) + Theme.Dpi(Theme.FieldErrorHeight) + If(_label.Length > 0, Theme.Dpi(Theme.FieldLabelHeight), 0)
        End Function

        Private ReadOnly Property BoxRect As Rectangle
            Get
                Dim top = If(_label.Length > 0, Theme.Dpi(Theme.FieldLabelHeight), 0)
                Return New Rectangle(0, top, Width - 1, Theme.Dpi(Theme.InputHeight))
            End Get
        End Property

        Private Sub OpenPopup()
            If Not Enabled OrElse (DateTime.Now - _closedAt).TotalMilliseconds < 200 Then Return
            If _popup Is Nothing Then
                _cal = New LsMiniCalendar()
                AddHandler _cal.DatePicked, Sub(s, e)
                                                Value = _cal.Value
                                                _popup.Close()
                                                Focus()
                                            End Sub
                Dim host As New ToolStripControlHost(_cal) With {.Margin = Padding.Empty, .Padding = Padding.Empty, .AutoSize = False, .Size = _cal.Size}
                _popup = New ToolStripDropDown With {.Padding = New Padding(1), .BackColor = Theme.Silver, .DropShadowEnabled = True}
                _popup.Items.Add(host)
                AddHandler _popup.Closed, Sub(s, e)
                                              _closedAt = DateTime.Now
                                              Invalidate()
                                          End Sub
            End If
            _cal.MinDate = MinDate
            _cal.Value = _value
            _popup.Show(Me, New Point(BoxRect.Left, BoxRect.Bottom + Theme.Dpi(2)))
            _cal.Focus()
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            If e.Button = MouseButtons.Left AndAlso BoxRect.Contains(e.Location) Then
                Focus()
                OpenPopup()
            End If
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Return keyData = Keys.Enter OrElse keyData = Keys.Space OrElse keyData = Keys.Down OrElse MyBase.IsInputKey(keyData)
        End Function

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If e.KeyCode = Keys.Enter OrElse e.KeyCode = Keys.Space OrElse e.KeyCode = Keys.F4 OrElse (e.Alt AndAlso e.KeyCode = Keys.Down) Then
                OpenPopup()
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
            Dim hasError = _error.Length > 0
            Dim border = If(Not Enabled, Theme.Mist, If(hasError OrElse Focused OrElse isOpen, Theme.Ink, If(_hover, Theme.Slate, Theme.Silver)))
            Gfx.DrawRounded(g, border, b, Theme.DpiF(Theme.RadiusSmall), If(hasError, Theme.DpiF(2), If(Focused OrElse isOpen, Theme.DpiF(1.5F), Theme.DpiF(1))))
            Gfx.Glyph(g, Glyphs.Calendar, 10.0F, If(Enabled, Theme.Charcoal, Theme.Silver), New Rectangle(b.Left + Theme.Dpi(10), b.Top, Theme.Dpi(20), b.Height))
            Gfx.Text(g, _value.ToString(Theme.DateFormat, CultureInfo.GetCultureInfo("en-US")), Theme.Body, If(Enabled, Theme.Ink, Theme.Silver), New Rectangle(b.Left + Theme.Dpi(38), b.Top, b.Width - Theme.Dpi(64), b.Height))
            Gfx.Glyph(g, Glyphs.ChevronDown, 8.0F, If(Enabled, Theme.Charcoal, Theme.Silver), New Rectangle(b.Right - Theme.Dpi(30), b.Top, Theme.Dpi(20), b.Height))
            If hasError Then
                Dim mr As New Rectangle(0, b.Bottom + Theme.Dpi(4), Width, Theme.Dpi(Theme.FieldErrorHeight) - Theme.Dpi(4))
                Gfx.Glyph(g, Glyphs.ErrorBadge, 9.0F, Theme.Ink, New Rectangle(0, mr.Top, Theme.Dpi(16), mr.Height))
                Gfx.Text(g, _error, Theme.Label, Theme.Ink, New Rectangle(Theme.Dpi(20), mr.Top, Width - Theme.Dpi(20), mr.Height))
            End If
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing AndAlso _popup IsNot Nothing Then _popup.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
