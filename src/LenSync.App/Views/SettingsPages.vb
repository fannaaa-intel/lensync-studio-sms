Option Strict On
Option Explicit On
Option Infer On

Imports System.Drawing.Drawing2D
Imports System.Drawing.Imaging
Imports System.Globalization
Imports System.IO
Imports LenSync.App.Drawers
Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Views

    ' ======================================================================== Studio profile
    ''' <summary>Studio name, contact, reference prefix, slot step, buffer, idle lock and logo.</summary>
    Public NotInheritable Class StudioProfilePage
        Inherits SettingsPage

        Private ReadOnly crdProfile As New LsCard With {.HasShadow = False, .Heading = "Studio profile"}
        Private ReadOnly ntcReadOnly As New LsNotice()
        Private ReadOnly txtName As New LsInput With {.LabelText = "Studio name", .Required = True, .MaxLength = 120}
        Private ReadOnly txtAddress As New LsInput With {.LabelText = "Address", .MaxLength = 200}
        Private ReadOnly txtContact As New LsInput With {.LabelText = "Contact number", .MaxLength = 20}
        Private ReadOnly txtEmail As New LsInput With {.LabelText = "Email", .MaxLength = 120}
        Private ReadOnly txtPrefix As New LsInput With {.LabelText = "Reference prefix", .Required = True, .MaxLength = 4}
        Private ReadOnly cboStep As New LsSelect With {.LabelText = "Time list step"}
        Private ReadOnly cboBuffer As New LsSelect With {.LabelText = "Buffer between sessions"}
        Private ReadOnly cboIdle As New LsSelect With {.LabelText = "Lock after idle"}
        Private ReadOnly btnSave As New LsButton With {.Text = "Save profile", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Check}

        Private ReadOnly crdLogo As New LsCard With {.HasShadow = False, .Heading = "Logo"}
        Private ReadOnly btnChoose As New LsButton With {.Text = "Choose image…", .Kind = LsButtonKind.Secondary}
        Private ReadOnly btnRemove As New LsButton With {.Text = "Remove", .Kind = LsButtonKind.Ghost}
        Private _logo As Image

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            For Each v In StudioService.SlotSteps
                cboStep.Items.Add(New LsSelectItem($"Every {v} minutes", v))
            Next
            For Each v In StudioService.BufferChoices
                cboBuffer.Items.Add(New LsSelectItem(If(v = 0, "No buffer", $"{v} minutes"), v))
            Next
            For Each v In StudioService.IdleLockChoices
                cboIdle.Items.Add(New LsSelectItem($"{v} minutes", v))
            Next
            For Each s In {cboStep, cboBuffer, cboIdle}
                s.Height = txtName.Height - Theme.Dpi(Theme.FieldErrorHeight)
            Next
            txtPrefix.InnerBox.CharacterCasing = CharacterCasing.Upper
            AddHandler txtPrefix.ValueChanged, Sub(s, e) txtPrefix.HintText = "Codes look like " & If(txtPrefix.Text.Trim().Length = 0, "LS", txtPrefix.Text.Trim()) & "-" & Clock.Now.ToString("yyMM") & "-0042"

            crdProfile.Controls.AddRange(New Control() {txtName, txtAddress, txtContact, txtEmail, txtPrefix, cboStep, cboBuffer, cboIdle, btnSave})
            crdLogo.Controls.AddRange(New Control() {btnChoose, btnRemove})
            Controls.AddRange(New Control() {ntcReadOnly, crdProfile, crdLogo})
            AddHandler crdLogo.Paint, AddressOf PaintLogo
            AddHandler btnSave.Click, Sub(s, e) SaveProfile()
            AddHandler btnChoose.Click, Sub(s, e) ChooseLogo()
            AddHandler btnRemove.Click, Sub(s, e) RemoveLogo()

            If Not CanEdit Then
                ntcReadOnly.ShowMessage(LsNoticeKind.Info, "View only", "Only the Owner can change studio settings.")
                For Each i In {txtName, txtAddress, txtContact, txtEmail, txtPrefix}
                    i.ReadOnly = True
                Next
                For Each s In {cboStep, cboBuffer, cboIdle}
                    s.Enabled = False
                Next
                btnSave.Visible = False
                btnChoose.Visible = False
                btnRemove.Visible = False
            End If
        End Sub

        Public Overrides ReadOnly Property HelpTitle As String
            Get
                Return "Studio profile"
            End Get
        End Property

        Public Overrides ReadOnly Property HelpText As String()
            Get
                Return {
                    "The studio name and contact details appear in the header, on the appointment slip and in every copied message.",
                    "The reference prefix starts every booking code, like LS-" & Clock.Now.ToString("yyMM") & "-0042.",
                    "The buffer is free time kept after each session for changing backdrops. The availability calendar and the overlap check both use it.",
                    "The logo is shrunk to fit 256 × 256 pixels and saved in the database."}
            End Get
        End Property

        Public Overrides Sub LoadData()
            Dim p As StudioProfile = Nothing
            Dim logo As Byte() = Nothing
            If Not TryRun(Sub()
                              p = Svc.StudioSettings.GetProfile()
                              logo = Svc.StudioSettings.GetLogo()
                          End Sub, "The studio profile couldn't load.") Then Return
            If p Is Nothing Then Return
            txtName.Text = p.StudioName
            txtAddress.Text = p.Address
            txtContact.Text = p.ContactNo
            txtEmail.Text = p.Email
            txtPrefix.Text = p.RefPrefix
            cboStep.SelectValue(p.SlotStepMin)
            cboBuffer.SelectValue(p.BufferMin)
            cboIdle.SelectValue(p.IdleLockMin)
            If cboStep.SelectedIndex < 0 Then cboStep.SelectValue(5)
            If cboBuffer.SelectedIndex < 0 Then cboBuffer.SelectValue(5)
            If cboIdle.SelectedIndex < 0 Then cboIdle.SelectValue(15)
            SetLogo(logo)
        End Sub

        Private Sub SetLogo(bytes As Byte())
            If _logo IsNot Nothing Then _logo.Dispose()
            _logo = Nothing
            If bytes IsNot Nothing AndAlso bytes.Length > 0 Then
                Try
                    Using ms As New MemoryStream(bytes)
                        Using img = Image.FromStream(ms)
                            _logo = New Bitmap(img)
                        End Using
                    End Using
                Catch ex As Exception
                    AppLog.Error("The saved logo couldn't be read.", ex)
                End Try
            End If
            btnRemove.Enabled = _logo IsNot Nothing
            crdLogo.Invalidate()
        End Sub

        Protected Overrides Sub ArrangeContent()
            ' The base constructor triggers layout before this class's fields exist.
            If crdProfile Is Nothing Then Return
            Dim total = ContentWidth
            Dim cardGap = Theme.Dpi(18)
            ' Logo card sits beside the profile on wide screens, below it otherwise.
            Dim side = total >= Theme.Dpi(860)
            Dim w = If(side, Math.Min(Theme.Dpi(760), total - Theme.Dpi(300) - cardGap), Math.Min(Theme.Dpi(760), total))
            Dim y = 0
            If ntcReadOnly.Visible Then
                ntcReadOnly.Bounds = New Rectangle(0, 0, w, ntcReadOnly.Height)
                y = ntcReadOnly.Height + Theme.Dpi(14)
            End If
            Dim pad = Theme.Dpi(Theme.Pad)
            Dim inner = w - pad * 2
            Dim gap = Theme.Dpi(16)
            Dim half = (inner - gap) \ 2
            Dim cy = crdProfile.ContentTop
            txtName.Bounds = New Rectangle(pad, cy, half, txtName.Height)
            txtAddress.Bounds = New Rectangle(pad + half + gap, cy, inner - half - gap, txtAddress.Height) : cy += txtName.Height + Theme.Dpi(2)
            txtContact.Bounds = New Rectangle(pad, cy, half, txtContact.Height)
            txtEmail.Bounds = New Rectangle(pad + half + gap, cy, inner - half - gap, txtEmail.Height) : cy += txtContact.Height + Theme.Dpi(2)
            txtPrefix.Bounds = New Rectangle(pad, cy, half, txtPrefix.Height)
            cboStep.Bounds = New Rectangle(pad + half + gap, cy, inner - half - gap, cboStep.Height) : cy += txtPrefix.Height + Theme.Dpi(2)
            cboBuffer.Bounds = New Rectangle(pad, cy, half, cboBuffer.Height)
            cboIdle.Bounds = New Rectangle(pad + half + gap, cy, inner - half - gap, cboIdle.Height) : cy += cboBuffer.Height + Theme.Dpi(24)
            If btnSave.Visible Then
                btnSave.Width = btnSave.PreferredWidth()
                btnSave.Location = New Point(w - pad - btnSave.Width, cy)
                cy += btnSave.Height + pad
            End If
            crdProfile.Bounds = New Rectangle(0, y, w, cy)
            Dim logoTop = If(side, y, y + cy + cardGap)
            Dim logoLeft = If(side, w + cardGap, 0)
            Dim logoW = If(side, Math.Min(Theme.Dpi(360), total - w - cardGap), w)
            ' Narrow logo card: preview on top, buttons under it. Wide: buttons beside the preview.
            Dim stacked = logoW < Theme.Dpi(420)
            Dim preview = Theme.Dpi(112)
            btnChoose.Width = btnChoose.PreferredWidth()
            btnRemove.Width = btnRemove.PreferredWidth() - Theme.Dpi(20)
            Dim lh As Integer
            If stacked Then
                btnChoose.Location = New Point(pad, crdLogo.ContentTop + preview + Theme.Dpi(44))
                lh = btnChoose.Bottom + pad
            Else
                btnChoose.Location = New Point(pad + preview + Theme.Dpi(24), crdLogo.ContentTop + Theme.Dpi(44))
                lh = crdLogo.ContentTop + preview + pad
            End If
            btnRemove.Location = New Point(btnChoose.Right + Theme.Dpi(8), btnChoose.Top)
            _logoHintBelow = stacked
            crdLogo.Bounds = New Rectangle(logoLeft, logoTop, logoW, lh)
        End Sub

        Private _logoHintBelow As Boolean

        Private Sub PaintLogo(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim pad = Theme.Dpi(Theme.Pad)
            Dim box As New Rectangle(pad, crdLogo.ContentTop, Theme.Dpi(112), Theme.Dpi(112))
            If _logo Is Nothing Then
                Using hb = Gfx.Hatch(Theme.Mist, Theme.White)
                    g.FillRectangle(hb, box)
                End Using
                Gfx.Text(g, "No logo", Theme.Hint, Theme.Slate, box, TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter)
            Else
                Dim scale = Math.Min(box.Width / CDbl(_logo.Width), box.Height / CDbl(_logo.Height))
                Dim w = CInt(_logo.Width * scale), h = CInt(_logo.Height * scale)
                g.InterpolationMode = InterpolationMode.HighQualityBicubic
                g.DrawImage(_logo, box.X + (box.Width - w) \ 2, box.Y + (box.Height - h) \ 2, w, h)
            End If
            Using p As New Pen(Theme.Mist, 1)
                g.DrawRectangle(p, box)
            End Using
            Dim hint = If(CanEdit, "PNG or JPG. It's shrunk to 256 × 256 and saved at once.", "Shown on the appointment slip and reports.")
            Dim hr = If(_logoHintBelow,
                        New Rectangle(pad, box.Bottom + Theme.Dpi(8), crdLogo.Width - pad * 2, Theme.Dpi(32)),
                        New Rectangle(box.Right + Theme.Dpi(24), box.Top + Theme.Dpi(4), crdLogo.Width - box.Right - Theme.Dpi(24) - pad, Theme.Dpi(36)))
            Gfx.Paragraph(g, hint, Theme.Hint, Theme.Slate, hr)
        End Sub

        Private Sub SaveProfile()
            Dim p As New StudioProfile With {
                .StudioName = txtName.Text, .Address = txtAddress.Text, .ContactNo = txtContact.Text, .Email = txtEmail.Text,
                .RefPrefix = txtPrefix.Text.Trim().ToUpperInvariant(),
                .SlotStepMin = CInt(If(cboStep.SelectedValue, 5)), .BufferMin = CInt(If(cboBuffer.SelectedValue, 5)), .IdleLockMin = CInt(If(cboIdle.SelectedValue, 15))}
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.StudioSettings.SaveProfile(User, p), "The studio profile wasn't saved.") Then Return
            If Not r.Ok Then
                Dim target As LsInput = Nothing
                Select Case r.Field
                    Case "studioName" : target = txtName
                    Case "address" : target = txtAddress
                    Case "contactNo" : target = txtContact
                    Case "email" : target = txtEmail
                    Case "refPrefix" : target = txtPrefix
                End Select
                If target IsNot Nothing Then
                    target.SetError(r.Message)
                    target.Focus()
                Else
                    Report(r)
                End If
                Return
            End If
            Toast(r.Message)
            Svc.NotifyScheduleChanged(Me)   ' slot step and buffer change the free times
        End Sub

        Private Sub ChooseLogo()
            Using dlg As New OpenFileDialog With {.Title = "Choose the studio logo", .Filter = "Images (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg", .Multiselect = False}
                If dlg.ShowDialog(FindForm()) <> DialogResult.OK Then Return
                Dim png As Byte()
                Try
                    png = ShrinkToPng(dlg.FileName, 256)
                Catch ex As Exception
                    AppLog.Error("Logo image couldn't be read.", ex)
                    LsDialog.Warning(FindForm(), "That image couldn't be opened.", "Choose a PNG or JPG file.")
                    Return
                End Try
                Dim r As Result = Nothing
                If Not TryRun(Sub() r = Svc.StudioSettings.SaveLogo(User, png), "The logo wasn't saved.") Then Return
                If Report(r) Then SetLogo(png)
            End Using
        End Sub

        Private Sub RemoveLogo()
            If Not LsDialog.Confirm(FindForm(), "Remove the logo?", "The slip and reports will show the studio name only.", "Remove", "Keep it") Then Return
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.StudioSettings.SaveLogo(User, Nothing), "The logo wasn't removed.") Then Return
            If Report(r) Then SetLogo(Nothing)
        End Sub

        ''' <summary>Loads an image and shrinks it so neither side exceeds <paramref name="maxSide"/>, as PNG bytes.</summary>
        Private Shared Function ShrinkToPng(path As String, maxSide As Integer) As Byte()
            Using src = Image.FromFile(path)
                Dim scale = Math.Min(1.0, maxSide / CDbl(Math.Max(src.Width, src.Height)))
                Dim w = Math.Max(1, CInt(src.Width * scale)), h = Math.Max(1, CInt(src.Height * scale))
                Using bmp As New Bitmap(w, h, PixelFormat.Format32bppArgb)
                    Using g = Graphics.FromImage(bmp)
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality
                        g.DrawImage(src, 0, 0, w, h)
                    End Using
                    Using ms As New MemoryStream()
                        bmp.Save(ms, ImageFormat.Png)
                        Return ms.ToArray()
                    End Using
                End Using
            End Using
        End Function

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing AndAlso _logo IsNot Nothing Then _logo.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

    ' ======================================================================== Hours and closed dates
    ''' <summary>Weekly business hours and one-off closed dates.</summary>
    Public NotInheritable Class HoursPage
        Inherits SettingsPage

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly crdHours As New LsCard With {.HasShadow = False, .Heading = "Business hours"}
        Private ReadOnly _rows As New List(Of HoursRow)
        Private ReadOnly lblHoursHint As LsText = LsText.Para("One opening range per day. A session may end exactly at closing time.", Theme.Hint)
        Private ReadOnly lblHoursError As New LsText With {.Font = Theme.Label, .ForeColor = Theme.Ink}
        Private ReadOnly btnSaveHours As New LsButton With {.Text = "Save hours", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Check}

        Private ReadOnly crdClosed As New LsCard With {.HasShadow = False, .Heading = "Closed dates"}
        Private ReadOnly chkPast As New LsCheck With {.Text = "Show past"}
        Private ReadOnly pnlDates As New Panel With {.BackColor = Theme.White, .AutoScroll = True}
        Private ReadOnly dtpClosed As New LsDatePicker With {.LabelText = "Date"}
        Private ReadOnly txtReason As New LsInput With {.LabelText = "Reason (optional)", .MaxLength = 120, .Placeholder = "e.g. Christmas Day"}
        Private ReadOnly btnAdd As New LsButton With {.Text = "Add", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Add}
        Private _dates As New List(Of ClosedDate)

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            crdHours.Controls.AddRange(New Control() {lblHoursHint, lblHoursError, btnSaveHours})
            crdClosed.Controls.AddRange(New Control() {chkPast, pnlDates, dtpClosed, txtReason, btnAdd})
            Controls.AddRange(New Control() {crdHours, crdClosed})
            AddHandler pnlDates.Paint, AddressOf PaintDates
            AddHandler pnlDates.MouseClick, AddressOf DatesClicked
            AddHandler pnlDates.MouseMove, Sub(s, e) pnlDates.Cursor = If(CanEdit AndAlso RemoveHit(e.Location) >= 0, Cursors.Hand, Cursors.Default)
            AddHandler chkPast.CheckedChanged, Sub(s, e) LoadDates()
            AddHandler btnSaveHours.Click, Sub(s, e) SaveHours()
            AddHandler btnAdd.Click, Sub(s, e) AddDate()
            dtpClosed.MinDate = Clock.Today
            dtpClosed.Value = Clock.Today.AddDays(1)
            If Not CanEdit Then
                btnSaveHours.Visible = False
                dtpClosed.Visible = False
                txtReason.Visible = False
                btnAdd.Visible = False
            End If
        End Sub

        Public Overrides ReadOnly Property HelpTitle As String
            Get
                Return "Hours & closed dates"
            End Get
        End Property

        Public Overrides ReadOnly Property HelpText As String()
            Get
                Return {
                    "Appointments can only be booked inside these hours.",
                    "Closed dates (holidays, maintenance) show as Closed on the availability calendar and offer no times.",
                    "Existing bookings aren't moved when hours change. Check the calendar after changing them."}
            End Get
        End Property

        Public Overrides Sub LoadData()
            Dim hours As List(Of BusinessHour) = Nothing
            If Not TryRun(Sub() hours = Svc.StudioSettings.GetHours(), "Business hours couldn't load.") Then Return
            For Each r In _rows
                crdHours.Controls.Remove(r)
                r.Dispose()
            Next
            _rows.Clear()
            For Each h In hours
                Dim row As New HoursRow(h) With {.Enabled = CanEdit}
                AddHandler row.Changed, Sub(s, e) lblHoursError.Text = String.Empty
                _rows.Add(row)
                crdHours.Controls.Add(row)
            Next
            lblHoursError.Text = String.Empty
            LoadDates()
            PerformLayout()
        End Sub

        Private Sub LoadDates()
            If Not TryRun(Sub() _dates = Svc.StudioSettings.ListClosedDates(chkPast.Checked), "Closed dates couldn't load.") Then Return
            pnlDates.AutoScrollMinSize = New Size(0, Math.Max(1, _dates.Count) * RowH)
            pnlDates.Invalidate()
        End Sub

        Private ReadOnly Property RowH As Integer
            Get
                Return Theme.Dpi(40)
            End Get
        End Property

        Protected Overrides Sub ArrangeContent()
            ' The base constructor triggers layout before this class's fields exist.
            If crdHours Is Nothing Then Return
            Dim gap = Theme.Dpi(18)
            Dim total = ContentWidth
            Dim twoCols = total >= Theme.Dpi(880)
            Dim hoursW = If(twoCols, Math.Max(Theme.Dpi(520), Math.Min(Theme.Dpi(600), (total - gap) * 11 \ 20)), Math.Min(Theme.Dpi(640), total))
            Dim pad = Theme.Dpi(Theme.Pad)

            ' Hours card.
            Dim y = crdHours.ContentTop - Theme.Dpi(4)
            Dim rowH = Theme.Dpi(46)
            For Each r In _rows
                r.Bounds = New Rectangle(pad, y, hoursW - pad * 2, rowH)
                y += rowH
            Next
            y += Theme.Dpi(8)
            lblHoursError.Bounds = New Rectangle(pad, y, hoursW - pad * 2, Theme.Dpi(20))
            y += Theme.Dpi(24)
            ' Hint on the left, Save on the right, on one line.
            Dim saveW = If(btnSaveHours.Visible, btnSaveHours.PreferredWidth(), 0)
            btnSaveHours.Width = saveW
            lblHoursHint.Width = hoursW - pad * 2 - saveW - Theme.Dpi(16)
            Dim lineH = Math.Max(Theme.Dpi(Theme.ButtonHeight), lblHoursHint.Height)
            lblHoursHint.Location = New Point(pad, y + (lineH - lblHoursHint.Height) \ 2)
            If btnSaveHours.Visible Then btnSaveHours.Location = New Point(hoursW - pad - saveW, y + (lineH - btnSaveHours.Height) \ 2)
            y += lineH + pad
            crdHours.Bounds = New Rectangle(0, 0, hoursW, y)

            ' Closed dates card: beside the hours on wide screens, below them otherwise.
            Dim cx = If(twoCols, hoursW + gap, 0)
            Dim cyTop = If(twoCols, 0, crdHours.Bottom + gap)
            Dim cw = If(twoCols, Math.Min(Theme.Dpi(560), total - hoursW - gap), hoursW)
            Dim inner = cw - pad * 2
            chkPast.Bounds = New Rectangle(cw - pad - Theme.Dpi(110), Theme.Dpi(18), Theme.Dpi(110), Theme.Dpi(26))
            ' Size the list so the whole card (list + add row) matches the hours card beside it.
            Dim wideAdd = inner >= Theme.Dpi(460)
            Dim addH = If(Not btnAdd.Visible, 0, If(wideAdd, txtReason.Height, dtpClosed.PreferredFieldHeight() + txtReason.Height) + Theme.Dpi(8))
            Dim fitH = crdHours.Height - crdClosed.ContentTop - addH - Theme.Dpi(14) - pad
            Dim listH = Math.Max(Theme.Dpi(120), Math.Min(Theme.Dpi(320), If(twoCols, fitH, Theme.Dpi(200))))
            pnlDates.Bounds = New Rectangle(pad, crdClosed.ContentTop, inner, listH)
            Dim ay = pnlDates.Bottom + Theme.Dpi(14)
            If btnAdd.Visible Then
                Dim dw = Theme.Dpi(170)
                btnAdd.Width = btnAdd.PreferredWidth() - Theme.Dpi(30)
                If wideAdd Then
                    ' One row: date · reason · Add.
                    dtpClosed.Bounds = New Rectangle(pad, ay, dw, dtpClosed.PreferredFieldHeight())
                    txtReason.Bounds = New Rectangle(pad + dw + Theme.Dpi(10), ay, inner - dw - btnAdd.Width - Theme.Dpi(20), txtReason.Height)
                    btnAdd.Bounds = New Rectangle(pad + inner - btnAdd.Width, ay + Theme.Dpi(Theme.FieldLabelHeight), btnAdd.Width, Theme.Dpi(Theme.InputHeight))
                    ay += txtReason.Height + Theme.Dpi(8)
                Else
                    ' Narrow card: date and Add on one row, reason under them.
                    dtpClosed.Bounds = New Rectangle(pad, ay, inner - btnAdd.Width - Theme.Dpi(10), dtpClosed.PreferredFieldHeight())
                    btnAdd.Bounds = New Rectangle(pad + inner - btnAdd.Width, ay + Theme.Dpi(Theme.FieldLabelHeight), btnAdd.Width, Theme.Dpi(Theme.InputHeight))
                    ay += dtpClosed.Height
                    txtReason.Bounds = New Rectangle(pad, ay, inner, txtReason.Height)
                    ay += txtReason.Height + Theme.Dpi(8)
                End If
            End If
            crdClosed.Bounds = New Rectangle(cx, cyTop, cw, Math.Max(ay + Theme.Dpi(8), If(twoCols, crdHours.Height, 0)))
        End Sub

        Private Function RemoveHit(p As Point) As Integer
            Dim y = p.Y - pnlDates.AutoScrollPosition.Y
            Dim i = y \ RowH
            If i < 0 OrElse i >= _dates.Count Then Return -1
            If p.X < pnlDates.ClientSize.Width - Theme.Dpi(44) Then Return -1
            Return i
        End Function

        Private Sub PaintDates(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            g.TranslateTransform(pnlDates.AutoScrollPosition.X, pnlDates.AutoScrollPosition.Y)
            Dim w = pnlDates.ClientSize.Width
            If _dates.Count = 0 Then
                Gfx.Text(g, If(chkPast.Checked, "No closed dates.", "No upcoming closed dates."), Theme.Small, Theme.Slate, New Rectangle(0, 0, w, RowH), TextFormatFlags.Left Or TextFormatFlags.VerticalCenter)
                Return
            End If
            Dim today = Clock.Today
            For i = 0 To _dates.Count - 1
                Dim d = _dates(i)
                Dim y = i * RowH
                Dim past = d.Date < today
                Gfx.Text(g, d.Date.ToString("ddd, MMM d, yyyy", _en), Theme.Label, If(past, Theme.Silver, Theme.Ink), New Rectangle(0, y, Theme.Dpi(150), RowH))
                Gfx.Text(g, If(d.Reason, "—"), Theme.Small, If(past, Theme.Silver, Theme.Charcoal), New Rectangle(Theme.Dpi(156), y, w - Theme.Dpi(156) - Theme.Dpi(48), RowH))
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
            Dim d = _dates(i)
            If Not LsDialog.Confirm(FindForm(), $"Open the studio on {d.Date.ToString("MMM d, yyyy", _en)}?", "The date becomes bookable again with the normal hours for that weekday.", "Remove closed date", "Keep it closed") Then Return
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.StudioSettings.RemoveClosedDate(User, d.Date), "The closed date wasn't removed.") Then Return
            If Report(r) Then
                LoadDates()
                Svc.NotifyScheduleChanged(Me)
            End If
        End Sub

        Private Sub AddDate()
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.StudioSettings.AddClosedDate(User, dtpClosed.Value, txtReason.Text), "The closed date wasn't added.") Then Return
            If Not r.Ok Then
                If r.Field = "reason" Then
                    txtReason.SetError(r.Message)
                Else
                    dtpClosed.SetError(r.Message)
                End If
                Return
            End If
            Toast(r.Message)
            Svc.NotifyScheduleChanged(Me)
            txtReason.Text = String.Empty
            dtpClosed.Value = dtpClosed.Value.AddDays(1)
            LoadDates()
        End Sub

        Private Sub SaveHours()
            Dim hours = _rows.Select(Function(x) x.Value()).ToList()
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.StudioSettings.SaveHours(User, hours), "Business hours weren't saved.") Then Return
            If Not r.Ok Then
                lblHoursError.Text = r.Message
                Dim day As Integer
                If Integer.TryParse(r.Field, day) Then _rows.First(Function(x) x.Weekday = day).SetError(True)
                Return
            End If
            Toast(r.Message)
            Svc.NotifyScheduleChanged(Me)
        End Sub

    End Class

    ' ======================================================================== Photographers
    ''' <summary>Photographers: optional names that can be put on a booking. Not logins.</summary>
    Public NotInheritable Class PhotographersPage
        Inherits SettingsPage

        Private ReadOnly crdList As New LsCard With {.HasShadow = False, .Heading = "Photographers"}
        Private ReadOnly dgvPhotographers As New LsGrid With {.EmptyText = "No photographers yet. They're optional."}
        Private ReadOnly chkInactive As New LsCheck With {.Text = "Show inactive"}
        Private ReadOnly btnAdd As New LsButton With {.Text = "Add photographer", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Add}
        Private ReadOnly btnEdit As New LsButton With {.Text = "Edit", .Kind = LsButtonKind.Secondary}
        Private ReadOnly btnToggle As New LsButton With {.Text = "Deactivate", .Kind = LsButtonKind.Secondary}
        Private _drawer As PhotographerDrawer

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            dgvPhotographers.AddColumn("name", "Name", 70)
            dgvPhotographers.AddColumn("status", "Status", 30)
            AddHandler dgvPhotographers.CellPainting, Sub(s, e)
                                                          If e.RowIndex >= 0 AndAlso e.ColumnIndex = 1 Then LsGrid.PaintPill(e, CStr(e.Value), CStr(e.Value) = "Active")
                                                      End Sub
            AddHandler dgvPhotographers.SelectionChanged, Sub(s, e) UpdateButtons()
            AddHandler dgvPhotographers.RowActivated, Sub(s, e) If CanEdit Then OpenDrawer(TryCast(dgvPhotographers.SelectedItem, Photographer))
            crdList.Controls.AddRange(New Control() {chkInactive, dgvPhotographers, btnAdd, btnEdit, btnToggle})
            Controls.Add(crdList)
            AddHandler chkInactive.CheckedChanged, Sub(s, e) LoadData()
            AddHandler btnAdd.Click, Sub(s, e) OpenDrawer(Nothing)
            AddHandler btnEdit.Click, Sub(s, e) OpenDrawer(TryCast(dgvPhotographers.SelectedItem, Photographer))
            AddHandler btnToggle.Click, Sub(s, e) ToggleActive()
            btnAdd.Visible = CanEdit
            btnEdit.Visible = CanEdit
            btnToggle.Visible = CanEdit
        End Sub

        Public Overrides ReadOnly Property HelpTitle As String
            Get
                Return "Photographers"
            End Get
        End Property

        Public Overrides ReadOnly Property HelpText As String()
            Get
                Return {
                    "Photographers are optional. Staff can put a photographer's name on a booking so everyone knows who shoots it.",
                    "The studio has one shooting space, so a photographer doesn't change which times are free.",
                    "Photographers are deactivated, never deleted, so past bookings keep their names."}
            End Get
        End Property

        Public Overrides Sub LoadData()
            Dim list As List(Of Photographer) = Nothing
            If Not TryRun(Sub() list = Svc.StudioSettings.ListPhotographers(chkInactive.Checked), "Photographers couldn't load.") Then Return
            Dim sel = TryCast(dgvPhotographers.SelectedItem, Photographer)
            dgvPhotographers.Rows.Clear()
            For Each p In list
                Dim i = dgvPhotographers.Rows.Add(p.FullName, If(p.IsActive, "Active", "Inactive"))
                dgvPhotographers.Rows(i).Tag = p
            Next
            If sel IsNot Nothing Then dgvPhotographers.SelectWhere(Function(o) DirectCast(o, Photographer).PhotographerId = sel.PhotographerId)
            UpdateButtons()
        End Sub

        Private Sub UpdateButtons()
            Dim p = TryCast(dgvPhotographers.SelectedItem, Photographer)
            btnEdit.Enabled = p IsNot Nothing
            btnToggle.Enabled = p IsNot Nothing
            btnToggle.Text = If(p IsNot Nothing AndAlso Not p.IsActive, "Activate", "Deactivate")
            PerformLayout()
        End Sub

        Protected Overrides Sub ArrangeContent()
            ' The base constructor triggers layout before this class's fields exist.
            If crdList Is Nothing Then Return
            Dim w = Math.Min(Theme.Dpi(640), ContentWidth)
            Dim pad = Theme.Dpi(Theme.Pad)
            chkInactive.Bounds = New Rectangle(w - pad - Theme.Dpi(130), Theme.Dpi(18), Theme.Dpi(130), Theme.Dpi(26))
            Dim y = crdList.ContentTop
            dgvPhotographers.Bounds = New Rectangle(pad, y, w - pad * 2, Theme.Dpi(280))
            y += dgvPhotographers.Height + Theme.Dpi(16)
            Dim x = pad
            For Each b In {btnAdd, btnEdit, btnToggle}
                If Not b.Visible Then Continue For
                b.Width = b.PreferredWidth()
                b.Location = New Point(x, y)
                x += b.Width + Theme.Dpi(8)
            Next
            If btnAdd.Visible Then y += btnAdd.Height
            crdList.Bounds = New Rectangle(0, 0, w, y + pad)
        End Sub

        Private Sub OpenDrawer(p As Photographer)
            If Not CanEdit Then Return
            If _drawer IsNot Nothing AndAlso _drawer.IsOpen Then _drawer.CloseDrawer()
            _drawer = New PhotographerDrawer(Svc, User, p)
            AddHandler _drawer.Saved, Sub(id)
                                          Toast(If(p Is Nothing, "Photographer added.", "Photographer saved."))
                                          LoadData()
                                          dgvPhotographers.SelectWhere(Function(o) DirectCast(o, Photographer).PhotographerId = id)
                                      End Sub
            ' Slide over the whole module, not just this page.
            Dim host As Control = Me
            While host.Parent IsNot Nothing AndAlso Not TypeOf host Is ModuleView
                host = host.Parent
            End While
            _drawer.OpenIn(host)
            _drawer.FocusFirst()
        End Sub

        Private Sub ToggleActive()
            Dim p = TryCast(dgvPhotographers.SelectedItem, Photographer)
            If p Is Nothing Then Return
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.StudioSettings.SetPhotographerActive(User, p.PhotographerId, Not p.IsActive), "The photographer wasn't changed.") Then Return
            If Report(r) Then
                If p.IsActive AndAlso Not chkInactive.Checked Then chkInactive.Checked = True Else LoadData()
            End If
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing AndAlso _drawer IsNot Nothing Then _drawer.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

    ' ======================================================================== My account
    ''' <summary>The signed-in user's own account. Everyone can change their own password.</summary>
    Public NotInheritable Class MyAccountPage
        Inherits SettingsPage

        Private ReadOnly crdAccount As New LsCard With {.HasShadow = False, .Heading = "My account"}
        Private ReadOnly btnPassword As New LsButton With {.Text = "Change password", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Key}
        Private ReadOnly btnLock As New LsButton With {.Text = "Lock screen now", .Kind = LsButtonKind.Ghost, .Glyph = Glyphs.Lock}
        Private ReadOnly txtEmail As New LsInput With {.LabelText = "Email for password resets", .MaxLength = 120, .Glyph = Glyphs.Mail, .Placeholder = "name@gmail.com",
                                                      .HintText = "Forgot password? emails a 6-digit code here."}
        Private ReadOnly btnSaveEmail As New LsButton With {.Text = "Save email", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Save}

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            crdAccount.Controls.Add(txtEmail)
            crdAccount.Controls.Add(btnSaveEmail)
            crdAccount.Controls.Add(btnPassword)
            crdAccount.Controls.Add(btnLock)
            AddHandler btnSaveEmail.Click, Sub(s, e) SaveEmail()
            AddHandler btnLock.Click, Sub(s, e)
                                          Dim shell = TryCast(FindForm(), ShellForm)
                                          If shell IsNot Nothing Then shell.LockNow()
                                      End Sub
            Controls.Add(crdAccount)
            AddHandler crdAccount.Paint, AddressOf PaintAccount
            AddHandler btnPassword.Click, Sub(s, e)
                                              Dim f = FindForm()
                                              If ChangePasswordForm.Run(f, Svc, User, forced:=False) Then Toast("Password changed. Use it the next time you sign in.")
                                          End Sub
        End Sub

        Public Overrides ReadOnly Property HelpTitle As String
            Get
                Return "My account"
            End Get
        End Property

        Public Overrides ReadOnly Property HelpText As String()
            Get
                Return {"Change your own password here. If you forget it, the Owner can reset it in Settings → Staff.",
                        "Add your email and Forgot password? on the sign-in screen can email you a reset code (once the Owner sets up Settings → Email).",
                        "Stepping away from the desk? Lock the screen (Ctrl+L). LenSync also locks itself after the idle time set in Studio profile.",
                        "Staff accounts are added by the Owner in Settings → Staff."}
            End Get
        End Property

        Public Overrides Sub LoadData()
            Dim email As String = Nothing
            If Not TryRun(Sub() email = Svc.Staff.OwnEmail(User), "Your account couldn't load.") Then Return
            txtEmail.Text = If(email, String.Empty)
        End Sub

        Private Sub SaveEmail()
            Dim r As Result = Nothing
            If Not TryRun(Sub() r = Svc.Staff.UpdateOwnEmail(User, txtEmail.Text), "Your email wasn't saved.") Then Return
            If Not r.Ok Then
                txtEmail.SetError(r.Message)
                txtEmail.Focus()
                Return
            End If
            If r.Message.Length > 0 Then Toast(r.Message)
        End Sub

        Protected Overrides Sub ArrangeContent()
            ' The base constructor triggers layout before this class's fields exist.
            If crdAccount Is Nothing Then Return
            Dim w = Math.Min(Theme.Dpi(600), ContentWidth)
            Dim pad = Theme.Dpi(Theme.Pad)
            Dim y = crdAccount.ContentTop + Theme.Dpi(24) * 3 + Theme.Dpi(12)
            txtEmail.Bounds = New Rectangle(pad, y, w - pad * 2, txtEmail.Height)
            y = txtEmail.Bottom + Theme.Dpi(10)
            Dim x = pad
            For Each b In {btnSaveEmail, btnPassword, btnLock}
                b.Width = b.PreferredWidth()
                b.Location = New Point(x, y)
                x += b.Width + Theme.Dpi(8)
            Next
            crdAccount.Bounds = New Rectangle(0, 0, w, y + btnPassword.Height + pad)
        End Sub

        Private Sub PaintAccount(sender As Object, e As PaintEventArgs)
            Dim g = e.Graphics
            Dim pad = Theme.Dpi(Theme.Pad)
            Dim y = crdAccount.ContentTop
            For Each kv In {({"Name", User.FullName}), ({"Username", User.Username}), ({"Role", User.RoleName})}
                Gfx.Text(g, kv(0), Theme.Small, Theme.Slate, New Rectangle(pad, y, Theme.Dpi(110), Theme.Dpi(22)))
                Gfx.Text(g, kv(1), Theme.Label, Theme.Ink, New Rectangle(pad + Theme.Dpi(116), y, crdAccount.Width - pad * 2 - Theme.Dpi(116), Theme.Dpi(22)))
                y += Theme.Dpi(24)
            Next
        End Sub

    End Class

End Namespace
