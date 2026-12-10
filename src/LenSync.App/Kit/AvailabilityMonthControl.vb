Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.Core.Models

Namespace Kit

    ''' <summary>
    ''' Step 1 of the availability picker (PLAN.md §6.5A): a month of large day cells that say in words how many
    ''' start times are left for the chosen session length. One hue (navy): Open = white, Filling up = light grey,
    ''' Full = grey with the date struck, Closed = hatched, Past = faded. Today has a black ring; the picked day is
    ''' solid black with viewfinder brackets. The host loads the numbers (<see cref="SetData"/>) and answers
    ''' <see cref="MonthRequested"/> and <see cref="NextAvailableRequested"/>.
    ''' Keyboard: arrows move, PgUp/PgDn change month, Home = today, Enter picks.
    ''' </summary>
    Public Class AvailabilityMonthControl
        Inherits Control

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly _tip As New ToolTip With {.InitialDelay = 250, .ReshowDelay = 100, .AutoPopDelay = 8000}
        Private _month As DateTime
        Private _data As MonthAvailability
        Private _selected As DateTime?
        Private _cursor As DateTime
        Private _hoverDay As DateTime?
        Private _hoverButton As String = String.Empty
        Private _compact As Boolean
        Private _tipText As String = String.Empty

        ''' <summary>Raised when a day (not a past one) is clicked or chosen with Enter. Read <see cref="SelectedDate"/>.</summary>
        Public Event DayPicked As EventHandler
        ''' <summary>◀, ▶, PgUp/PgDn, Today: the host loads that month and calls <see cref="SetData"/>.</summary>
        Public Event MonthRequested(month As DateTime)
        Public Event NextAvailableRequested As EventHandler

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable, True)
            BackColor = Theme.White
            Font = Theme.Small
            TabStop = True
            Dim today = LenSync.Core.Common.Clock.Today
            _month = New DateTime(today.Year, today.Month, 1)
            _cursor = today
            Width = Theme.Dpi(520)
            Height = PreferredHeight()
        End Sub

        ''' <summary>Smaller cells and short labels ("12 open") for the appointment drawer.</summary>
        Public Property Compact As Boolean
            Get
                Return _compact
            End Get
            Set(value As Boolean)
                _compact = value
                Height = PreferredHeight()
                Invalidate()
            End Set
        End Property

        Public ReadOnly Property Month As DateTime
            Get
                Return _month
            End Get
        End Property

        Public ReadOnly Property Data As MonthAvailability
            Get
                Return _data
            End Get
        End Property

        Public Property SelectedDate As DateTime?
            Get
                Return _selected
            End Get
            Set(value As DateTime?)
                _selected = If(value.HasValue, value.Value.Date, CType(Nothing, DateTime?))
                If _selected.HasValue Then _cursor = _selected.Value
                Invalidate()
            End Set
        End Property

        ''' <summary>The selected day's numbers, when they are loaded.</summary>
        Public ReadOnly Property SelectedDay As DayAvailability
            Get
                If _data Is Nothing OrElse Not _selected.HasValue Then Return Nothing
                Return _data.DayOf(_selected.Value)
            End Get
        End Property

        ''' <summary>Shows a month while its numbers load (cells show "…").</summary>
        Public Sub ShowLoading(month As DateTime)
            Dim m = New DateTime(month.Year, month.Month, 1)
            If m <> _month Then
                _month = m
                Height = PreferredHeight()
            End If
            _data = Nothing
            Invalidate()
        End Sub

        Public Sub SetData(m As MonthAvailability)
            _data = m
            If m IsNot Nothing AndAlso m.Month <> _month Then
                _month = m.Month
                Height = PreferredHeight()
            End If
            If _cursor.Month <> _month.Month OrElse _cursor.Year <> _month.Year Then _cursor = _month
            UpdateTip(_hoverDay)
            Invalidate()
        End Sub

        ' ---------------------------------------------------------------- geometry
        Private ReadOnly Property HeaderH As Integer
            Get
                Return Theme.Dpi(If(_compact, 44, 52))
            End Get
        End Property

        Private ReadOnly Property WeekdayH As Integer
            Get
                Return Theme.Dpi(26)
            End Get
        End Property

        Private _cellHeight As Integer

        ''' <summary>
        ''' Day cell height in device pixels; 0 uses the default (54 compact, 78 full). The Availability view sets it
        ''' so the month fills the window at any size from 1280 × 720 up.
        ''' </summary>
        Public Property CellHeight As Integer
            Get
                Return _cellHeight
            End Get
            Set(value As Integer)
                If value = _cellHeight Then Return
                _cellHeight = Math.Max(0, value)
                Height = PreferredHeight()
                Invalidate()
            End Set
        End Property

        ''' <summary>Header and weekday row height plus the number of week rows of the shown month (for fitting).</summary>
        Public Function ChromeHeight() As Integer
            Return HeaderH + WeekdayH + Theme.Dpi(4)
        End Function

        Public ReadOnly Property WeekRows As Integer
            Get
                Return Rows
            End Get
        End Property

        Private ReadOnly Property CellH As Integer
            Get
                If _cellHeight > 0 Then Return _cellHeight
                Return Theme.Dpi(If(_compact, 54, 78))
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

        Public Function PreferredHeight() As Integer
            Return HeaderH + WeekdayH + Rows * CellH + Theme.Dpi(4)
        End Function

        Private Function CellRect(d As DateTime) As RectangleF
            Dim idx = CInt((d.Date - FirstCell).TotalDays)
            Dim cw = (Width - 1) / 7.0F
            Return New RectangleF((idx Mod 7) * cw, HeaderH + WeekdayH + (idx \ 7) * CellH, cw, CellH)
        End Function

        Private Function DayAt(p As Point) As DateTime?
            Dim top = HeaderH + WeekdayH
            If p.Y < top OrElse p.X < 0 OrElse p.X >= Width Then Return Nothing
            Dim cw = (Width - 1) / 7.0F
            Dim col = CInt(Math.Floor(p.X / cw)), row = (p.Y - top) \ CellH
            If col > 6 OrElse row >= Rows Then Return Nothing
            Dim d = FirstCell.AddDays(row * 7 + col)
            If d.Month <> _month.Month Then Return Nothing
            Return d
        End Function

        ''' <summary>Header hit areas, right to left: next, previous, "Next available", "Today".</summary>
        Private Function ButtonRects() As Dictionary(Of String, Rectangle)
            Dim h = Theme.Dpi(32)
            Dim y = (HeaderH - h) \ 2
            Dim map As New Dictionary(Of String, Rectangle)
            Dim x = Width - 1
            Dim arrow = Theme.Dpi(34)
            x -= arrow : map("next") = New Rectangle(x, y, arrow, h)
            x -= arrow + Theme.Dpi(4) : map("prev") = New Rectangle(x, y, arrow, h)
            Dim nw = Gfx.MeasureLine(NextLabel, Theme.Label).Width + Theme.Dpi(40)
            x -= nw + Theme.Dpi(10) : map("nextfree") = New Rectangle(x, y, nw, h)
            Dim tw = Gfx.MeasureLine("Today", Theme.Label).Width + Theme.Dpi(24)
            x -= tw + Theme.Dpi(6) : map("today") = New Rectangle(x, y, tw, h)
            Return map
        End Function

        Private ReadOnly Property NextLabel As String
            Get
                Return If(_compact, "Next free", "Next available day")
            End Get
        End Property

        Private Function ButtonAt(p As Point) As String
            For Each kv In ButtonRects()
                If kv.Value.Contains(p) Then Return kv.Key
            Next
            Return String.Empty
        End Function

        Private Function DayInfo(d As DateTime) As DayAvailability
            Return If(_data Is Nothing, Nothing, _data.DayOf(d))
        End Function

        Private Function IsPickable(d As DateTime) As Boolean
            If d.Month <> _month.Month Then Return False
            If d < LenSync.Core.Common.Clock.Today Then Return False
            Return _data IsNot Nothing
        End Function

        ' ---------------------------------------------------------------- input
        Private Sub Pick(d As DateTime)
            If Not IsPickable(d) Then Return
            _selected = d.Date
            _cursor = d.Date
            Invalidate()
            RaiseEvent DayPicked(Me, EventArgs.Empty)
        End Sub

        Private Sub RequestMonth(m As DateTime)
            RaiseEvent MonthRequested(New DateTime(m.Year, m.Month, 1))
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            Focus()
            If e.Button <> MouseButtons.Left Then Return
            Select Case ButtonAt(e.Location)
                Case "prev" : RequestMonth(_month.AddMonths(-1)) : Return
                Case "next" : RequestMonth(_month.AddMonths(1)) : Return
                Case "today"
                    Dim t = LenSync.Core.Common.Clock.Today
                    If t.Month <> _month.Month OrElse t.Year <> _month.Year Then RequestMonth(t)
                    _cursor = t
                    Return
                Case "nextfree" : RaiseEvent NextAvailableRequested(Me, EventArgs.Empty) : Return
            End Select
            Dim d = DayAt(e.Location)
            If d.HasValue Then Pick(d.Value)
        End Sub

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim d = DayAt(e.Location)
            Dim b = ButtonAt(e.Location)
            If Not Nullable.Equals(d, _hoverDay) OrElse b <> _hoverButton Then
                _hoverDay = d
                _hoverButton = b
                UpdateTip(d)
                Invalidate()
            End If
            Cursor = If(b.Length > 0 OrElse (d.HasValue AndAlso IsPickable(d.Value)), Cursors.Hand, Cursors.Default)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hoverDay = Nothing
            _hoverButton = String.Empty
            UpdateTip(Nothing)
            Invalidate()
        End Sub

        Private Sub UpdateTip(d As DateTime?)
            Dim text = String.Empty
            If d.HasValue Then
                Dim info = DayInfo(d.Value)
                Dim head = d.Value.ToString("ddd, MMM d", _en)
                If info IsNot Nothing Then
                    Select Case info.State
                        Case DayState.Closed : text = $"{head} · Closed: {info.ClosedReason}"
                        Case DayState.Past : text = $"{head} · Past"
                        Case DayState.Full
                            text = If(info.LimitReached, $"{head} · Daily limit reached ({info.SessionsBooked} of {info.SessionLimit.GetValueOrDefault()} sessions)", $"{head} · Fully booked for {info.DurationMin} min")
                        Case Else
                            text = $"{head} · {info.StateName} · {info.Label} for {info.DurationMin} min"
                            If info.SessionLimit.HasValue Then text &= $" · {info.SessionsBooked} of {info.SessionLimit.Value} sessions booked"
                    End Select
                End If
            End If
            If text = _tipText Then Return
            _tipText = text
            _tip.SetToolTip(Me, text)
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Select Case keyData
                Case Keys.Left, Keys.Right, Keys.Up, Keys.Down, Keys.Enter, Keys.PageUp, Keys.PageDown, Keys.Home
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
                Case Keys.PageUp : target = _cursor.AddMonths(-1)
                Case Keys.PageDown : target = _cursor.AddMonths(1)
                Case Keys.Home : target = LenSync.Core.Common.Clock.Today
                Case Keys.Enter
                    Pick(_cursor)
                    e.Handled = True
                    Return
                Case Else : Return
            End Select
            e.Handled = True
            _cursor = target
            If target.Month <> _month.Month OrElse target.Year <> _month.Year Then RequestMonth(target)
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

        ' ---------------------------------------------------------------- paint
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(BackColor)
            PaintHeader(g)
            Dim names = {"MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN"}
            Dim cw = (Width - 1) / 7.0F
            For i = 0 To 6
                Dim r As New Rectangle(CInt(i * cw), HeaderH, CInt(cw), WeekdayH)
                Gfx.Text(g, If(_compact, names(i).Substring(0, 2), names(i)), Theme.Caption, Theme.Slate, r, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Next
            Dim today = LenSync.Core.Common.Clock.Today
            Dim d = _month
            While d.Month = _month.Month
                PaintDay(g, d, today)
                d = d.AddDays(1)
            End While
        End Sub

        Private Sub PaintHeader(g As Graphics)
            Dim rects = ButtonRects()
            Dim titleFont = If(_compact, Theme.BodyBold, Theme.TitleSmall)
            Gfx.Text(g, _month.ToString("MMMM yyyy", _en), titleFont, Theme.Ink, New Rectangle(0, 0, rects("today").Left - Theme.Dpi(8), HeaderH))
            For Each key In {"today", "nextfree"}
                Dim r = rects(key)
                Dim hot = _hoverButton = key
                Gfx.FillRounded(g, If(hot, Theme.SnowHover, Theme.White), r, Theme.DpiF(Theme.RadiusSmall))
                Gfx.DrawRounded(g, If(hot, Theme.Slate, Theme.Silver), r, Theme.DpiF(Theme.RadiusSmall))
                If key = "today" Then
                    Gfx.Text(g, "Today", Theme.Label, Theme.Ink, r, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
                Else
                    Gfx.Text(g, NextLabel, Theme.Label, Theme.Ink, New Rectangle(r.X + Theme.Dpi(12), r.Y, r.Width - Theme.Dpi(30), r.Height))
                    Gfx.Glyph(g, Glyphs.Forward, 8.0F, Theme.Ink, New Rectangle(r.Right - Theme.Dpi(26), r.Y, Theme.Dpi(18), r.Height))
                End If
            Next
            For Each key In {"prev", "next"}
                Dim r = rects(key)
                If _hoverButton = key Then Gfx.FillRounded(g, Theme.SnowHover, r, Theme.DpiF(Theme.RadiusSmall))
                Gfx.Glyph(g, If(key = "prev", Glyphs.ChevronLeft, Glyphs.ChevronRight), 9.0F, Theme.Charcoal, r)
            Next
        End Sub

        Private Sub PaintDay(g As Graphics, d As DateTime, today As DateTime)
            Dim cell = CellRect(d)
            Dim gap = Theme.DpiF(3)
            Dim r As New RectangleF(cell.X + gap, cell.Y + gap, cell.Width - gap * 2, cell.Height - gap * 2)
            Dim radius = Theme.DpiF(Theme.RadiusSmall)
            Dim info = DayInfo(d)
            Dim isPast = d < today
            Dim state = If(info IsNot Nothing, info.State, If(isPast, DayState.Past, DayState.Open))
            Dim selected = _selected.HasValue AndAlso _selected.Value = d
            Dim hover = _hoverDay.HasValue AndAlso _hoverDay.Value = d AndAlso IsPickable(d)

            Dim dateColor = Theme.Ink
            Dim labelColor = Theme.Slate
            Dim struck = False
            Select Case state
                Case DayState.Past
                    dateColor = Theme.Silver
                Case DayState.Closed
                    Using hb = Gfx.Hatch(Theme.Mist, Theme.White), path = Gfx.RoundedRect(r, radius)
                        g.FillPath(hb, path)
                    End Using
                    Gfx.DrawRounded(g, Theme.Mist, r, radius)
                    dateColor = Theme.Slate
                Case DayState.Full
                    Gfx.FillRounded(g, Theme.MistPressed, r, radius)
                    dateColor = Theme.Slate
                    labelColor = Theme.Charcoal
                    struck = True
                Case DayState.FillingUp
                    Gfx.FillRounded(g, Theme.SnowHover, r, radius)
                    labelColor = Theme.Charcoal
                Case Else
                    Gfx.FillRounded(g, Theme.White, r, radius)
                    Gfx.DrawRounded(g, Theme.Mist, r, radius)
            End Select
            If selected Then
                ' The chosen day: gold with navy text (the state is still written in words), navy brackets around it.
                Gfx.FillRounded(g, Theme.Gold, r, radius)
                dateColor = Theme.Ink
                labelColor = Theme.Ink
                Gfx.Viewfinder(g, New RectangleF(cell.X, cell.Y, cell.Width, cell.Height), Theme.Ink, Theme.DpiF(8), Theme.DpiF(1.5F))
            ElseIf d = today Then
                Gfx.DrawRounded(g, Theme.GoldDeep, r, radius, Theme.DpiF(2))
            ElseIf hover Then
                Gfx.DrawRounded(g, Theme.Slate, r, radius, Theme.DpiF(1.25F))
            End If
            If Focused AndAlso d = _cursor AndAlso Not selected Then
                Gfx.DrawRounded(g, Theme.Charcoal, New RectangleF(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), radius, Theme.DpiF(1), dashed:=True)
            End If

            ' Date number and the state in words.
            Dim box = Rectangle.Round(r)
            Dim dateFont = If(d = today OrElse selected, Theme.BodyBold, Theme.Body)
            Dim label = LabelFor(info, state)
            ' Narrow cells (1280 px wide windows) say "15 open" instead of cutting "15 open times".
            If Not _compact AndAlso info IsNot Nothing AndAlso (info.State = DayState.Open OrElse info.State = DayState.FillingUp) AndAlso
               Gfx.MeasureLine(label, Theme.Small).Width > box.Width - Theme.Dpi(18) Then
                label = info.ShortLabel
            End If
            If _compact Then
                Dim top As New Rectangle(box.X, box.Y + Theme.Dpi(5), box.Width, Theme.Dpi(22))
                DrawDate(g, d, dateFont, dateColor, top, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter, struck)
                Gfx.Text(g, label, Theme.Hint, labelColor, New Rectangle(box.X + 2, box.Bottom - Theme.Dpi(22), box.Width - 4, Theme.Dpi(18)), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Else
                Dim top As New Rectangle(box.X + Theme.Dpi(10), box.Y + Theme.Dpi(6), box.Width - Theme.Dpi(20), Theme.Dpi(24))
                DrawDate(g, d, If(d = today OrElse selected, Theme.TitleSmall, Theme.DayNumber), dateColor, top, TextFormatFlags.Left Or TextFormatFlags.VerticalCenter, struck)
                If d = today AndAlso Not selected Then
                    Gfx.Text(g, "TODAY", Theme.Caption, Theme.Ink, top, TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)
                End If
                Gfx.Text(g, label, Theme.Small, labelColor, New Rectangle(box.X + Theme.Dpi(10), box.Bottom - Theme.Dpi(28), box.Width - Theme.Dpi(16), Theme.Dpi(20)))
            End If
        End Sub

        Private Shared Sub DrawDate(g As Graphics, d As DateTime, font As Font, color As Color, r As Rectangle, flags As TextFormatFlags, struck As Boolean)
            If struck Then
                Using f As New Font(font, font.Style Or FontStyle.Strikeout)
                    Gfx.Text(g, d.Day.ToString(), f, color, r, flags)
                End Using
            Else
                Gfx.Text(g, d.Day.ToString(), font, color, r, flags)
            End If
        End Sub

        Private Function LabelFor(info As DayAvailability, state As DayState) As String
            If info Is Nothing Then Return If(state = DayState.Past, String.Empty, "…")
            Select Case info.State
                Case DayState.Past : Return If(info.Date = LenSync.Core.Common.Clock.Today, "Day over", String.Empty)
                Case DayState.Closed : Return "Closed"
                Case DayState.Full : Return "Full"
                Case Else
                    If _compact Then Return info.ShortLabel
                    Return info.Label
            End Select
        End Function

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _tip.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
