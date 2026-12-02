Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.App.Kit
Imports LenSync.Core.Models

Namespace Views

    ' ======================================================================== Needs confirmation
    ''' <summary>
    ''' The Today board's inspector (PLAN.md §6.4 confirmation list): Pending sessions for today and tomorrow, each
    ''' with Copy message (ready-to-paste text for Messenger or SMS) and Confirm. Clicking an item opens it.
    ''' </summary>
    Public NotInheritable Class ConfirmationPanel
        Inherits Panel

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly pnlList As New Panel()
        Private _items As New List(Of AppointmentListItem)

        Public Event OpenRequested(appointmentId As Integer)
        Public Event CopyRequested(appointmentId As Integer)
        Public Event ConfirmRequested(appointmentId As Integer)

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = Theme.White
            Dock = DockStyle.Fill
            pnlList.AutoScroll = True
            pnlList.BackColor = Theme.White
            Controls.Add(pnlList)
        End Sub

        Private ReadOnly Property HeadH As Integer
            Get
                Return Theme.Dpi(128)
            End Get
        End Property

        Public Sub ShowItems(items As IEnumerable(Of AppointmentListItem))
            _items = If(items Is Nothing, New List(Of AppointmentListItem), items.ToList())
            pnlList.SuspendLayout()
            For Each c In pnlList.Controls.Cast(Of Control)().ToList()
                c.Dispose()
            Next
            pnlList.Controls.Clear()
            For Each a In _items
                Dim row As New ConfirmationItem(a)
                AddHandler row.OpenRequested, Sub(id) RaiseEvent OpenRequested(id)
                AddHandler row.CopyRequested, Sub(id) RaiseEvent CopyRequested(id)
                AddHandler row.ConfirmRequested, Sub(id) RaiseEvent ConfirmRequested(id)
                pnlList.Controls.Add(row)
            Next
            pnlList.ResumeLayout()
            pnlList.Visible = _items.Count > 0
            PerformLayout()
            Invalidate()
        End Sub

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            Dim pad = Theme.Dpi(20)
            pnlList.Bounds = New Rectangle(1, HeadH, Math.Max(0, Width - 1), Math.Max(0, Height - HeadH))
            Dim w = pnlList.ClientSize.Width - pad * 2
            Dim y = pnlList.AutoScrollPosition.Y
            For Each c As Control In pnlList.Controls
                c.Bounds = New Rectangle(pad, y, Math.Max(Theme.Dpi(200), w), c.Height)
                y += c.Height + Theme.Dpi(10)
            Next
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(Theme.White)
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, 0, 0, 0, Height)
            End Using
            Dim x = Theme.Dpi(24), w = Width - Theme.Dpi(48)
            Gfx.Text(g, "Needs confirmation", Theme.TitleSmall, Theme.Ink, New Rectangle(x, Theme.Dpi(24), w - Theme.Dpi(48), Theme.Dpi(28)))
            Dim count = _items.Count.ToString()
            Dim pw = Gfx.MeasureLine(count, Theme.Caption).Width + Theme.Dpi(18)
            Dim pr As New RectangleF(x + w - pw, Theme.Dpi(28), pw, Theme.Dpi(22))
            If _items.Count > 0 Then
                Gfx.FillRounded(g, Theme.Ink, pr, pr.Height / 2)
                Gfx.Text(g, count, Theme.Caption, Color.White, Rectangle.Round(pr), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Else
                Gfx.DrawRounded(g, Theme.Silver, pr, pr.Height / 2)
                Gfx.Text(g, count, Theme.Caption, Theme.Slate, Rectangle.Round(pr), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            End If
            Gfx.Paragraph(g, "Pending sessions for today and tomorrow. Copy the message into Messenger or SMS, then Confirm when the client replies.",
                          Theme.Small, Theme.Slate, New Rectangle(x, Theme.Dpi(60), w, Theme.Dpi(56)))
            If _items.Count = 0 Then
                Dim box As New RectangleF(x, HeadH + Theme.Dpi(8), w, Theme.Dpi(120))
                Gfx.Viewfinder(g, box, Theme.Mist, Theme.DpiF(16), Theme.DpiF(1.5F))
                Gfx.Glyph(g, Glyphs.Completed, 16.0F, Theme.Slate, New Rectangle(CInt(box.X), CInt(box.Y) + Theme.Dpi(20), CInt(box.Width), Theme.Dpi(30)))
                Gfx.Text(g, "All caught up", Theme.Label, Theme.Ink, New Rectangle(CInt(box.X), CInt(box.Y) + Theme.Dpi(56), CInt(box.Width), Theme.Dpi(22)), TextFormatFlags.HorizontalCenter)
                Gfx.Text(g, "Nothing waits for confirmation.", Theme.Small, Theme.Slate, New Rectangle(CInt(box.X), CInt(box.Y) + Theme.Dpi(78), CInt(box.Width), Theme.Dpi(20)), TextFormatFlags.HorizontalCenter)
            End If
        End Sub

    End Class

    ''' <summary>One Pending appointment in the confirmation list.</summary>
    Friend NotInheritable Class ConfirmationItem
        Inherits Control

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly _item As AppointmentListItem
        Private ReadOnly btnCopy As New LsButton With {.Text = "Copy message", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Copy}
        Private ReadOnly btnConfirm As New LsButton With {.Text = "Confirm", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Check}
        Private _hover As Boolean

        Public Event OpenRequested(appointmentId As Integer)
        Public Event CopyRequested(appointmentId As Integer)
        Public Event ConfirmRequested(appointmentId As Integer)

        Public Sub New(item As AppointmentListItem)
            _item = item
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = Theme.White
            Height = Theme.Dpi(If(IsLate, 140, 118))
            Cursor = Cursors.Hand
            btnCopy.Height = Theme.Dpi(34)
            btnConfirm.Height = Theme.Dpi(34)
            Controls.AddRange(New Control() {btnCopy, btnConfirm})
            AddHandler btnCopy.Click, Sub(s, e) RaiseEvent CopyRequested(_item.AppointmentId)
            AddHandler btnConfirm.Click, Sub(s, e) RaiseEvent ConfirmRequested(_item.AppointmentId)
        End Sub

        ''' <summary>The session should have started already: staff check the client in or cancel it.</summary>
        Private ReadOnly Property IsLate As Boolean
            Get
                Return _item.StartAt < LenSync.Core.Common.Clock.Now
            End Get
        End Property

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            MyBase.OnLayout(e)
            Dim pad = Theme.Dpi(14), gap = Theme.Dpi(8)
            Dim w = (Width - pad * 2 - gap) \ 2
            Dim y = Height - pad - btnCopy.Height
            btnCopy.Bounds = New Rectangle(pad, y, w, btnCopy.Height)
            btnConfirm.Bounds = New Rectangle(pad + w + gap, y, Width - pad * 2 - w - gap, btnConfirm.Height)
        End Sub

        Protected Overrides Sub OnMouseEnter(e As EventArgs)
            MyBase.OnMouseEnter(e)
            _hover = True
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseLeave(e As EventArgs)
            MyBase.OnMouseLeave(e)
            _hover = False
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseClick(e As MouseEventArgs)
            MyBase.OnMouseClick(e)
            If e.Button = MouseButtons.Left Then RaiseEvent OpenRequested(_item.AppointmentId)
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(Theme.White)
            Dim r As New RectangleF(0, 0, Width - 1, Height - 1)
            Gfx.FillRounded(g, If(_hover, Theme.Snow, Theme.White), r, Theme.DpiF(Theme.RadiusSmall))
            Gfx.DrawRounded(g, If(_hover, Theme.Slate, Theme.Mist), r, Theme.DpiF(Theme.RadiusSmall))
            Dim pad = Theme.Dpi(14)
            Dim today = LenSync.Core.Common.Clock.Today
            Dim whenText = If(_item.StartAt.Date = today, "Today", "Tomorrow") & " " & _item.StartAt.ToString("h:mm tt", _en)
            Dim pillW = Gfx.MeasureLine(whenText, Theme.Caption).Width + Theme.Dpi(38)
            Dim pill As New RectangleF(Width - pad - pillW, pad, pillW, Theme.Dpi(22))
            LsPill.Draw(g, pill, LsPillStyle.Outline, Glyphs.Clock, whenText)
            Gfx.Text(g, _item.ClientName, Theme.BodyBold, Theme.Ink, New Rectangle(pad, pad, CInt(pill.X) - pad - Theme.Dpi(6), Theme.Dpi(22)))
            Gfx.Text(g, $"{_item.PackageName} · {_item.RefCode}", Theme.Small, Theme.Slate, New Rectangle(pad, pad + Theme.Dpi(26), Width - pad * 2, Theme.Dpi(20)))
            If IsLate Then
                Gfx.Glyph(g, Glyphs.Warning, 8.0F, Theme.Ink, New Rectangle(pad, pad + Theme.Dpi(50), Theme.Dpi(14), Theme.Dpi(18)))
                Gfx.Text(g, "Time passed: check in or cancel.", Theme.Hint, Theme.Ink,
                         New Rectangle(pad + Theme.Dpi(20), pad + Theme.Dpi(50), Width - pad * 2 - Theme.Dpi(20), Theme.Dpi(18)))
            End If
        End Sub

    End Class

    ' ======================================================================== back link wrapper
    ''' <summary>An inspector with a "← back" link above it (Today: back to Needs confirmation).</summary>
    Public NotInheritable Class BackLinkInspector
        Inherits Panel

        Private ReadOnly lnkBack As New LsLink With {.Glyph = Glyphs.Back}
        Private ReadOnly pnlTop As New Panel()

        Public Event BackRequested As EventHandler

        Public Sub New(content As Control, backText As String)
            BackColor = Theme.White
            Dock = DockStyle.Fill
            pnlTop.Dock = DockStyle.Top
            pnlTop.Height = Theme.Dpi(44)
            pnlTop.BackColor = Theme.White
            AddHandler pnlTop.Paint, Sub(s, e)
                                         Using p As New Pen(Theme.Mist, 1)
                                             e.Graphics.DrawLine(p, 0, 0, 0, pnlTop.Height)
                                             e.Graphics.DrawLine(p, 0, pnlTop.Height - 1, pnlTop.Width, pnlTop.Height - 1)
                                         End Using
                                     End Sub
            lnkBack.Text = backText
            lnkBack.Location = New Point(Theme.Dpi(24), Theme.Dpi(12))
            AddHandler lnkBack.Click, Sub(s, e) RaiseEvent BackRequested(Me, EventArgs.Empty)
            pnlTop.Controls.Add(lnkBack)
            content.Dock = DockStyle.Fill
            Controls.Add(content)
            Controls.Add(pnlTop)
        End Sub

    End Class

    ' ======================================================================== day agenda
    ''' <summary>
    ''' The Availability view's inspector: the picked day's hours and the sessions already booked, so staff can
    ''' answer "what's taken?" too. Client names stay on screen; Copy free times never includes them.
    ''' </summary>
    Public NotInheritable Class DayAgendaInspector
        Inherits Panel

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private _day As ScheduleDay

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = Theme.White
            Dock = DockStyle.Fill
        End Sub

        Public Sub ShowDay(day As ScheduleDay)
            _day = day
            Invalidate()
        End Sub

        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(Theme.White)
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, 0, 0, 0, Height)
            End Using
            Dim x = Theme.Dpi(24), w = Width - Theme.Dpi(48), y = Theme.Dpi(28)
            If _day Is Nothing Then
                Gfx.Text(g, "Answering an inquiry", Theme.TitleSmall, Theme.Ink, New Rectangle(x, y, w, Theme.Dpi(26)))
                y += Theme.Dpi(40)
                For Each para In {"1. Choose the package the client asked about (and any extra time).",
                                  "2. Pick a day. Each day says how many start times are left for that length.",
                                  "3. Pick a time, then Book this time. Or use Copy free times and paste the list into Messenger or SMS."}
                    Dim h = Gfx.MeasureParagraph(para, Theme.Small, w).Height
                    Gfx.Paragraph(g, para, Theme.Small, Theme.Charcoal, New Rectangle(x, y, w, h))
                    y += h + Theme.Dpi(10)
                Next
                Return
            End If
            Gfx.Text(g, _day.Date.ToString("dddd, MMM d", _en), Theme.TitleSmall, Theme.Ink, New Rectangle(x, y, w, Theme.Dpi(26)))
            y += Theme.Dpi(30)
            Dim hours = If(_day.IsClosed, "Closed: " & _day.ClosedReason,
                           $"Open {Today(_day.OpensAt.Value).ToString("h:mm tt", _en)} – {Today(_day.ClosesAt.Value).ToString("h:mm tt", _en)}")
            Gfx.Text(g, hours, Theme.Small, Theme.Slate, New Rectangle(x, y, w, Theme.Dpi(20)))
            y += Theme.Dpi(34)
            Gfx.Text(g, "ALREADY BOOKED", Theme.Caption, Theme.Slate, New Rectangle(x, y, w, Theme.Dpi(18)))
            y += Theme.Dpi(24)
            If _day.Items.Count = 0 Then
                Gfx.Text(g, "Nothing booked yet.", Theme.Small, Theme.Charcoal, New Rectangle(x, y, w, Theme.Dpi(20)))
                Return
            End If
            Dim rowH = Theme.Dpi(44)
            Dim shown = 0
            For Each a In _day.Items
                If y + rowH > Height - Theme.Dpi(40) Then Exit For
                Dim pillW = LsPill.StatusWidth(a.Status)
                Gfx.Text(g, $"{a.StartAt.ToString("h:mm", _en)} – {a.EndAt.ToString("h:mm tt", _en)}", Theme.Label, Theme.Ink, New Rectangle(x, y, w - pillW - Theme.Dpi(6), Theme.Dpi(20)))
                LsPill.DrawStatus(g, New RectangleF(x + w - pillW, y, pillW, Theme.Dpi(20)), a.Status)
                Gfx.Text(g, $"{a.ClientName} · {a.PackageName}", Theme.Hint, Theme.Slate, New Rectangle(x, y + Theme.Dpi(20), w, Theme.Dpi(18)))
                y += rowH
                shown += 1
            Next
            If shown < _day.Items.Count Then Gfx.Text(g, $"+{_day.Items.Count - shown} more · see Calendar", Theme.Hint, Theme.Slate, New Rectangle(x, y, w, Theme.Dpi(18)))
        End Sub

        Private Shared Function Today(t As TimeSpan) As DateTime
            Return New DateTime(2000, 1, 1).Add(t)
        End Function

    End Class

End Namespace
