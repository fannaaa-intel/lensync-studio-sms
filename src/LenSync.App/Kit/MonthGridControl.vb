Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.Core.Models

Namespace Kit

    ''' <summary>
    ''' Bookings calendar month (PLAN.md §6.5): the number of sessions on each day and how busy it is. Busy level
    ''' shows as a grey shade AND a four-step bar (never shade alone); closed days are hatched and say "Closed";
    ''' today has a black ring. Cells stretch to fill the control. Click a day (or Enter) to open its week.
    ''' Keyboard: arrows move, Enter opens.
    ''' </summary>
    Public Class MonthGridControl
        Inherits Control

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly _tip As New ToolTip With {.InitialDelay = 250, .ReshowDelay = 100, .AutoPopDelay = 8000}
        Private _month As DateTime
        Private _data As CalendarMonth
        Private _hover As DateTime?
        Private _cursor As DateTime
        Private _tipText As String = String.Empty

        ''' <summary>A day was clicked or chosen with Enter.</summary>
        Public Event DayPicked(d As DateTime)

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable, True)
            BackColor = Theme.White
            TabStop = True
            Dim t = LenSync.Core.Common.Clock.Today
            _month = New DateTime(t.Year, t.Month, 1)
            _cursor = t
        End Sub

        Public ReadOnly Property Month As DateTime
            Get
                Return _month
            End Get
        End Property

        Public Sub SetData(m As CalendarMonth)
            _data = m
            If m IsNot Nothing Then _month = m.Month
            If _cursor.Month <> _month.Month OrElse _cursor.Year <> _month.Year Then _cursor = _month
            UpdateTip(_hover)
            Invalidate()
        End Sub

        ' ---------------------------------------------------------------- geometry
        Private ReadOnly Property WeekdayH As Integer
            Get
                Return Theme.Dpi(30)
            End Get
        End Property

        Private ReadOnly Property LegendH As Integer
            Get
                Return Theme.Dpi(34)
            End Get
        End Property

        Private ReadOnly Property FirstCell As DateTime
            Get
                Return _month.AddDays(-(BusinessHour.IsoWeekday(_month) - 1))
            End Get
        End Property

        Private ReadOnly Property Rows As Integer
            Get
                Dim lead = BusinessHour.IsoWeekday(_month) - 1
                Return CInt(Math.Ceiling((lead + DateTime.DaysInMonth(_month.Year, _month.Month)) / 7.0))
            End Get
        End Property

        Private ReadOnly Property CellH As Single
            Get
                Return Math.Max(Theme.DpiF(44), (Height - WeekdayH - LegendH - 1) / CSng(Rows))
            End Get
        End Property

        Private Function CellRect(d As DateTime) As RectangleF
            Dim idx = CInt((d.Date - FirstCell).TotalDays)
            Dim cw = (Width - 1) / 7.0F
            Return New RectangleF((idx Mod 7) * cw, WeekdayH + (idx \ 7) * CellH, cw, CellH)
        End Function

        Private Function DayAt(p As Point) As DateTime?
            If p.Y < WeekdayH OrElse p.X < 0 OrElse p.X >= Width Then Return Nothing
            Dim cw = (Width - 1) / 7.0F
            Dim col = CInt(Math.Floor(p.X / cw)), row = CInt(Math.Floor((p.Y - WeekdayH) / CellH))
            If col > 6 OrElse row >= Rows Then Return Nothing
            Dim d = FirstCell.AddDays(row * 7 + col)
            If d.Month <> _month.Month Then Return Nothing
            Return d
        End Function

        Private Function Info(d As DateTime) As CalendarDay
            Return If(_data Is Nothing, Nothing, _data.DayOf(d))
        End Function

        ' ---------------------------------------------------------------- input
        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            Focus()
            If e.Button <> MouseButtons.Left Then Return
            Dim d = DayAt(e.Location)
            If d.HasValue Then
                _cursor = d.Value
                RaiseEvent DayPicked(d.Value)
            End If
        End Sub

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim d = DayAt(e.Location)
            If Not Nullable.Equals(d, _hover) Then
                _hover = d
                UpdateTip(d)
                Invalidate()
            End If
            Cursor = If(d.HasValue, Cursors.Hand, Cursors.Default)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hover = Nothing
            UpdateTip(Nothing)
            Invalidate()
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Select Case keyData
                Case Keys.Left, Keys.Right, Keys.Up, Keys.Down, Keys.Enter
                    Return True
            End Select
            Return MyBase.IsInputKey(keyData)
        End Function

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            Dim target = _cursor
            Select Case e.KeyCode
                Case Keys.Left : target = _cursor.AddDays(-1)
                Case Keys.Right : target = _cursor.AddDays(1)
                Case Keys.Up : target = _cursor.AddDays(-7)
                Case Keys.Down : target = _cursor.AddDays(7)
                Case Keys.Enter
                    RaiseEvent DayPicked(_cursor)
                    e.Handled = True
                    Return
                Case Else : Return
            End Select
            If target.Month = _month.Month AndAlso target.Year = _month.Year Then _cursor = target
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

        Private Sub UpdateTip(d As DateTime?)
            Dim text = String.Empty
            If d.HasValue Then
                Dim c = Info(d.Value)
                Dim head = d.Value.ToString("ddd, MMM d", _en)
                If c Is Nothing Then
                    text = head
                ElseIf c.IsClosed Then
                    text = $"{head} · Closed: {c.ClosedReason}" & If(c.Sessions > 0, $" · {c.SessionsText} still on the books", "")
                Else
                    Dim parts As New List(Of String) From {head, c.SessionsText}
                    If c.Pending > 0 Then parts.Add($"{c.Pending} pending")
                    If c.Cancelled > 0 Then parts.Add($"{c.Cancelled} cancelled")
                    If c.OpenMinutes > 0 AndAlso c.Sessions > 0 Then parts.Add($"{CInt(Math.Round(100.0 * c.BookedMinutes / c.OpenMinutes))}% of open time booked ({c.BusyName.ToLowerInvariant()})")
                    text = String.Join(" · ", parts) & Environment.NewLine & "Click to open the week"
                End If
            End If
            If text = _tipText Then Return
            _tipText = text
            _tip.SetToolTip(Me, text)
        End Sub

        ' ---------------------------------------------------------------- paint
        ''' <summary>Busy shade per level: white, then three light greys (text stays Ink on all of them).</summary>
        Public Shared Function ShadeOf(level As Integer) As Color
            Select Case level
                Case 0 : Return Theme.White
                Case 1 : Return Theme.Blend(Theme.White, Theme.Snow, 0.6)
                Case 2 : Return Theme.Snow
                Case 3 : Return Theme.SnowHover
                Case Else : Return Theme.MistPressed
            End Select
        End Function

        ''' <summary>The four-step busy bar (filled steps = level).</summary>
        Public Shared Sub DrawBusyBar(g As Graphics, x As Single, y As Single, stepW As Single, h As Single, level As Integer)
            Dim gap = Theme.DpiF(3)
            For i = 1 To 4
                Dim r As New RectangleF(x + (i - 1) * (stepW + gap), y, stepW, h)
                If level >= i Then
                    Gfx.FillRounded(g, Theme.Ink, r, h / 2)
                Else
                    Gfx.DrawRounded(g, Theme.Silver, r, h / 2, Theme.DpiF(1))
                End If
            Next
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(Theme.White)
            Dim names = {"MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN"}
            Dim cw = (Width - 1) / 7.0F
            For i = 0 To 6
                Gfx.Text(g, names(i), Theme.Caption, Theme.Slate, New Rectangle(CInt(i * cw) + Theme.Dpi(10), 0, CInt(cw), WeekdayH), TextFormatFlags.Left Or TextFormatFlags.VerticalCenter)
            Next
            Dim today = LenSync.Core.Common.Clock.Today
            Dim d = _month
            While d.Month = _month.Month
                PaintDay(g, d, today)
                d = d.AddDays(1)
            End While
            PaintLegend(g)
        End Sub

        Private Sub PaintDay(g As Graphics, d As DateTime, today As DateTime)
            Dim cell = CellRect(d)
            Dim gap = Theme.DpiF(3)
            Dim r As New RectangleF(cell.X + gap, cell.Y + gap, cell.Width - gap * 2, cell.Height - gap * 2)
            Dim radius = Theme.DpiF(Theme.RadiusSmall)
            Dim c = Info(d)
            Dim past = d < today
            If c IsNot Nothing AndAlso c.IsClosed Then
                Using hb = Gfx.Hatch(Theme.Mist, Theme.White), path = Gfx.RoundedRect(r, radius)
                    g.FillPath(hb, path)
                End Using
                Gfx.DrawRounded(g, Theme.Mist, r, radius)
            Else
                Gfx.FillRounded(g, ShadeOf(If(c Is Nothing, 0, c.BusyLevel)), r, radius)
                Gfx.DrawRounded(g, Theme.Mist, r, radius)
            End If
            If d = today Then
                Gfx.DrawRounded(g, Theme.GoldDeep, r, radius, Theme.DpiF(2))
            ElseIf _hover.HasValue AndAlso _hover.Value = d Then
                Gfx.DrawRounded(g, Theme.Slate, r, radius, Theme.DpiF(1.25F))
                Gfx.Viewfinder(g, New RectangleF(cell.X, cell.Y, cell.Width, cell.Height), Theme.Ink, Theme.DpiF(8), Theme.DpiF(1.5F))
            End If
            If Focused AndAlso d = _cursor Then
                Gfx.DrawRounded(g, Theme.Charcoal, New RectangleF(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6), radius, Theme.DpiF(1), dashed:=True)
            End If

            Dim box = Rectangle.Round(r)
            Dim pad = Theme.Dpi(10)
            Dim dateColor = If(past, Theme.Slate, Theme.Ink)
            Dim top As New Rectangle(box.X + pad, box.Y + Theme.Dpi(6), box.Width - pad * 2, Theme.Dpi(24))
            Gfx.Text(g, d.Day.ToString(), If(d = today, Theme.TitleSmall, Theme.DayNumber), dateColor, top)
            If d = today Then Gfx.Text(g, "TODAY", Theme.Caption, Theme.Ink, top, TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)
            If c Is Nothing Then
                Gfx.Text(g, "…", Theme.Small, Theme.Slate, New Rectangle(box.X + pad, box.Y + Theme.Dpi(32), box.Width - pad * 2, Theme.Dpi(20)))
                Return
            End If
            If c.IsClosed Then
                If d <> today Then Gfx.Text(g, "Closed", Theme.Label, Theme.Charcoal, top, TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)
                If c.Sessions > 0 Then Gfx.Text(g, c.SessionsText, Theme.Small, Theme.Ink, New Rectangle(box.X + pad, box.Y + Theme.Dpi(32), box.Width - pad * 2, Theme.Dpi(20)))
                Return
            End If
            Dim y = box.Y + Theme.Dpi(32)
            Dim tall = box.Height >= Theme.Dpi(84)
            Gfx.Text(g, c.SessionsText, If(c.Sessions > 0, Theme.Label, Theme.Small), If(c.Sessions > 0, Theme.Ink, Theme.Slate), New Rectangle(box.X + pad, y, box.Width - pad * 2, Theme.Dpi(20)))
            If tall AndAlso (c.Pending > 0 OrElse c.Cancelled > 0) Then
                Dim extra = String.Join(" · ", {If(c.Pending > 0, $"{c.Pending} pending", Nothing), If(c.Cancelled > 0, $"{c.Cancelled} cancelled", Nothing)}.Where(Function(s) s IsNot Nothing))
                Gfx.Text(g, extra, Theme.Hint, Theme.Charcoal, New Rectangle(box.X + pad, y + Theme.Dpi(20), box.Width - pad * 2, Theme.Dpi(18)))
            End If
            If c.Sessions > 0 Then
                Dim barH = Theme.DpiF(5)
                Dim stepW = Math.Min(Theme.DpiF(16), (box.Width - pad * 2 - Theme.DpiF(9)) / 4.0F)
                DrawBusyBar(g, box.X + pad, box.Bottom - Theme.Dpi(10) - barH, stepW, barH, c.BusyLevel)
            End If
        End Sub

        Private Sub PaintLegend(g As Graphics)
            Dim y = Height - LegendH + Theme.Dpi(10)
            Dim x = Theme.Dpi(4)
            Dim barH = Theme.DpiF(5), stepW = Theme.DpiF(12)
            For Each lv In {(1, "Quiet"), (2, "Steady"), (3, "Busy"), (4, "Very busy")}
                DrawBusyBar(g, x, y + Theme.Dpi(6), stepW, barH, lv.Item1)
                x += CInt(stepW * 4 + Theme.DpiF(9)) + Theme.Dpi(8)
                Dim tw = Gfx.MeasureLine(lv.Item2, Theme.Hint).Width
                Gfx.Text(g, lv.Item2, Theme.Hint, Theme.Charcoal, New Rectangle(x, y, tw + Theme.Dpi(4), Theme.Dpi(18)))
                x += tw + Theme.Dpi(22)
            Next
            Dim sw As New RectangleF(x, y + Theme.Dpi(1), Theme.Dpi(22), Theme.Dpi(16))
            Using hb = Gfx.Hatch(Theme.Mist, Theme.White), path = Gfx.RoundedRect(sw, Theme.DpiF(3))
                g.FillPath(hb, path)
            End Using
            Gfx.DrawRounded(g, Theme.Mist, sw, Theme.DpiF(3))
            x += Theme.Dpi(30)
            Gfx.Text(g, "Closed  ·  Click a day to open its week", Theme.Hint, Theme.Slate, New Rectangle(x, y, Width - x, Theme.Dpi(18)))
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _tip.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
