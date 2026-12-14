Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Views

    ' ======================================================================== Daily slots (v1.6; per date only since v1.9)
    ''' <summary>
    ''' The Owner sets how many sessions a date takes, one date at a time. The calendar then shows "5 slots" on that
    ''' date, counting down with each booking until "Full" (the same ScheduleRules.Check runs in the calendar and in
    ''' the save). Dates without set slots show no number and stay bookable within the opening hours.
    ''' </summary>
    Public NotInheritable Class DailyLimitsPage
        Inherits SettingsPage

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")

        Private ReadOnly ntcReadOnly As New LsNotice()
        Private ReadOnly crdDates As New LsCard With {.HasShadow = False, .Heading = "Slots per date"}
        Private ReadOnly lblDatesHint As LsText = LsText.Para(
            "Set how many sessions a date can take. The calendar shows that number on the date, and it goes down with each booking. Dates you don't set show no number and can still be booked during opening hours.", Theme.Hint)
        Private ReadOnly chkPast As New LsCheck With {.Text = "Show past"}
        Private ReadOnly pnlDates As New Panel With {.BackColor = Theme.White, .AutoScroll = True}
        Private ReadOnly dtpLimit As New LsDatePicker With {.LabelText = "Date"}
        Private ReadOnly txtMax As New LsInput With {.LabelText = "Slots", .MaxLength = 2, .Required = True}
        Private ReadOnly txtNote As New LsInput With {.LabelText = "Note (optional)", .MaxLength = 120, .Placeholder = "e.g. Half day"}
        Private ReadOnly btnSet As New LsButton With {.Text = "Set", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Add}
        Private _limits As New List(Of DayLimit)

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            crdDates.Controls.AddRange(New Control() {lblDatesHint, chkPast, pnlDates, dtpLimit, txtMax, txtNote, btnSet})
            Controls.AddRange(New Control() {ntcReadOnly, crdDates})
            AddHandler txtMax.InnerBox.KeyPress, AddressOf DigitsOnly
            AddHandler pnlDates.Paint, AddressOf PaintDates
            AddHandler pnlDates.MouseClick, AddressOf DatesClicked
            AddHandler pnlDates.MouseMove, Sub(s, e) pnlDates.Cursor = If(CanEdit AndAlso RemoveHit(e.Location) >= 0, Cursors.Hand, Cursors.Default)
            AddHandler chkPast.CheckedChanged, Sub(s, e) LoadDates()
            AddHandler btnSet.Click, Sub(s, e) SetDate()
            dtpLimit.MinDate = Clock.Today
            dtpLimit.Value = Clock.Today.AddDays(1)

            If Not CanEdit Then
                ntcReadOnly.ShowMessage(LsNoticeKind.Info, "View only", "Only the Owner can set the slots of a date.")
                dtpLimit.Visible = False
                txtMax.Visible = False
                txtNote.Visible = False
                btnSet.Visible = False
            End If
        End Sub

        Private Shared Sub DigitsOnly(sender As Object, e As KeyPressEventArgs)
            If Not Char.IsControl(e.KeyChar) AndAlso Not Char.IsDigit(e.KeyChar) Then e.Handled = True
        End Sub

        Public Overrides Sub LoadData()
            LoadDates()
            PerformLayout()
        End Sub

        Private Sub LoadDates()
            If Not TryRun(Sub() _limits = Svc.StudioSettings.ListDayLimits(chkPast.Checked), "The slots couldn't load.") Then Return
            pnlDates.AutoScrollMinSize = New Size(0, Math.Max(1, _limits.Count) * RowH)
            pnlDates.Invalidate()
        End Sub

        Private ReadOnly Property RowH As Integer
            Get
                Return Theme.Dpi(40)
            End Get
        End Property

        Protected Overrides Sub ArrangeContent()
            ' The base constructor triggers layout before this class's fields exist.
            If btnSet Is Nothing OrElse _limits Is Nothing Then Return
            Dim total = ContentWidth
            Dim pad = Theme.Dpi(Theme.Pad)
            Dim y0 = 0
            If ntcReadOnly.Visible Then
                ntcReadOnly.Bounds = New Rectangle(0, 0, Math.Min(Theme.Dpi(760), total), ntcReadOnly.Height)
                y0 = ntcReadOnly.Height + Theme.Dpi(14)
            End If

            Dim cw = Math.Min(Theme.Dpi(760), total)
            Dim inner = cw - pad * 2
            chkPast.Bounds = New Rectangle(cw - pad - Theme.Dpi(110), Theme.Dpi(18), Theme.Dpi(110), Theme.Dpi(26))
            Dim ay = crdDates.ContentTop
            lblDatesHint.Width = inner
            lblDatesHint.Location = New Point(pad, ay) : ay += lblDatesHint.Height + Theme.Dpi(10)
            pnlDates.Bounds = New Rectangle(pad, ay, inner, Theme.Dpi(240))
            ay = pnlDates.Bottom + Theme.Dpi(14)
            If btnSet.Visible Then
                btnSet.Width = btnSet.PreferredWidth() - Theme.Dpi(30)
                Dim dw = Theme.Dpi(170), mw = Theme.Dpi(120), g = Theme.Dpi(10)
                If inner >= Theme.Dpi(540) Then
                    ' One row: date · slots · note · Set.
                    dtpLimit.Bounds = New Rectangle(pad, ay, dw, dtpLimit.PreferredFieldHeight())
                    txtMax.Bounds = New Rectangle(pad + dw + g, ay, mw, txtMax.Height)
                    txtNote.Bounds = New Rectangle(txtMax.Right + g, ay, inner - dw - mw - btnSet.Width - g * 3, txtNote.Height)
                    btnSet.Bounds = New Rectangle(pad + inner - btnSet.Width, ay + Theme.Dpi(Theme.FieldLabelHeight), btnSet.Width, Theme.Dpi(Theme.InputHeight))
                    ay += txtNote.Height + Theme.Dpi(8)
                Else
                    ' Narrow card: date · slots · Set on one row, the note under them.
                    dtpLimit.Bounds = New Rectangle(pad, ay, inner - mw - btnSet.Width - g * 2, dtpLimit.PreferredFieldHeight())
                    txtMax.Bounds = New Rectangle(dtpLimit.Right + g, ay, mw, txtMax.Height)
                    btnSet.Bounds = New Rectangle(pad + inner - btnSet.Width, ay + Theme.Dpi(Theme.FieldLabelHeight), btnSet.Width, Theme.Dpi(Theme.InputHeight))
                    ay += txtMax.Height
                    txtNote.Bounds = New Rectangle(pad, ay, inner, txtNote.Height)
                    ay += txtNote.Height + Theme.Dpi(8)
                End If
            End If
            crdDates.Bounds = New Rectangle(0, y0, cw, ay + Theme.Dpi(8))
        End Sub

        Private Function RemoveHit(p As Point) As Integer
            Dim y = p.Y - pnlDates.AutoScrollPosition.Y
            Dim i = y \ RowH
            If i < 0 OrElse i >= _limits.Count Then Return -1
            If p.X < pnlDates.ClientSize.Width - Theme.Dpi(44) Then Return -1
            Return i
        End Function

        Private Sub PaintDates(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.TranslateTransform(pnlDates.AutoScrollPosition.X, pnlDates.AutoScrollPosition.Y)
            Dim w = pnlDates.ClientSize.Width
            If _limits.Count = 0 Then
                Gfx.Text(g, "No dates set. The calendar shows no slot numbers.", Theme.Small, Theme.Slate,
                         New Rectangle(0, 0, w, RowH), TextFormatFlags.Left Or TextFormatFlags.VerticalCenter)
                Return
            End If
            Dim today = Clock.Today
            Dim maxX = Theme.Dpi(156), noteX = Theme.Dpi(156 + 130)
            For i = 0 To _limits.Count - 1
                Dim l = _limits(i)
                Dim y = i * RowH
                Dim past = l.Date < today
                Gfx.Text(g, l.Date.ToString("ddd, MMM d, yyyy", _en), Theme.Label, If(past, Theme.Silver, Theme.Ink), New Rectangle(0, y, maxX, RowH))
                Gfx.Text(g, If(l.MaxSessions = 1, "1 slot", $"{l.MaxSessions} slots"), Theme.Body, If(past, Theme.Silver, Theme.Ink), New Rectangle(maxX, y, noteX - maxX, RowH))
                Gfx.Text(g, If(l.Note, "—"), Theme.Small, If(past, Theme.Silver, Theme.Charcoal), New Rectangle(noteX, y, Math.Max(0, w - noteX - Theme.Dpi(48)), RowH))
                If CanEdit Then Gfx.Glyph(g, Glyphs.Cancel, 8.0F, Theme.Charcoal, New Rectangle(w - Theme.Dpi(40), y, Theme.Dpi(36), RowH))
                Using p As New Pen(Theme.Mist, 1)
                    g.DrawLine(p, 0, y + RowH - 1, w, y + RowH - 1)
                End Using
            Next
        End Sub

        Private Sub DatesClicked(sender As Object, e As MouseEventArgs)
            If Not CanEdit Then Return
            Dim i = RemoveHit(e.Location)
            If i < 0 Then Return
            Dim l = _limits(i)
            If Not LsDialog.Confirm(FindForm(), $"Remove the slots on {l.Date.ToString("MMM d, yyyy", _en)}?", "The calendar stops showing a number on that date. It can still be booked during opening hours.", "Remove slots", "Keep them") Then Return
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.StudioSettings.RemoveDayLimit(User, l.Date), "The slots weren't removed.") Then Return
            If Report(r) Then
                LoadDates()
                Svc.NotifyScheduleChanged(Me)
            End If
        End Sub

        Private Sub SetDate()
            Dim n As Integer
            If Not Integer.TryParse(txtMax.Text.Trim(), NumberStyles.None, _en, n) Then
                txtMax.SetError("Enter a number.")
                Return
            End If
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.StudioSettings.SetDayLimit(User, dtpLimit.Value, n, txtNote.Text), "The slots weren't saved.") Then Return
            If Not r.Ok Then
                Select Case r.Field
                    Case "max" : txtMax.SetError(r.Message)
                    Case "note" : txtNote.SetError(r.Message)
                    Case Else : dtpLimit.SetError(r.Message)
                End Select
                Return
            End If
            Toast(r.Message)
            Svc.NotifyScheduleChanged(Me)
            txtNote.Text = String.Empty
            txtMax.Text = String.Empty
            dtpLimit.Value = dtpLimit.Value.AddDays(1)
            LoadDates()
        End Sub

    End Class

End Namespace
