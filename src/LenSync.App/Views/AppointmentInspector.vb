Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.App.Kit
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Views

    ''' <summary>
    ''' One appointment in the shell's inspector: code and status, client, when, package, its inclusions and add-ons, quoted
    ''' amount, links to the booking it replaced or was replaced by, the next step of the workflow as the main
    ''' button (Mark completed, from the session day on), Edit / Reschedule / Cancel, then the status history.
    ''' </summary>
    Public NotInheritable Class AppointmentInspector
        Inherits Panel

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private _detail As AppointmentDetail
        Private _actions As AppointmentActions
        Private _buttonsTop As Integer
        Private _linkFrom As Rectangle
        Private _linkTo As Rectangle
        Private _hoverLink As Integer
        Private ReadOnly btnPrimary As New LsButton With {.Kind = LsButtonKind.Primary}
        Private ReadOnly btnEdit As New LsButton With {.Text = "Edit", .Kind = LsButtonKind.Secondary, .Glyph = ChrW(&HE70F)}
        Private ReadOnly btnReschedule As New LsButton With {.Text = "Reschedule", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Calendar}
        Private ReadOnly btnCancelAppt As New LsButton With {.Text = "Cancel appointment…", .Kind = LsButtonKind.Ghost, .Glyph = Glyphs.Cancel}
        Private ReadOnly btnSlip As New LsButton With {.Text = "Print slip", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Print}
        Private ReadOnly btnCopyMsg As New LsButton With {.Text = "Copy message", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Copy}
        Private _primaryAction As AppointmentActions
        Private _emptyHint As String = "Select an appointment in the list to see its details: mark it completed, reschedule or cancel it."

        Public Event ActionRequested(action As AppointmentActions)
        Public Event OpenRequested(appointmentId As Integer)
        ''' <summary>"Print slip": the A5 appointment slip (PLAN.md §6.4).</summary>
        Public Event SlipRequested(appointmentId As Integer)
        ''' <summary>"Copy message": the confirmation text for Messenger or SMS.</summary>
        Public Event CopyRequested(appointmentId As Integer)

        Public Sub New()
            SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
            BackColor = Theme.White
            Dock = DockStyle.Fill
            AutoScroll = True   ' inclusions, add-ons and notes together can be taller than a 720 px screen
            Controls.AddRange(New Control() {btnPrimary, btnEdit, btnReschedule, btnCancelAppt, btnSlip, btnCopyMsg})
            AddHandler btnPrimary.Click, Sub(s, e) RaiseEvent ActionRequested(_primaryAction)
            AddHandler btnEdit.Click, Sub(s, e) RaiseEvent ActionRequested(AppointmentActions.Edit)
            AddHandler btnReschedule.Click, Sub(s, e) RaiseEvent ActionRequested(AppointmentActions.Reschedule)
            AddHandler btnCancelAppt.Click, Sub(s, e) RaiseEvent ActionRequested(AppointmentActions.Cancel)
            AddHandler btnSlip.Click, Sub(s, e) If _detail IsNot Nothing Then RaiseEvent SlipRequested(_detail.AppointmentId)
            AddHandler btnCopyMsg.Click, Sub(s, e) If _detail IsNot Nothing Then RaiseEvent CopyRequested(_detail.AppointmentId)
            ShowDetail(Nothing, AppointmentActions.None)
        End Sub

        ''' <summary>What the empty inspector says (differs between the list and the timelines).</summary>
        Public Property EmptyHint As String
            Get
                Return _emptyHint
            End Get
            Set(value As String)
                _emptyHint = If(value, String.Empty)
                Invalidate()
            End Set
        End Property

        Public ReadOnly Property Detail As AppointmentDetail
            Get
                Return _detail
            End Get
        End Property

        Public Sub ShowDetail(d As AppointmentDetail, actions As AppointmentActions)
            _detail = d
            _actions = If(d Is Nothing, AppointmentActions.None, actions)
            _primaryAction = AppointmentActions.None
            If Has(AppointmentActions.Complete) Then
                _primaryAction = AppointmentActions.Complete : btnPrimary.Text = "Mark completed" : btnPrimary.Glyph = Glyphs.Completed
            End If
            btnPrimary.Visible = _primaryAction <> AppointmentActions.None
            btnEdit.Visible = Has(AppointmentActions.Edit)
            btnReschedule.Visible = Has(AppointmentActions.Reschedule)
            btnCancelAppt.Visible = Has(AppointmentActions.Cancel)
            ' A slip for any booking that still happens or happened; the confirmation text only before the session.
            btnSlip.Visible = d IsNot Nothing AndAlso d.Status <> AppointmentStatus.Cancelled AndAlso d.Status <> AppointmentStatus.Rescheduled
            btnCopyMsg.Visible = d IsNot Nothing AndAlso d.Status = AppointmentStatus.Pending
            PerformLayout()
            Invalidate()
        End Sub

        Private Function Has(a As AppointmentActions) As Boolean
            Return (_actions And a) = a AndAlso a <> AppointmentActions.None
        End Function

        Private ReadOnly Property Pad As Integer
            Get
                Return Theme.Dpi(24)
            End Get
        End Property

        Private ReadOnly Property InnerWidth As Integer
            Get
                Return ClientSize.Width - Pad * 2
            End Get
        End Property

        ' ---------------------------------------------------------------- layout
        ''' <summary>Height of everything above the buttons; mirrors <see cref="OnPaint"/>.</summary>
        Private Function ComputeButtonsTop() As Integer
            If _detail Is Nothing Then Return 0
            Dim y = Theme.Dpi(24) + Theme.Dpi(34) + Theme.Dpi(46) + Theme.Dpi(12)   ' code + client
            y += Theme.Dpi(72) + Theme.Dpi(14)                                       ' when card
            y += Theme.Dpi(24) * (3 + _detail.Lines.Count)                           ' package, add-ons, people, quoted
            y += InclusionsHeight()
            y += Theme.Dpi(8)
            If _detail.RescheduledFromId.HasValue Then y += Theme.Dpi(24)
            If _detail.RescheduledToId.HasValue Then y += Theme.Dpi(24)
            If _detail.Status = AppointmentStatus.Cancelled AndAlso Not String.IsNullOrWhiteSpace(_detail.CancelReason) Then y += Theme.Dpi(24)
            If Not String.IsNullOrWhiteSpace(_detail.Notes) Then y += NotesHeight() + Theme.Dpi(12)
            Return y + Theme.Dpi(8)
        End Function

        Private Const InclusionRow96 As Integer = 20

        Private Function InclusionsHeight() As Integer
            If _detail.Inclusions.Count = 0 Then Return 0
            Return Theme.Dpi(InclusionRow96) * (_detail.Inclusions.Count + 1) + Theme.Dpi(6)
        End Function

        Private Function NotesHeight() As Integer
            Dim h = Gfx.MeasureParagraph(_detail.Notes.Trim(), Theme.Small, InnerWidth - Theme.Dpi(48)).Height
            Return Math.Min(Theme.Dpi(76), h) + Theme.Dpi(22)
        End Function

        Protected Overrides Sub OnLayout(e As LayoutEventArgs)
            ' The base constructor triggers layout before the buttons exist.
            If btnCopyMsg Is Nothing Then Return
            ' Room for everything down to the first history lines; taller than the panel = it scrolls. Set before the
            ' base layout, which is what shows or hides the scrollbar.
            _buttonsTop = ComputeButtonsTop()
            Dim need As New Size(0, If(_detail Is Nothing, 0, HistoryTop + Theme.Dpi(60)))
            If AutoScrollMinSize <> need Then AutoScrollMinSize = need
            MyBase.OnLayout(e)
            _buttonsTop = ComputeButtonsTop()
            Dim h = Theme.Dpi(Theme.ButtonHeight)
            Dim y = _buttonsTop + AutoScrollPosition.Y
            If btnPrimary.Visible Then
                btnPrimary.Bounds = New Rectangle(Pad, y, InnerWidth, h)
                y += h + Theme.Dpi(8)
            End If
            ' Edit and Reschedule share a row; Cancel sits below as a quieter text button.
            Dim row = {btnEdit, btnReschedule}.Where(Function(b) b.Visible).ToList()
            If row.Count > 0 Then
                Dim gap = Theme.Dpi(8)
                Dim w = (InnerWidth - gap * (row.Count - 1)) \ row.Count
                For i = 0 To row.Count - 1
                    Dim bw = If(i = row.Count - 1, InnerWidth - (w + gap) * (row.Count - 1), w)
                    row(i).Bounds = New Rectangle(Pad + i * (w + gap), y, bw, h)
                Next
                y += h + Theme.Dpi(4)
            End If
            If btnCancelAppt.Visible Then
                btnCancelAppt.Bounds = New Rectangle(Pad, y, InnerWidth, h)
                y += h + Theme.Dpi(4)
            End If
            ' Print slip and Copy message share the last row.
            Dim extras = {btnSlip, btnCopyMsg}.Where(Function(b) b.Visible).ToList()
            If extras.Count > 0 Then
                Dim gap = Theme.Dpi(8)
                Dim w = (InnerWidth - gap * (extras.Count - 1)) \ extras.Count
                For i = 0 To extras.Count - 1
                    Dim bw = If(i = extras.Count - 1, InnerWidth - (w + gap) * (extras.Count - 1), w)
                    extras(i).Bounds = New Rectangle(Pad + i * (w + gap), y, bw, h)
                Next
            End If
        End Sub

        Private ReadOnly Property HistoryTop As Integer
            Get
                Dim y = _buttonsTop
                If btnPrimary.Visible Then y += Theme.Dpi(Theme.ButtonHeight) + Theme.Dpi(8)
                If btnEdit.Visible OrElse btnReschedule.Visible Then y += Theme.Dpi(Theme.ButtonHeight) + Theme.Dpi(4)
                If btnCancelAppt.Visible Then y += Theme.Dpi(Theme.ButtonHeight) + Theme.Dpi(4)
                If btnSlip.Visible OrElse btnCopyMsg.Visible Then y += Theme.Dpi(Theme.ButtonHeight)
                Return y + Theme.Dpi(20)
            End Get
        End Property

        ' ---------------------------------------------------------------- links
        Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
            MyBase.OnMouseMove(e)
            Dim at As New Point(e.X, e.Y - AutoScrollPosition.Y)
            Dim h = If(_linkFrom.Contains(at), 1, If(_linkTo.Contains(at), 2, 0))
            If h <> _hoverLink Then
                _hoverLink = h
                Invalidate()
            End If
            Cursor = If(h > 0, Cursors.Hand, Cursors.Default)
        End Sub

        Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
            MyBase.OnMouseDown(e)
            If _detail Is Nothing Then Return
            Dim at As New Point(e.X, e.Y - AutoScrollPosition.Y)
            If _linkFrom.Contains(at) AndAlso _detail.RescheduledFromId.HasValue Then RaiseEvent OpenRequested(_detail.RescheduledFromId.Value)
            If _linkTo.Contains(at) AndAlso _detail.RescheduledToId.HasValue Then RaiseEvent OpenRequested(_detail.RescheduledToId.Value)
        End Sub

        Protected Overrides Sub OnScroll(se As ScrollEventArgs)
            MyBase.OnScroll(se)
            Invalidate()
        End Sub

        Protected Overrides Sub OnMouseWheel(e As MouseEventArgs)
            MyBase.OnMouseWheel(e)
            Invalidate()
        End Sub

        ' ---------------------------------------------------------------- paint
        Protected Overrides Sub OnPaint(e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.Clear(Theme.White)
            Using p As New Pen(Theme.Mist, 1)
                g.DrawLine(p, 0, 0, 0, Height)
            End Using
            _linkFrom = Rectangle.Empty
            _linkTo = Rectangle.Empty
            If _detail Is Nothing Then
                Gfx.Text(g, "Appointment details", Theme.TitleSmall, Theme.Ink, New Rectangle(Pad, Theme.Dpi(28), InnerWidth, Theme.Dpi(26)))
                Gfx.Paragraph(g, _emptyHint, Theme.Small, Theme.Slate, New Rectangle(Pad, Theme.Dpi(66), InnerWidth, Theme.Dpi(60)))
                Dim box As New RectangleF(Pad, Theme.Dpi(140), InnerWidth, Theme.Dpi(120))
                Gfx.DrawRounded(g, Theme.Mist, box, Theme.DpiF(Theme.RadiusSmall))
                Gfx.Text(g, "Nothing selected", Theme.Small, Theme.Silver, Rectangle.Round(box), TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
                Return
            End If
            g.TranslateTransform(0, AutoScrollPosition.Y)
            Dim d = _detail
            Dim y = Theme.Dpi(24)

            ' Code and status.
            Dim pillW = LsPill.StatusWidth(d.Status)
            Gfx.Text(g, d.RefCode, Theme.TitleSmall, Theme.Ink, New Rectangle(Pad, y, InnerWidth - pillW - Theme.Dpi(8), Theme.Dpi(28)))
            LsPill.DrawStatus(g, New RectangleF(ClientSize.Width - Pad - pillW, y + Theme.DpiF(2), pillW, Theme.DpiF(24)), d.Status)
            y += Theme.Dpi(34)
            Gfx.Text(g, d.ClientName, Theme.BodyBold, Theme.Ink, New Rectangle(Pad, y, InnerWidth, Theme.Dpi(22)))
            Gfx.Text(g, Validators.FormatMobile(d.MobileNo), Theme.Small, Theme.Slate, New Rectangle(Pad, y + Theme.Dpi(22), InnerWidth, Theme.Dpi(20)))
            y += Theme.Dpi(46) + Theme.Dpi(12)

            ' When.
            Dim card As New RectangleF(Pad, y, InnerWidth, Theme.Dpi(72))
            Dim isFinal = StatusWorkflow.IsFinal(d.Status)
            Gfx.FillRounded(g, Theme.Snow, card, Theme.DpiF(Theme.RadiusSmall))
            If Not isFinal Then Gfx.DrawRounded(g, Theme.Ink, card, Theme.DpiF(Theme.RadiusSmall), Theme.DpiF(1.5F))
            Gfx.Glyph(g, Glyphs.Calendar, 13.0F, If(isFinal, Theme.Slate, Theme.Ink), New Rectangle(Pad + Theme.Dpi(14), y + Theme.Dpi(12), Theme.Dpi(24), Theme.Dpi(26)))
            Dim tx = Pad + Theme.Dpi(48)
            Gfx.Text(g, d.StartAt.ToString(Theme.LongDateFormat, _en), Theme.Label, Theme.Ink, New Rectangle(tx, y + Theme.Dpi(12), InnerWidth - Theme.Dpi(56), Theme.Dpi(22)))
            Gfx.Text(g, $"{d.StartAt.ToString("h:mm", _en)} – {d.EndAt.ToString("h:mm tt", _en)} · {d.DurationMin} min", Theme.Body, Theme.Charcoal,
                     New Rectangle(tx, y + Theme.Dpi(36), InnerWidth - Theme.Dpi(56), Theme.Dpi(22)))
            y += Theme.Dpi(72) + Theme.Dpi(14)

            ' Package, add-ons, people, quoted.
            KeyValue(g, Glyphs.Camera, "Package", d.PackageName, y) : y += Theme.Dpi(24)
            If d.Inclusions.Count > 0 Then
                ' v1.9 (client): what the package includes, a check per line under its name.
                Gfx.Text(g, "Inclusions", Theme.Small, Theme.Slate, New Rectangle(Pad + Theme.Dpi(24), y, Theme.Dpi(96), Theme.Dpi(InclusionRow96)))
                y += Theme.Dpi(InclusionRow96)
                Dim ix = Pad + Theme.Dpi(24)
                For Each line In d.Inclusions
                    Gfx.Glyph(g, Glyphs.Check, 7.5F, Theme.GoldDeep, New Rectangle(ix, y, Theme.Dpi(14), Theme.Dpi(InclusionRow96)))
                    Gfx.Text(g, line.Text, Theme.Small, Theme.Charcoal, New Rectangle(ix + Theme.Dpi(20), y, InnerWidth - Theme.Dpi(44), Theme.Dpi(InclusionRow96)))
                    y += Theme.Dpi(InclusionRow96)
                Next
                y += Theme.Dpi(6)
            End If
            For Each l In d.Lines
                KeyValue(g, Glyphs.Add, "Add-on", $"{l.Name} × {l.Qty}", y) : y += Theme.Dpi(24)
            Next
            KeyValue(g, Glyphs.People, "People", d.PaxCount.ToString(), y) : y += Theme.Dpi(24)
            KeyValue(g, Glyphs.Shop, "Quoted", $"{Validators.FormatMoney(d.QuotedTotal)} (not collected)", y) : y += Theme.Dpi(24)
            y += Theme.Dpi(8)

            ' Links and reasons.
            If d.RescheduledFromId.HasValue Then
                _linkFrom = LinkRow(g, Glyphs.Back, "Rescheduled from " & d.RescheduledFromRef, y, _hoverLink = 1) : y += Theme.Dpi(24)
            End If
            If d.RescheduledToId.HasValue Then
                _linkTo = LinkRow(g, Glyphs.Forward, "Moved to " & d.RescheduledToRef, y, _hoverLink = 2) : y += Theme.Dpi(24)
            End If
            If d.Status = AppointmentStatus.Cancelled AndAlso Not String.IsNullOrWhiteSpace(d.CancelReason) Then
                KeyValue(g, Glyphs.Info, "Reason", d.CancelReason, y) : y += Theme.Dpi(24)
            End If
            If Not String.IsNullOrWhiteSpace(d.Notes) Then
                Dim nh = NotesHeight()
                Dim box As New RectangleF(Pad, y, InnerWidth, nh)
                Gfx.FillRounded(g, Theme.Snow, box, Theme.DpiF(Theme.RadiusSmall))
                Gfx.DrawRounded(g, Theme.Mist, box, Theme.DpiF(Theme.RadiusSmall))
                Gfx.Glyph(g, ChrW(&HE70F), 9.0F, Theme.Slate, New Rectangle(Pad + Theme.Dpi(12), y + Theme.Dpi(11), Theme.Dpi(16), Theme.Dpi(18)))
                Using clip As New Region(Rectangle.Round(box))
                    g.Clip = clip
                    Gfx.Paragraph(g, d.Notes.Trim(), Theme.Small, Theme.Charcoal, New Rectangle(Pad + Theme.Dpi(36), y + Theme.Dpi(11), InnerWidth - Theme.Dpi(48), nh - Theme.Dpi(18)))
                    g.ResetClip()
                End Using
            End If

            ' History under the buttons.
            y = HistoryTop
            Gfx.Text(g, "HISTORY", Theme.Caption, Theme.Slate, New Rectangle(Pad, y, InnerWidth, Theme.Dpi(18)))
            y += Theme.Dpi(24)
            Dim rowH = Theme.Dpi(40)
            Dim shown = 0
            For Each entry In d.Log.AsEnumerable().Reverse()
                If y + rowH > Math.Max(ClientSize.Height, AutoScrollMinSize.Height) - Theme.Dpi(16) Then Exit For
                Dim dot = Theme.Dpi(8)
                Using b As New SolidBrush(If(shown = 0, Theme.Ink, Theme.Silver))
                    g.FillEllipse(b, Pad, y + Theme.Dpi(6), dot, dot)
                End Using
                Dim what = If(entry.FromStatus.HasValue, StatusCodes.Display(entry.ToStatus), "Booked")
                If Not String.IsNullOrWhiteSpace(entry.Remark) AndAlso entry.FromStatus.HasValue Then what &= " · " & entry.Remark
                Gfx.Text(g, what, Theme.Label, Theme.Ink, New Rectangle(Pad + Theme.Dpi(18), y, InnerWidth - Theme.Dpi(18), Theme.Dpi(20)))
                Gfx.Text(g, $"{entry.ChangedAt.ToString("MMM d, h:mm tt", _en)} · {entry.ChangedByName}", Theme.Hint, Theme.Slate,
                         New Rectangle(Pad + Theme.Dpi(18), y + Theme.Dpi(18), InnerWidth - Theme.Dpi(18), Theme.Dpi(18)))
                y += rowH
                shown += 1
            Next
            If shown = 0 AndAlso d.Log.Count > 0 Then
                Dim last = d.Log.Last()
                Gfx.Text(g, $"{d.Log.Count} change{If(d.Log.Count = 1, "", "s")}, last {last.ChangedAt.ToString("MMM d, h:mm tt", _en)} by {last.ChangedByName}",
                         Theme.Hint, Theme.Slate, New Rectangle(Pad, y, InnerWidth, Theme.Dpi(18)))
            ElseIf shown < d.Log.Count Then
                Gfx.Text(g, $"+{d.Log.Count - shown} earlier", Theme.Hint, Theme.Slate, New Rectangle(Pad + Theme.Dpi(18), y, InnerWidth, Theme.Dpi(18)))
            End If
        End Sub

        Private Sub KeyValue(g As Graphics, glyph As String, key As String, value As String, y As Integer)
            Gfx.Glyph(g, glyph, 9.0F, Theme.Slate, New Rectangle(Pad, y, Theme.Dpi(16), Theme.Dpi(22)))
            Gfx.Text(g, key, Theme.Small, Theme.Slate, New Rectangle(Pad + Theme.Dpi(24), y, Theme.Dpi(96), Theme.Dpi(22)))
            Gfx.Text(g, value, Theme.Label, Theme.Ink, New Rectangle(Pad + Theme.Dpi(122), y, InnerWidth - Theme.Dpi(122), Theme.Dpi(22)))
        End Sub

        Private Function LinkRow(g As Graphics, glyph As String, text As String, y As Integer, hover As Boolean) As Rectangle
            Gfx.Glyph(g, glyph, 9.0F, Theme.Ink, New Rectangle(Pad, y, Theme.Dpi(16), Theme.Dpi(22)))
            Dim w = Gfx.MeasureLine(text, Theme.Label).Width
            Dim r As New Rectangle(Pad + Theme.Dpi(24), y, w, Theme.Dpi(22))
            Gfx.Text(g, text, Theme.Label, Theme.Ink, r)
            Using p As New Pen(If(hover, Theme.Ink, Theme.Silver), 1)
                g.DrawLine(p, r.Left, r.Bottom - 2, r.Right, r.Bottom - 2)
            End Using
            Return r
        End Function

    End Class

End Namespace
