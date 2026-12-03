Option Strict On
Option Explicit On
Option Infer On

Imports System.Drawing.Drawing2D
Imports System.Globalization
Imports LenSync.Core.Models

Namespace Kit

    ''' <summary>
    ''' Vertical day timeline (PLAN.md §6.5): one column per day for the single studio space (Today shows one day,
    ''' the Calendar's week view seven). 15-minute gridlines, hours on the left, sessions as blocks styled by status
    ''' in one hue (outline, fill, hatching, glyph and the status in words), a "now" line, hatched time outside
    ''' opening hours, closed days collapsed to a narrow hatched strip. Click a block to open it; click an empty
    ''' quarter hour during opening hours to book there. Day headers stay put while the hours scroll.
    ''' </summary>
    Public Class TimelineControl
        Inherits Control

        Private Const SlotMin As Integer = 15
        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly _scroll As New VScrollBar()
        Private ReadOnly _tip As New ToolTip With {.InitialDelay = 300, .ReshowDelay = 100, .AutoPopDelay = 10000}
        Private ReadOnly _tick As New Timer With {.Interval = 30000}
        Private ReadOnly _days As New List(Of ScheduleDay)
        Private ReadOnly _blocks As New List(Of (Item As AppointmentListItem, Day As Integer, Lane As Integer, Lanes As Integer))
        Private _startMin As Integer = 9 * 60
        Private _endMin As Integer = 18 * 60
        Private _ppm As Single = 1.6F
        Private _hoverId As Integer?
        Private _hoverSlot As DateTime?
        Private _selectedId As Integer?
        Private _tipText As String = String.Empty
        Private _minPpm As Single = 1.6F
        ''' <summary>Whether the hours scroll. Kept here because a child's Visible reads False while its view is hidden.</summary>
        Private _scrolling As Boolean
        Private _emptyText As String = "No sessions yet. Click a free time to book one."

        ''' <summary>A session block was clicked.</summary>
        Public Event AppointmentClicked(appointmentId As Integer)
        ''' <summary>An empty quarter hour during opening hours (not in the past) was clicked.</summary>
        Public Event SlotClicked(start As DateTime)

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable, True)
            BackColor = Theme.White
            Font = Theme.Small
            TabStop = True
            _scroll.Visible = False
            _scroll.Cursor = Cursors.Default
            AddHandler _scroll.ValueChanged, Sub(s, e) Invalidate()
            Controls.Add(_scroll)
            AddHandler _tick.Tick, Sub(s, e) If _days.Any(Function(d) d.Date = LenSync.Core.Common.Clock.Today) Then Invalidate()
            _tick.Start()
        End Sub

        ''' <summary>At least this many pixels per minute (96 dpi); the timeline scrolls when the day doesn't fit.</summary>
        Public Property MinPixelsPerMinute As Single
            Get
                Return _minPpm
            End Get
            Set(value As Single)
                _minPpm = Math.Max(0.5F, value)
                Reflow()
            End Set
        End Property

        ''' <summary>Shown in an open day without sessions.</summary>
        Public Property EmptyText As String
            Get
                Return _emptyText
            End Get
            Set(value As String)
                _emptyText = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        ''' <summary>The block marked with viewfinder brackets (the one in the inspector).</summary>
        Public Property SelectedId As Integer?
            Get
                Return _selectedId
            End Get
            Set(value As Integer?)
                _selectedId = value
                Invalidate()
            End Set
        End Property

        Public ReadOnly Property Days As IReadOnlyList(Of ScheduleDay)
            Get
                Return _days
            End Get
        End Property

        Public Sub SetDays(days As IEnumerable(Of ScheduleDay))
            _days.Clear()
            If days IsNot Nothing Then _days.AddRange(days)
            ComputeRange()
            AssignLanes()
            _hoverId = Nothing
            _hoverSlot = Nothing
            Reflow()
        End Sub

        ''' <summary>Scrolls so that <paramref name="t"/> sits near the top (an hour of context above it).</summary>
        Public Sub ScrollToTime(t As TimeSpan)
            _pendingScroll = t
            ApplyPendingScroll()
        End Sub

        Private _pendingScroll As TimeSpan?

        ''' <summary>Applies a requested scroll once the control has a size (views ask before their first layout).</summary>
        Private Sub ApplyPendingScroll()
            If Not _pendingScroll.HasValue OrElse Width <= 0 OrElse Height <= 0 Then Return
            If _scrolling Then
                Dim y = CInt((_pendingScroll.Value.TotalMinutes - 60 - _startMin) * _ppm)
                _scroll.Value = Math.Max(0, Math.Min(MaxScroll, y))
            End If
            _pendingScroll = Nothing
        End Sub

        ' ---------------------------------------------------------------- geometry
        Private ReadOnly Property MultiDay As Boolean
            Get
                Return _days.Count > 1
            End Get
        End Property

        Private ReadOnly Property HeaderH As Integer
            Get
                Return If(MultiDay, Theme.Dpi(56), 0)
            End Get
        End Property

        Private ReadOnly Property GutterW As Integer
            Get
                Return Theme.Dpi(64)
            End Get
        End Property

        Private ReadOnly Property AreaH As Integer
            Get
                Return Math.Max(1, Height - HeaderH)
            End Get
        End Property

        Private ReadOnly Property ScrollW As Integer
            Get
                Return If(_scrolling, SystemInformation.VerticalScrollBarWidth, 0)
            End Get
        End Property

        Private ReadOnly Property ContentH As Integer
            Get
                Return CInt(Math.Ceiling((_endMin - _startMin) * _ppm))
            End Get
        End Property

        Private ReadOnly Property MaxScroll As Integer
            Get
                Return Math.Max(0, ContentH - AreaH)
            End Get
        End Property

        Private ReadOnly Property ScrollY As Integer
            Get
                Return If(_scrolling, _scroll.Value, 0)
            End Get
        End Property

        Private Sub ComputeRange()
            Dim opens = _days.Where(Function(d) Not d.IsClosed AndAlso d.OpensAt.HasValue).Select(Function(d) CInt(d.OpensAt.Value.TotalMinutes)).ToList()
            Dim closes = _days.Where(Function(d) Not d.IsClosed AndAlso d.ClosesAt.HasValue).Select(Function(d) CInt(Math.Ceiling(d.ClosesAt.Value.TotalMinutes))).ToList()
            For Each d In _days
                For Each a In d.Items
                    opens.Add(CInt(a.StartAt.TimeOfDay.TotalMinutes))
                    closes.Add(If(a.EndAt.Date > a.StartAt.Date, 24 * 60, CInt(Math.Ceiling(a.EndAt.TimeOfDay.TotalMinutes))))
                Next
            Next
            Dim s = If(opens.Count > 0, opens.Min(), 9 * 60)
            Dim e = If(closes.Count > 0, closes.Max(), 18 * 60)
            _startMin = (s \ 60) * 60
            _endMin = Math.Min(24 * 60, CInt(Math.Ceiling(e / 60.0)) * 60)
            If _endMin - _startMin < 60 Then _endMin = Math.Min(24 * 60, _startMin + 60)
        End Sub

        ''' <summary>Side-by-side lanes for blocks that overlap (only possible with a Completed session: it no longer holds time).</summary>
        Private Sub AssignLanes()
            _blocks.Clear()
            For di = 0 To _days.Count - 1
                Dim items = _days(di).Items.OrderBy(Function(a) a.StartAt).ThenBy(Function(a) a.EndAt).ToList()
                Dim cluster As New List(Of (Item As AppointmentListItem, Lane As Integer))
                Dim laneEnds As New List(Of DateTime)
                Dim clusterEnd = DateTime.MinValue
                For Each a In items
                    If a.StartAt >= clusterEnd AndAlso cluster.Count > 0 Then
                        FlushCluster(di, cluster, laneEnds.Count)
                        cluster.Clear()
                        laneEnds.Clear()
                    End If
                    Dim lane = laneEnds.FindIndex(Function(t) t <= a.StartAt)
                    If lane < 0 Then
                        laneEnds.Add(a.EndAt)
                        lane = laneEnds.Count - 1
                    Else
                        laneEnds(lane) = a.EndAt
                    End If
                    cluster.Add((a, lane))
                    If a.EndAt > clusterEnd Then clusterEnd = a.EndAt
                Next
                If cluster.Count > 0 Then FlushCluster(di, cluster, laneEnds.Count)
            Next
        End Sub

        Private Sub FlushCluster(dayIndex As Integer, cluster As List(Of (Item As AppointmentListItem, Lane As Integer)), lanes As Integer)
            For Each c In cluster
                _blocks.Add((c.Item, dayIndex, c.Lane, Math.Max(1, lanes)))
            Next
        End Sub

        Private Sub Reflow()
            If Width <= 0 OrElse Height <= 0 Then Return
            Dim span = _endMin - _startMin
            Dim minPpm = Theme.DpiF(_minPpm)
            Dim needScroll = span * minPpm > AreaH
            _ppm = If(needScroll, minPpm, AreaH / CSng(span))
            _scrolling = needScroll
            _scroll.Visible = needScroll
            If needScroll Then
                _scroll.Bounds = New Rectangle(Width - SystemInformation.VerticalScrollBarWidth - 1, HeaderH + 1, SystemInformation.VerticalScrollBarWidth, AreaH - 2)
                _scroll.Minimum = 0
                _scroll.LargeChange = Math.Max(1, AreaH)
                _scroll.SmallChange = Math.Max(1, CInt(SlotMin * _ppm))
                _scroll.Maximum = Math.Max(0, ContentH - 1)
                If _scroll.Value > MaxScroll Then _scroll.Value = MaxScroll
            End If
            ApplyPendingScroll()
            Invalidate()
        End Sub

        Protected Overrides Sub OnSizeChanged(e As EventArgs)
            MyBase.OnSizeChanged(e)
            Reflow()
        End Sub

        ''' <summary>Left and width of each day's column; closed days are narrow strips when several days show.</summary>
        Private Function Columns() As List(Of (X As Single, W As Single))
            Dim list As New List(Of (X As Single, W As Single))
            Dim total = Width - GutterW - ScrollW - 1
            Dim narrow = Theme.DpiF(44)
            Dim closedCount = If(MultiDay, _days.Where(Function(d) d.IsClosed AndAlso d.Items.Count = 0).Count(), 0)
            Dim openCount = Math.Max(1, _days.Count - closedCount)
            Dim openW = Math.Max(Theme.DpiF(40), (total - closedCount * narrow) / openCount)
            Dim x As Single = GutterW
            For Each d In _days
                Dim w = If(MultiDay AndAlso d.IsClosed AndAlso d.Items.Count = 0, narrow, openW)
                list.Add((x, w))
                x += w
            Next
            Return list
        End Function

        Private Function YOf(minuteOfDay As Double) As Single
            Return CSng(HeaderH + (minuteOfDay - _startMin) * _ppm - ScrollY)
        End Function

        Private Function MinuteAt(y As Integer) As Double
            Return _startMin + (y - HeaderH + ScrollY) / _ppm
        End Function

        Private Function BlockRect(b As (Item As AppointmentListItem, Day As Integer, Lane As Integer, Lanes As Integer), cols As List(Of (X As Single, W As Single))) As RectangleF
            Dim col = cols(b.Day)
            Dim y1 = YOf(b.Item.StartAt.TimeOfDay.TotalMinutes)
            Dim endMin = If(b.Item.EndAt.Date > b.Item.StartAt.Date, 24 * 60.0, b.Item.EndAt.TimeOfDay.TotalMinutes)
            Dim y2 = YOf(endMin)
            Dim inset = Theme.DpiF(If(MultiDay, 3, 6))
            Dim laneW = (col.W - inset * 2) / b.Lanes
            Return New RectangleF(col.X + inset + b.Lane * laneW, y1 + 1, laneW - If(b.Lanes > 1, Theme.DpiF(2), 0), Math.Max(Theme.DpiF(16), y2 - y1 - 2))
        End Function

        ' ---------------------------------------------------------------- input
        Private Function BlockAt(p As Point) As AppointmentListItem
            If p.Y < HeaderH Then Return Nothing
            Dim cols = Columns()
            For i = _blocks.Count - 1 To 0 Step -1
                If BlockRect(_blocks(i), cols).Contains(p) Then Return _blocks(i).Item
            Next
            Return Nothing
        End Function

        ''' <summary>The empty quarter hour under the mouse that could be booked, or Nothing.</summary>
        Private Function SlotAt(p As Point) As DateTime?
            If p.Y < HeaderH OrElse p.X < GutterW OrElse p.X >= Width - ScrollW Then Return Nothing
            Dim cols = Columns()
            Dim di = cols.FindIndex(Function(c) p.X >= c.X AndAlso p.X < c.X + c.W)
            If di < 0 Then Return Nothing
            Dim d = _days(di)
            If d.IsClosed OrElse Not d.OpensAt.HasValue Then Return Nothing
            Dim m = CInt(Math.Floor(MinuteAt(p.Y)))
            m -= m Mod SlotMin
            Dim start = d.Date.AddMinutes(m)
            If start.TimeOfDay < d.OpensAt.Value OrElse start.TimeOfDay >= d.ClosesAt.Value Then Return Nothing
            If start.AddMinutes(SlotMin) <= LenSync.Core.Common.Clock.Now Then Return Nothing
            If d.Items.Any(Function(a) a.StartAt < start.AddMinutes(SlotMin) AndAlso a.EndAt > start AndAlso StatusCodes.Active.Contains(a.Status)) Then Return Nothing
            Return start
        End Function

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim item = BlockAt(e.Location)
            Dim id = If(item Is Nothing, CType(Nothing, Integer?), item.AppointmentId)
            Dim slot = If(item Is Nothing, SlotAt(e.Location), CType(Nothing, DateTime?))
            If Not Nullable.Equals(id, _hoverId) OrElse Not Nullable.Equals(slot, _hoverSlot) Then
                _hoverId = id
                _hoverSlot = slot
                UpdateTip(item, slot)
                Invalidate()
            End If
            Cursor = If(item IsNot Nothing OrElse slot.HasValue, Cursors.Hand, Cursors.Default)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hoverId = Nothing
            _hoverSlot = Nothing
            UpdateTip(Nothing, Nothing)
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            Focus()
            If e.Button <> MouseButtons.Left Then Return
            Dim item = BlockAt(e.Location)
            If item IsNot Nothing Then
                RaiseEvent AppointmentClicked(item.AppointmentId)
                Return
            End If
            Dim slot = SlotAt(e.Location)
            If slot.HasValue Then RaiseEvent SlotClicked(slot.Value)
        End Sub

        Protected Overrides Sub OnMouseWheel(e As MouseEventArgs)
            MyBase.OnMouseWheel(e)
            If Not _scrolling Then Return
            Dim delta = -Math.Sign(e.Delta) * _scroll.SmallChange * 3
            _scroll.Value = Math.Max(0, Math.Min(MaxScroll, _scroll.Value + delta))
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Return keyData = Keys.Up OrElse keyData = Keys.Down OrElse keyData = Keys.PageUp OrElse keyData = Keys.PageDown OrElse MyBase.IsInputKey(keyData)
        End Function

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If Not _scrolling Then Return
            Dim delta = 0
            Select Case e.KeyCode
                Case Keys.Up : delta = -_scroll.SmallChange
                Case Keys.Down : delta = _scroll.SmallChange
                Case Keys.PageUp : delta = -_scroll.LargeChange
                Case Keys.PageDown : delta = _scroll.LargeChange
                Case Else : Return
            End Select
            _scroll.Value = Math.Max(0, Math.Min(MaxScroll, _scroll.Value + delta))
            e.Handled = True
        End Sub

        Private Sub UpdateTip(item As AppointmentListItem, slot As DateTime?)
            Dim text = String.Empty
            If item IsNot Nothing Then
                text = $"{item.ClientName}{Environment.NewLine}{item.StartAt.ToString("ddd, MMM d", _en)} · {Range(item)}{Environment.NewLine}" &
                       $"{item.PackageName} · {item.RefCode} · {StatusCodes.Display(item.Status)}{Environment.NewLine}Click for details"
            ElseIf slot.HasValue Then
                text = $"Book from {slot.Value.ToString("h:mm tt", _en)} on {slot.Value.ToString("ddd, MMM d", _en)}"
            End If
            If text = _tipText Then Return
            _tipText = text
            _tip.SetToolTip(Me, text)
        End Sub

        Private Function Range(a As AppointmentListItem) As String
            Return $"{a.StartAt.ToString("h:mm", _en)} – {a.EndAt.ToString("h:mm tt", _en)}"
        End Function

        ' ---------------------------------------------------------------- paint
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(Theme.White)
            Dim cols = Columns()
            Dim bodyClip As New Rectangle(0, HeaderH, Width - ScrollW, AreaH)
            Dim now = LenSync.Core.Common.Clock.Now

            g.SetClip(bodyClip)
            ' Columns: closed hatch, outside-hours hatch, past time on today.
            For i = 0 To _days.Count - 1
                Dim d = _days(i)
                Dim c = cols(i)
                Dim colRect As New RectangleF(c.X, HeaderH, c.W, AreaH)
                If d.IsClosed Then
                    Using hb = Gfx.Hatch(Theme.Mist, Theme.White)
                        g.FillRectangle(hb, colRect)
                    End Using
                    Continue For
                End If
                If d.OpensAt.HasValue Then
                    Using hb = Gfx.Hatch(Theme.SnowHover, Theme.White)
                        Dim yo = YOf(d.OpensAt.Value.TotalMinutes)
                        Dim yc = YOf(d.ClosesAt.Value.TotalMinutes)
                        If yo > HeaderH Then g.FillRectangle(hb, c.X, HeaderH, c.W, yo - HeaderH)
                        If yc < Height Then g.FillRectangle(hb, c.X, yc, c.W, Height - yc)
                    End Using
                End If
                If d.Date = now.Date Then
                    Dim yn = YOf(now.TimeOfDay.TotalMinutes)
                    Using b As New SolidBrush(Theme.Snow)
                        If yn > HeaderH Then g.FillRectangle(b, c.X, HeaderH, c.W, Math.Min(yn, Height) - HeaderH)
                    End Using
                ElseIf d.Date < now.Date Then
                    Using b As New SolidBrush(Theme.Snow)
                        g.FillRectangle(b, colRect)
                    End Using
                End If
            Next

            ' Where "now" is, if it's on screen: the time pill in the gutter takes the place of a colliding hour label.
            Dim todayIndex = _days.ToList().FindIndex(Function(x) x.Date = now.Date)
            Dim nowMin = now.TimeOfDay.TotalMinutes
            Dim showNow = todayIndex >= 0 AndAlso nowMin >= _startMin AndAlso nowMin <= _endMin
            Dim nowY = YOf(nowMin)
            Dim pill As RectangleF = RectangleF.Empty
            If showNow Then
                Dim label = now.ToString("h:mm", _en)
                Dim lw = Gfx.MeasureLine(label, Theme.Caption).Width + Theme.Dpi(12)
                pill = New RectangleF(GutterW - lw - Theme.Dpi(6), nowY - Theme.Dpi(9), lw, Theme.Dpi(18))
            End If

            ' Gridlines and hour labels.
            Dim quarter As Color = Theme.Blend(Theme.Mist, Theme.White, 0.45)
            Using pq As New Pen(quarter, 1), ph As New Pen(Theme.Mist, 1)
                Dim m = _startMin
                While m <= _endMin
                    Dim y = YOf(m)
                    If y >= HeaderH - 1 AndAlso y <= Height Then
                        Dim isHour = m Mod 60 = 0
                        g.DrawLine(If(isHour, ph, pq), If(isHour, GutterW - Theme.Dpi(6), GutterW), y, Width - ScrollW, y)
                        If isHour AndAlso m < _endMin Then
                            Dim labelRect As New Rectangle(Theme.Dpi(8), CInt(y) + Theme.Dpi(3), GutterW - Theme.Dpi(18), Theme.Dpi(16))
                            If pill.IsEmpty OrElse Not pill.IntersectsWith(New RectangleF(labelRect.X, labelRect.Y - Theme.Dpi(2), labelRect.Width, labelRect.Height + Theme.Dpi(4))) Then
                                Dim label = New DateTime(2000, 1, 1).AddMinutes(m).ToString("h tt", _en)
                                Gfx.Text(g, label, Theme.Hint, Theme.Slate, labelRect, TextFormatFlags.Right Or TextFormatFlags.Top)
                            End If
                        End If
                    End If
                    m += SlotMin
                End While
            End Using
            Using p As New Pen(Theme.Mist, 1)
                For i = 0 To cols.Count - 1
                    g.DrawLine(p, cols(i).X, HeaderH, cols(i).X, Height)
                Next
            End Using

            ' "Now", drawn under the sessions and notes so it never crosses their text. A faint dotted guide runs
            ' from the gutter pill across the week; only today's column gets the solid line.
            If showNow Then
                Dim tc = cols(todayIndex)
                If MultiDay Then
                    Using guide As New Pen(Theme.Silver, 1) With {.DashPattern = {2.0F, 3.0F}}
                        g.DrawLine(guide, GutterW, nowY, tc.X, nowY)
                        g.DrawLine(guide, tc.X + tc.W, nowY, Width - ScrollW, nowY)
                    End Using
                End If
                Using p As New Pen(Theme.GoldDeep, Theme.DpiF(2))
                    g.DrawLine(p, tc.X, nowY, tc.X + tc.W, nowY)
                End Using
                Dim dot = Theme.DpiF(8)
                Using b As New SolidBrush(Theme.GoldDeep)
                    g.FillEllipse(b, tc.X - dot / 2, nowY - dot / 2, dot, dot)
                End Using
                Gfx.FillRounded(g, Theme.Gold, pill, pill.Height / 2)
                Gfx.Text(g, now.ToString("h:mm", _en), Theme.Caption, Theme.Ink, Rectangle.Round(pill), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            End If

            ' Closed and empty notes (opaque, so the "now" line passes under them, never through the words).
            For i = 0 To _days.Count - 1
                Dim d = _days(i)
                Dim c = cols(i)
                If d.IsClosed Then
                    Dim box As New Rectangle(CInt(c.X) + Theme.Dpi(4), HeaderH + Theme.Dpi(12), CInt(c.W) - Theme.Dpi(8), Theme.Dpi(28))
                    If MultiDay Then
                        Gfx.Glyph(g, Glyphs.Lock, 10.0F, Theme.Slate, box)
                    Else
                        NoteBox(g, New Rectangle(CInt(c.X) + Theme.Dpi(24), HeaderH + Theme.Dpi(24), CInt(c.W) - Theme.Dpi(48), Theme.Dpi(56)), Glyphs.Lock, $"Closed: {d.ClosedReason}", "Nothing can be booked on this day.")
                    End If
                ElseIf Not MultiDay AndAlso d.Items.Count = 0 AndAlso _emptyText.Length > 0 AndAlso d.OpensAt.HasValue Then
                    ' Middle of what's on screen, moved below the "now" line if it would sit on it.
                    Dim boxH = Theme.Dpi(48)
                    Dim boxW = Math.Min(CInt(c.W) - Theme.Dpi(48), Theme.Dpi(440))
                    Dim y = HeaderH + (AreaH - boxH) \ 2
                    If showNow AndAlso nowY > y - Theme.Dpi(16) AndAlso nowY < y + boxH + Theme.Dpi(16) Then y = CInt(nowY) + Theme.Dpi(24)
                    y = Math.Min(y, Height - boxH - Theme.Dpi(12))
                    NoteBox(g, New Rectangle(CInt(c.X + (c.W - boxW) / 2), y, boxW, boxH), Glyphs.Calendar, _emptyText, Nothing)
                End If
            Next

            ' Hover slot.
            If _hoverSlot.HasValue Then
                Dim di = _days.ToList().FindIndex(Function(x) x.Date = _hoverSlot.Value.Date)
                If di >= 0 Then
                    Dim c = cols(di)
                    Dim y1 = YOf(_hoverSlot.Value.TimeOfDay.TotalMinutes), y2 = YOf(_hoverSlot.Value.TimeOfDay.TotalMinutes + SlotMin)
                    Dim r As New RectangleF(c.X + Theme.DpiF(4), y1 + 1, c.W - Theme.DpiF(8), y2 - y1 - 2)
                    Gfx.FillRounded(g, Theme.SnowHover, r, Theme.DpiF(4))
                    Gfx.DrawRounded(g, Theme.Slate, r, Theme.DpiF(4), Theme.DpiF(1), dashed:=True)
                    Dim label = If(r.Width > Theme.Dpi(110), "+ Book " & _hoverSlot.Value.ToString("h:mm tt", _en), "+ " & _hoverSlot.Value.ToString("h:mm", _en))
                    Gfx.Text(g, label, Theme.Hint, Theme.Ink, Rectangle.Round(New RectangleF(r.X + Theme.DpiF(8), r.Y, r.Width - Theme.DpiF(10), r.Height)))
                End If
            End If

            ' Sessions.
            For Each b In _blocks
                PaintBlock(g, b.Item, BlockRect(b, cols))
            Next

            g.ResetClip()

            If MultiDay Then PaintHeaders(g, cols, now)
            Using p As New Pen(Theme.Mist, 1)
                g.DrawRectangle(p, 0, 0, Width - 1, Height - 1)
            End Using
        End Sub

        Private Sub PaintHeaders(g As Graphics, cols As List(Of (X As Single, W As Single)), now As DateTime)
            Using b As New SolidBrush(Theme.White)
                g.FillRectangle(b, 0, 0, Width, HeaderH)
            End Using
            ' Weekday on top, date below. Today's date sits in a black pill; past days are grey; a count shows only
            ' when the day has sessions (an empty column already says it).
            For i = 0 To _days.Count - 1
                Dim d = _days(i)
                Dim c = cols(i)
                Dim r As New Rectangle(CInt(c.X) + Theme.Dpi(10), 0, CInt(c.W) - Theme.Dpi(16), HeaderH)
                Dim isToday = d.Date = now.Date
                Dim isPast = d.Date < now.Date
                Dim narrow = c.W < Theme.Dpi(80)
                Gfx.Text(g, d.Date.ToString("ddd", _en).ToUpperInvariant(), Theme.Caption, If(isToday, Theme.Ink, Theme.Slate), New Rectangle(r.X, Theme.Dpi(8), r.Width, Theme.Dpi(16)))
                Dim dateText = If(narrow, d.Date.Day.ToString(), d.Date.ToString("MMM d", _en))
                Dim dateBox As New Rectangle(r.X, Theme.Dpi(26), r.Width, Theme.Dpi(22))
                If isToday Then
                    Dim tw = Gfx.MeasureLine(dateText, Theme.BodyBold).Width + Theme.Dpi(16)
                    Dim pr As New RectangleF(r.X - Theme.Dpi(6), dateBox.Y, tw, dateBox.Height)
                    Gfx.FillRounded(g, Theme.Gold, pr, pr.Height / 2)
                    Gfx.Text(g, dateText, Theme.BodyBold, Theme.Ink, Rectangle.Round(pr), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
                Else
                    Gfx.Text(g, dateText, Theme.Body, If(isPast OrElse d.IsClosed, Theme.Slate, Theme.Ink), dateBox)
                End If
                If Not narrow AndAlso d.Items.Count > 0 Then
                    Dim words = If(d.Items.Count = 1, "1 session", $"{d.Items.Count} sessions")
                    If c.W >= Theme.Dpi(170) Then
                        Gfx.Text(g, words, Theme.Hint, Theme.Charcoal, dateBox, TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)
                    Else
                        ' Narrow columns (1280-px screens): just the number in an outlined badge; the tooltip on a block has the rest.
                        Dim n = d.Items.Count.ToString()
                        Dim bw = Math.Max(Theme.Dpi(22), Gfx.MeasureLine(n, Theme.Caption).Width + Theme.Dpi(12))
                        Dim br As New RectangleF(r.Right - bw, dateBox.Y + Theme.Dpi(1), bw, Theme.Dpi(20))
                        Gfx.DrawRounded(g, Theme.Silver, br, br.Height / 2)
                        Gfx.Text(g, n, Theme.Caption, Theme.Charcoal, Rectangle.Round(br), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
                    End If
                End If
            Next
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, 0, HeaderH, Width, HeaderH)
                For i = 0 To cols.Count - 1
                    g.DrawLine(p, cols(i).X, Theme.Dpi(8), cols(i).X, HeaderH)
                Next
            End Using
            Gfx.Text(g, "TIME", Theme.Caption, Theme.Silver, New Rectangle(Theme.Dpi(8), 0, GutterW - Theme.Dpi(18), HeaderH), TextFormatFlags.Right Or TextFormatFlags.VerticalCenter)
        End Sub

        Private Shared Sub NoteBox(g As Graphics, r As Rectangle, glyph As String, title As String, detail As String)
            Gfx.FillRounded(g, Theme.White, r, Theme.DpiF(Theme.RadiusSmall))
            Gfx.DrawRounded(g, Theme.Mist, r, Theme.DpiF(Theme.RadiusSmall))
            Gfx.Glyph(g, glyph, 11.0F, Theme.Slate, New Rectangle(r.X + Theme.Dpi(12), r.Y, Theme.Dpi(22), r.Height))
            Dim tx = r.X + Theme.Dpi(44)
            If String.IsNullOrEmpty(detail) Then
                Gfx.Text(g, title, Theme.Small, Theme.Charcoal, New Rectangle(tx, r.Y, r.Right - tx - Theme.Dpi(8), r.Height))
            Else
                Gfx.Text(g, title, Theme.Label, Theme.Ink, New Rectangle(tx, r.Y + Theme.Dpi(8), r.Right - tx - Theme.Dpi(8), Theme.Dpi(20)))
                Gfx.Text(g, detail, Theme.Small, Theme.Slate, New Rectangle(tx, r.Y + Theme.Dpi(28), r.Right - tx - Theme.Dpi(8), Theme.Dpi(20)))
            End If
        End Sub

        ''' <summary>
        ''' Single-hue status styles: Pending = white with an Ink outline; Confirmed = solid Ink; Checked-in = Ink with
        ''' diagonal hatching; Completed = grey. Each also carries its glyph, and the status in words when there's room.
        ''' </summary>
        Private Sub PaintBlock(g As Graphics, a As AppointmentListItem, r As RectangleF)
            Dim radius = Theme.DpiF(5)
            Dim hover = _hoverId.HasValue AndAlso _hoverId.Value = a.AppointmentId
            Dim selected = _selectedId.HasValue AndAlso _selectedId.Value = a.AppointmentId
            Dim fore As Color, sub2 As Color
            Select Case a.Status
                Case AppointmentStatus.Pending
                    Gfx.FillRounded(g, If(hover, Theme.Snow, Theme.White), r, radius)
                    Gfx.DrawRounded(g, Theme.Ink, r, radius, Theme.DpiF(1.5F))
                    fore = Theme.Ink : sub2 = Theme.Charcoal
                Case AppointmentStatus.Confirmed
                    Gfx.FillRounded(g, If(hover, Theme.Charcoal, Theme.Ink), r, radius)
                    fore = Color.White : sub2 = Theme.Mist
                Case AppointmentStatus.CheckedIn
                    Using hb As New HatchBrush(HatchStyle.WideUpwardDiagonal, If(hover, Theme.Slate, Theme.Charcoal), Theme.Ink), path = Gfx.RoundedRect(r, radius)
                        g.FillPath(hb, path)
                    End Using
                    fore = Color.White : sub2 = Theme.Mist
                Case Else
                    Gfx.FillRounded(g, If(hover, Theme.MistPressed, Theme.Mist), r, radius)
                    fore = Theme.Charcoal : sub2 = Theme.Slate
            End Select
            If selected Then
                Dim m = Theme.DpiF(3)
                Gfx.Viewfinder(g, New RectangleF(r.X - m, r.Y - m, r.Width + m * 2, r.Height + m * 2), Theme.Ink, Theme.DpiF(8), Theme.DpiF(2))
            End If

            Dim box = Rectangle.Round(r)
            Dim state = g.Save()
            g.SetClip(r, CombineMode.Intersect)
            Dim pad = Theme.Dpi(8)
            Dim glyphW = Theme.Dpi(16)
            Dim wide = r.Width >= Theme.Dpi(220)
            Dim lineH = Theme.Dpi(20)
            Dim twoLines = r.Height >= Theme.Dpi(If(wide, 40, 36))
            Dim top = If(twoLines, box.Y + Theme.Dpi(4), box.Y + (box.Height - lineH) \ 2)
            Gfx.Glyph(g, LsPill.GlyphOf(a.Status), 8.5F, fore, New Rectangle(box.X + pad - Theme.Dpi(2), top, glyphW, lineH))
            Dim tx = box.X + pad + glyphW + Theme.Dpi(4)
            Dim tw = box.Right - tx - Theme.Dpi(6)
            Dim status = StatusCodes.Display(a.Status)
            If wide Then
                Dim line1 = $"{Range(a)}  ·  {a.ClientName}"
                If twoLines Then
                    Gfx.Text(g, line1, Theme.Label, fore, New Rectangle(tx, top, tw, lineH))
                    Gfx.Text(g, $"{a.PackageName} · {a.RefCode} · {status}", Theme.Hint, sub2, New Rectangle(tx, top + lineH, tw, Theme.Dpi(18)))
                Else
                    Gfx.Text(g, $"{line1} · {a.PackageName} · {status}", Theme.Label, fore, New Rectangle(tx, top, tw, lineH))
                End If
            Else
                Gfx.Text(g, a.ClientName, Theme.Label, fore, New Rectangle(tx, top, tw, lineH))
                If twoLines Then
                    ' Narrow week columns: drop the status word rather than cut it ("Confir…"); fill, outline and glyph still say it.
                    Dim timeText = $"{a.StartAt.ToString("h:mm", _en)}–{a.EndAt.ToString("h:mm", _en)}"
                    Dim full = $"{timeText} · {status}"
                    Dim room = box.Width - pad - Theme.Dpi(4)
                    Gfx.Text(g, If(Gfx.MeasureLine(full, Theme.Hint).Width <= room, full, timeText), Theme.Hint, sub2, New Rectangle(box.X + pad, top + lineH, room, Theme.Dpi(18)))
                End If
            End If
            g.Restore(state)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                _tick.Dispose()
                _tip.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
