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

    ' ======================================================================== Daily limits (v1.6)
    ''' <summary>
    ''' How many sessions the studio takes in a day: one limit for every day, and limits for single dates that
    ''' override it. A day at its limit shows "Full (limit)" on the availability calendar and refuses new bookings
    ''' (the same ScheduleRules.Check runs in the calendar and in the save).
    ''' </summary>
    Public NotInheritable Class DailyLimitsPage
        Inherits SettingsPage

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")

        Private ReadOnly crdEveryDay As New LsCard With {.HasShadow = False, .Heading = "Every day"}
        Private ReadOnly ntcReadOnly As New LsNotice()
        Private ReadOnly lblEveryHint As LsText = LsText.Para(
            "The most sessions the studio takes on any open day. Pending, Confirmed and Checked-in sessions count; cancelled ones don't. Leave it blank for no limit: then the opening hours decide how many fit.", Theme.Hint)
        Private ReadOnly txtEveryDay As New LsInput With {.LabelText = "Most sessions a day", .MaxLength = 2, .Placeholder = "No limit"}
        Private ReadOnly btnSaveEvery As New LsButton With {.Text = "Save limit", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Check}

        Private ReadOnly crdDates As New LsCard With {.HasShadow = False, .Heading = "Single dates"}
        Private ReadOnly lblDatesHint As LsText = LsText.Para("A date's own limit replaces the every-day limit on that date, higher or lower.", Theme.Hint)
        Private ReadOnly chkPast As New LsCheck With {.Text = "Show past"}
        Private ReadOnly pnlDates As New Panel With {.BackColor = Theme.White, .AutoScroll = True}
        Private ReadOnly dtpLimit As New LsDatePicker With {.LabelText = "Date"}
        Private ReadOnly txtMax As New LsInput With {.LabelText = "Most sessions", .MaxLength = 2, .Required = True}
        Private ReadOnly txtNote As New LsInput With {.LabelText = "Note (optional)", .MaxLength = 120, .Placeholder = "e.g. Half day"}
        Private ReadOnly btnSet As New LsButton With {.Text = "Set", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Add}
        Private _limits As New List(Of DayLimit)

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            crdEveryDay.Controls.AddRange(New Control() {lblEveryHint, txtEveryDay, btnSaveEvery})
            crdDates.Controls.AddRange(New Control() {lblDatesHint, chkPast, pnlDates, dtpLimit, txtMax, txtNote, btnSet})
            Controls.AddRange(New Control() {ntcReadOnly, crdEveryDay, crdDates})
            For Each i In {txtEveryDay, txtMax}
                AddHandler i.InnerBox.KeyPress, AddressOf DigitsOnly
            Next
            AddHandler pnlDates.Paint, AddressOf PaintDates
            AddHandler pnlDates.MouseClick, AddressOf DatesClicked
            AddHandler pnlDates.MouseMove, Sub(s, e) pnlDates.Cursor = If(CanEdit AndAlso RemoveHit(e.Location) >= 0, Cursors.Hand, Cursors.Default)
            AddHandler chkPast.CheckedChanged, Sub(s, e) LoadDates()
            AddHandler btnSaveEvery.Click, Sub(s, e) SaveEveryDay()
            AddHandler btnSet.Click, Sub(s, e) SetDate()
            dtpLimit.MinDate = Clock.Today
            dtpLimit.Value = Clock.Today.AddDays(1)

            If Not CanEdit Then
                ntcReadOnly.ShowMessage(LsNoticeKind.Info, "View only", "Only the Owner can change the daily limits.")
                txtEveryDay.ReadOnly = True
                btnSaveEvery.Visible = False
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
            Dim p As StudioProfile = Nothing
            If Not TryRun(Sub() p = Svc.StudioSettings.GetProfile(), "The daily limit couldn't load.") Then Return
            txtEveryDay.Text = If(p Is Nothing OrElse Not p.MaxSessionsPerDay.HasValue, String.Empty, p.MaxSessionsPerDay.Value.ToString(_en))
            LoadDates()
            PerformLayout()
        End Sub

        Private Sub LoadDates()
            If Not TryRun(Sub() _limits = Svc.StudioSettings.ListDayLimits(chkPast.Checked), "The date limits couldn't load.") Then Return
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
            If crdEveryDay Is Nothing Then Return
            Dim gap = Theme.Dpi(18)
            Dim total = ContentWidth
            Dim twoCols = total >= Theme.Dpi(880)
            Dim pad = Theme.Dpi(Theme.Pad)
            Dim y0 = 0
            If ntcReadOnly.Visible Then
                ntcReadOnly.Bounds = New Rectangle(0, 0, Math.Min(Theme.Dpi(760), total), ntcReadOnly.Height)
                y0 = ntcReadOnly.Height + Theme.Dpi(14)
            End If

            ' Every-day card.
            Dim ew = If(twoCols, Math.Min(Theme.Dpi(420), (total - gap) * 2 \ 5), Math.Min(Theme.Dpi(640), total))
            Dim inner = ew - pad * 2
            Dim y = crdEveryDay.ContentTop
            lblEveryHint.Width = inner
            lblEveryHint.Location = New Point(pad, y) : y += lblEveryHint.Height + Theme.Dpi(12)
            Dim saveW = If(btnSaveEvery.Visible, btnSaveEvery.PreferredWidth(), 0)
            Dim fieldW = Math.Min(Theme.Dpi(200), inner - saveW - Theme.Dpi(12))
            txtEveryDay.Bounds = New Rectangle(pad, y, If(btnSaveEvery.Visible, fieldW, inner), txtEveryDay.Height)
            If btnSaveEvery.Visible Then
                btnSaveEvery.Bounds = New Rectangle(pad + inner - saveW, y + Theme.Dpi(Theme.FieldLabelHeight), saveW, Theme.Dpi(Theme.InputHeight))
            End If
            y += txtEveryDay.Height + Theme.Dpi(8)
            crdEveryDay.Bounds = New Rectangle(0, y0, ew, y)

            ' Single dates card: beside the every-day card on wide screens, below it otherwise.
            Dim cx = If(twoCols, ew + gap, 0)
            Dim cyTop = If(twoCols, y0, crdEveryDay.Bottom + gap)
            Dim cw = If(twoCols, Math.Min(Theme.Dpi(620), total - ew - gap), ew)
            inner = cw - pad * 2
            chkPast.Bounds = New Rectangle(cw - pad - Theme.Dpi(110), Theme.Dpi(18), Theme.Dpi(110), Theme.Dpi(26))
            Dim ay = crdDates.ContentTop
            lblDatesHint.Width = inner
            lblDatesHint.Location = New Point(pad, ay) : ay += lblDatesHint.Height + Theme.Dpi(10)
            pnlDates.Bounds = New Rectangle(pad, ay, inner, Theme.Dpi(200))
            ay = pnlDates.Bottom + Theme.Dpi(14)
            If btnSet.Visible Then
                btnSet.Width = btnSet.PreferredWidth() - Theme.Dpi(30)
                Dim dw = Theme.Dpi(170), mw = Theme.Dpi(120), g = Theme.Dpi(10)
                If inner >= Theme.Dpi(540) Then
                    ' One row: date · most · note · Set.
                    dtpLimit.Bounds = New Rectangle(pad, ay, dw, dtpLimit.PreferredFieldHeight())
                    txtMax.Bounds = New Rectangle(pad + dw + g, ay, mw, txtMax.Height)
                    txtNote.Bounds = New Rectangle(txtMax.Right + g, ay, inner - dw - mw - btnSet.Width - g * 3, txtNote.Height)
                    btnSet.Bounds = New Rectangle(pad + inner - btnSet.Width, ay + Theme.Dpi(Theme.FieldLabelHeight), btnSet.Width, Theme.Dpi(Theme.InputHeight))
                    ay += txtNote.Height + Theme.Dpi(8)
                Else
                    ' Narrow card: date · most · Set on one row, the note under them.
                    dtpLimit.Bounds = New Rectangle(pad, ay, inner - mw - btnSet.Width - g * 2, dtpLimit.PreferredFieldHeight())
                    txtMax.Bounds = New Rectangle(dtpLimit.Right + g, ay, mw, txtMax.Height)
                    btnSet.Bounds = New Rectangle(pad + inner - btnSet.Width, ay + Theme.Dpi(Theme.FieldLabelHeight), btnSet.Width, Theme.Dpi(Theme.InputHeight))
                    ay += txtMax.Height
                    txtNote.Bounds = New Rectangle(pad, ay, inner, txtNote.Height)
                    ay += txtNote.Height + Theme.Dpi(8)
                End If
            End If
            crdDates.Bounds = New Rectangle(cx, cyTop, cw, ay + Theme.Dpi(8))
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
                Gfx.Text(g, If(chkPast.Checked, "No date limits.", "No upcoming date limits. Every day uses the limit on the left."), Theme.Small, Theme.Slate,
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
                Gfx.Text(g, $"at most {l.MaxSessions}", Theme.Body, If(past, Theme.Silver, Theme.Ink), New Rectangle(maxX, y, noteX - maxX, RowH))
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
            If Not LsDialog.Confirm(FindForm(), $"Remove the limit on {l.Date.ToString("MMM d, yyyy", _en)}?", "That date goes back to the every-day limit.", "Remove limit", "Keep it") Then Return
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.StudioSettings.RemoveDayLimit(User, l.Date), "The date limit wasn't removed.") Then Return
            If Report(r) Then
                LoadDates()
                Svc.NotifyScheduleChanged(Me)
            End If
        End Sub

        Private Sub SaveEveryDay()
            Dim text = txtEveryDay.Text.Trim()
            Dim max As Integer? = Nothing
            If text.Length > 0 Then
                Dim n As Integer
                If Not Integer.TryParse(text, NumberStyles.None, _en, n) Then
                    txtEveryDay.SetError("Enter a whole number, or leave it blank.")
                    Return
                End If
                max = n
            End If
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.StudioSettings.SaveMaxSessionsPerDay(User, max), "The daily limit wasn't saved.") Then Return
            If Not r.Ok Then
                If r.Field = "max" Then txtEveryDay.SetError(r.Message) Else Report(r)
                Return
            End If
            Toast(r.Message)
            Svc.NotifyScheduleChanged(Me)
        End Sub

        Private Sub SetDate()
            Dim n As Integer
            If Not Integer.TryParse(txtMax.Text.Trim(), NumberStyles.None, _en, n) Then
                txtMax.SetError("Enter how many sessions.")
                Return
            End If
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.StudioSettings.SetDayLimit(User, dtpLimit.Value, n, txtNote.Text), "The date limit wasn't saved.") Then Return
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
