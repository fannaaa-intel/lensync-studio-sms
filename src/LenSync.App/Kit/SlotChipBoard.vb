Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.Core.Models

Namespace Kit

    ''' <summary>
    ''' Step 2 of the availability picker (PLAN.md §6.5A): only the times that can be booked for the chosen day and
    ''' length, as large buttons grouped Morning / Afternoon / Evening. One line on top names the day and package
    ''' ("Sat, Dec 12 · Family / Barkada (30 min)"), plus the slots left when the Owner set them. An empty day says why and offers a jump to the
    ''' next free day. The control sizes its own height to its content.
    ''' Keyboard: arrows move between times, Enter or Space picks.
    ''' </summary>
    Public Class SlotChipBoard
        Inherits Control

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private _day As DayAvailability
        Private _packageName As String = String.Empty
        Private _hint As String = "Pick a day on the calendar first."
        Private _nextFree As DateTime?
        Private _selected As DateTime?
        Private _hover As DateTime?
        Private _hoverJump As Boolean
        Private _cursor As Integer = -1
        Private ReadOnly _chips As New List(Of (Chip As TimeChip, Box As Rectangle))
        Private _jump As Rectangle
        Private _layoutWidth As Integer = -1
        Private _perRow As Integer = 1
        Private _reflowing As Boolean

        ''' <summary>Raised when a time is picked. Read <see cref="SelectedChip"/>.</summary>
        Public Event TimePicked As EventHandler
        ''' <summary>The "Next free" link on an empty day.</summary>
        Public Event JumpRequested(d As DateTime)

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or
                     ControlStyles.UserPaint Or ControlStyles.Selectable, True)
            BackColor = Theme.White
            Font = Theme.Body
            TabStop = True
            Width = Theme.Dpi(420)
            Reflow()
        End Sub

        Public ReadOnly Property Day As DayAvailability
            Get
                Return _day
            End Get
        End Property

        Public ReadOnly Property SelectedChip As TimeChip
            Get
                If _day Is Nothing OrElse Not _selected.HasValue Then Return Nothing
                Return _day.Chips.FirstOrDefault(Function(c) c.StartAt = _selected.Value)
            End Get
        End Property

        ''' <summary>Pre-selects a start (e.g. the time an edit already has). Ignored when it isn't offered.</summary>
        Public Sub SelectStart(t As DateTime?)
            _selected = If(t.HasValue AndAlso _day IsNot Nothing AndAlso _day.Chips.Any(Function(c) c.StartAt = t.Value), t, CType(Nothing, DateTime?))
            Invalidate()
        End Sub

        ''' <summary>Shows a day's times. The current pick stays if that time is still offered.</summary>
        Public Sub ShowDay(day As DayAvailability, packageName As String, nextFree As DateTime?)
            _day = day
            _packageName = If(packageName, String.Empty)
            _nextFree = nextFree
            If _selected.HasValue AndAlso (day Is Nothing OrElse Not day.Chips.Any(Function(c) c.StartAt = _selected.Value)) Then _selected = Nothing
            _cursor = -1
            Reflow()
        End Sub

        ''' <summary>Shows a hint instead of times (no package yet, no day yet, loading).</summary>
        Public Sub ShowHint(text As String)
            _day = Nothing
            _selected = Nothing
            _hint = If(text, String.Empty)
            _cursor = -1
            Reflow()
        End Sub

        ' ---------------------------------------------------------------- layout
        ''' <summary>Smallest a chip may be; chips stretch so each row fills the board's width edge to edge.</summary>
        Private ReadOnly Property ChipSize As Size
            Get
                Return Theme.Dpi(100, 42)
            End Get
        End Property

        ''' <summary>Space between chips, the same across and down so the grid reads evenly.</summary>
        Private Shared ReadOnly Property ChipGap As Integer
            Get
                Return Theme.Dpi(10)
            End Get
        End Property

        Private Sub Reflow()
            If _reflowing Then Return
            _reflowing = True
            Try
                _chips.Clear()
                _jump = Rectangle.Empty
                _layoutWidth = Width
                Dim y = Theme.Dpi(36)
                If _day IsNot Nothing AndAlso _day.Chips.Count > 0 Then
                    Dim gap = ChipGap
                    Dim sz = ChipSize
                    Dim perRow = Math.Max(1, (Width + gap) \ (sz.Width + gap))
                    _perRow = perRow
                    ' Even widths that fill the row; the last column takes the leftover pixel or two.
                    ' A 1 px margin each side keeps the outer outlines from being clipped.
                    Dim cw = Math.Max(sz.Width \ 2, (Width - 2 - gap * (perRow - 1)) \ perRow)
                    For Each part In {DayPart.Morning, DayPart.Afternoon, DayPart.Evening}
                        Dim list = _day.Chips.Where(Function(c) c.Part = part).ToList()
                        If list.Count = 0 Then Continue For
                        y += Theme.Dpi(26)
                        For i = 0 To list.Count - 1
                            Dim col = i Mod perRow, row = i \ perRow
                            Dim x = 1 + col * (cw + gap)
                            Dim bw = If(col = perRow - 1, Math.Max(cw, Width - 1 - x), cw)
                            _chips.Add((list(i), New Rectangle(x, y + row * (sz.Height + gap), bw, sz.Height)))
                        Next
                        y += CInt(Math.Ceiling(list.Count / CDbl(perRow))) * (sz.Height + gap) + Theme.Dpi(8)
                    Next
                Else
                    y += Theme.Dpi(EmptyHeight96())
                End If
                Height = y + Theme.Dpi(4)
            Finally
                _reflowing = False
            End Try
            Invalidate()
        End Sub

        Private Function EmptyHeight96() As Integer
            Return If(_day IsNot Nothing AndAlso _nextFree.HasValue AndAlso _day.State <> DayState.Past, 104, 72)
        End Function

        Protected Overrides Sub OnSizeChanged(e As EventArgs)
            MyBase.OnSizeChanged(e)
            If Width <> _layoutWidth Then Reflow()
        End Sub

        ' ---------------------------------------------------------------- input
        Private Function ChipAt(p As Point) As TimeChip
            For Each c In _chips
                If c.Box.Contains(p) Then Return c.Chip
            Next
            Return Nothing
        End Function

        Private Sub Pick(c As TimeChip)
            If c Is Nothing Then Return
            _selected = c.StartAt
            _cursor = _chips.FindIndex(Function(x) x.Chip Is c)
            Invalidate()
            RaiseEvent TimePicked(Me, EventArgs.Empty)
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            Focus()
            If e.Button <> MouseButtons.Left Then Return
            If _jump.Contains(e.Location) AndAlso _nextFree.HasValue Then
                RaiseEvent JumpRequested(_nextFree.Value)
                Return
            End If
            Pick(ChipAt(e.Location))
        End Sub

        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim c = ChipAt(e.Location)
            Dim h = If(c Is Nothing, CType(Nothing, DateTime?), c.StartAt)
            Dim j = _jump.Contains(e.Location)
            If Not Nullable.Equals(h, _hover) OrElse j <> _hoverJump Then
                _hover = h
                _hoverJump = j
                Invalidate()
            End If
            Cursor = If(c IsNot Nothing OrElse j, Cursors.Hand, Cursors.Default)
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hover = Nothing
            _hoverJump = False
            Invalidate()
        End Sub

        Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
            Select Case keyData
                Case Keys.Left, Keys.Right, Keys.Up, Keys.Down, Keys.Enter, Keys.Space
                    Return True
            End Select
            Return MyBase.IsInputKey(keyData)
        End Function

        Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
            MyBase.OnKeyDown(e)
            If _chips.Count = 0 Then Return
            If _cursor < 0 Then _cursor = Math.Max(0, _chips.FindIndex(Function(x) _selected.HasValue AndAlso x.Chip.StartAt = _selected.Value))
            Dim perRow = _perRow
            Select Case e.KeyCode
                Case Keys.Left : _cursor = Math.Max(0, _cursor - 1)
                Case Keys.Right : _cursor = Math.Min(_chips.Count - 1, _cursor + 1)
                Case Keys.Up : _cursor = Math.Max(0, _cursor - perRow)
                Case Keys.Down : _cursor = Math.Min(_chips.Count - 1, _cursor + perRow)
                Case Keys.Enter, Keys.Space : Pick(_chips(_cursor).Chip)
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

        ' ---------------------------------------------------------------- paint
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(BackColor)
            Dim w = Width
            If _day Is Nothing Then
                PaintEmpty(g, Glyphs.Calendar, _hint, Nothing)
                Return
            End If
            Dim head = _day.Date.ToString("ddd, MMM d, yyyy", _en)
            ' The Dashboard shows times before a package is chosen (v1.9), so it passes no name.
            If _packageName.Length > 0 Then head &= $" · {_packageName} ({_day.DurationMin} min)"
            Select Case _day.State
                Case DayState.Closed
                    Gfx.Text(g, head, Theme.BodyBold, Theme.Ink, New Rectangle(0, 0, w, Theme.Dpi(28)))
                    PaintEmpty(g, Glyphs.Lock, LenSync.Core.Services.ScheduleRules.ClosedText(_day.ClosedReason), "Nothing can be booked on this day.")
                    Return
                Case DayState.Past
                    Gfx.Text(g, head, Theme.BodyBold, Theme.Ink, New Rectangle(0, 0, w, Theme.Dpi(28)))
                    PaintEmpty(g, Glyphs.Clock, "This day has passed.", Nothing)
                    Return
                Case DayState.Full
                    Gfx.Text(g, head, Theme.BodyBold, Theme.Ink, New Rectangle(0, 0, w, Theme.Dpi(28)))
                    If _day.LimitReached Then
                        PaintEmpty(g, Glyphs.Info, $"Full: {_day.SessionsBooked} of {_day.SessionLimit.GetValueOrDefault()} slots booked.", "The Owner sets the slots of a date in Settings, Daily slots.")
                    Else
                        PaintEmpty(g, Glyphs.Info, If(_packageName.Length > 0, $"Fully booked for {_day.DurationMin} min.", "Fully booked."), "No start time on this day leaves room for the whole session and the buffer.")
                    End If
                    Return
            End Select
            If _day.SlotsLeft.HasValue Then head &= $" · {_day.SlotsLeft.Value} slot{If(_day.SlotsLeft.Value = 1, "", "s")} left"
            Gfx.Text(g, head, Theme.BodyBold, Theme.Ink, New Rectangle(0, 0, w, Theme.Dpi(28)))

            Dim lastPart As DayPart? = Nothing
            For i = 0 To _chips.Count - 1
                Dim c = _chips(i)
                If Not lastPart.HasValue OrElse lastPart.Value <> c.Chip.Part Then
                    lastPart = c.Chip.Part
                    Dim caption = c.Chip.Part.ToString().ToUpperInvariant()
                    Gfx.Text(g, caption, Theme.Caption, Theme.Slate, New Rectangle(0, c.Box.Y - Theme.Dpi(24), w, Theme.Dpi(20)))
                End If
                Dim r As RectangleF = c.Box
                Dim selected = _selected.HasValue AndAlso _selected.Value = c.Chip.StartAt
                Dim hover = _hover.HasValue AndAlso _hover.Value = c.Chip.StartAt
                Dim radius = Theme.DpiF(Theme.RadiusSmall)
                If selected Then
                    Gfx.FillRounded(g, Theme.Gold, r, radius)
                ElseIf hover Then
                    Gfx.FillRounded(g, Theme.SnowHover, r, radius)
                    Gfx.DrawRounded(g, Theme.Slate, r, radius, Theme.DpiF(1.25F))
                Else
                    Gfx.FillRounded(g, Theme.White, r, radius)
                    Gfx.DrawRounded(g, Theme.Silver, r, radius)
                End If
                If Focused AndAlso i = _cursor AndAlso Not selected Then
                    Gfx.DrawRounded(g, Theme.Charcoal, New RectangleF(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6), radius, Theme.DpiF(1), dashed:=True)
                End If
                Gfx.Text(g, c.Chip.StartAt.ToString("h:mm tt", _en), If(selected, Theme.BodyBold, Theme.Body), Theme.Ink,
                         c.Box, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Next
        End Sub

        Private Sub PaintEmpty(g As Graphics, glyph As String, title As String, detail As String)
            Dim box As New RectangleF(0, Theme.Dpi(36), Width - 1, Theme.Dpi(EmptyHeight96()) - Theme.Dpi(8))
            If _day Is Nothing Then box.Y = 0
            Gfx.FillRounded(g, Theme.Snow, box, Theme.DpiF(Theme.RadiusSmall))
            Gfx.DrawRounded(g, Theme.Mist, box, Theme.DpiF(Theme.RadiusSmall))
            Dim x = CInt(box.X) + Theme.Dpi(16)
            Dim y = CInt(box.Y) + Theme.Dpi(12)
            Gfx.Glyph(g, glyph, 12.0F, Theme.Charcoal, New Rectangle(x, y, Theme.Dpi(22), Theme.Dpi(24)))
            Dim tx = x + Theme.Dpi(34), tw = CInt(box.Right) - tx - Theme.Dpi(12)
            Gfx.Text(g, title, Theme.Label, Theme.Ink, New Rectangle(tx, y, tw, Theme.Dpi(24)))
            If Not String.IsNullOrEmpty(detail) Then
                Gfx.Text(g, detail, Theme.Small, Theme.Slate, New Rectangle(tx, y + Theme.Dpi(24), tw, Theme.Dpi(20)))
            End If
            _jump = Rectangle.Empty
            If _day IsNot Nothing AndAlso _nextFree.HasValue AndAlso _day.State <> DayState.Past Then
                Dim text = $"Next free day: {_nextFree.Value.ToString("ddd, MMM d, yyyy", _en)}"
                Dim jw = Gfx.MeasureLine(text, Theme.Label).Width + Theme.Dpi(40)
                _jump = New Rectangle(tx, y + Theme.Dpi(50), jw, Theme.Dpi(32))
                Gfx.FillRounded(g, If(_hoverJump, Theme.Charcoal, Theme.Ink), _jump, Theme.DpiF(Theme.RadiusSmall))
                Gfx.Text(g, text, Theme.Label, Color.White, New Rectangle(_jump.X + Theme.Dpi(12), _jump.Y, _jump.Width - Theme.Dpi(30), _jump.Height))
                Gfx.Glyph(g, Glyphs.Forward, 8.0F, Color.White, New Rectangle(_jump.Right - Theme.Dpi(24), _jump.Y, Theme.Dpi(16), _jump.Height))
            End If
        End Sub

    End Class

End Namespace
