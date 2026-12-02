Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports System.IO
Imports LenSync.App.Kit
Imports LenSync.App.Reports
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.Reporting.WinForms

Namespace Views

    ''' <summary>
    ''' Reports (PLAN.md §6.6): pick a report in the right-hand panel, set its dates and filters, then read it on
    ''' screen, print it, or export it to PDF, Excel or Word. The viewer is the RDLC ReportViewer with its own
    ''' toolbar hidden; the kit's buttons drive it. The Activity Log is listed for the Owner only (and the service
    ''' refuses it to Staff anyway).
    ''' </summary>
    Public NotInheritable Class ReportsView
        Inherits ModuleView

        Private Enum RangePreset
            Today
            ThisWeek
            ThisMonth
            LastMonth
            Last30Days
            ThisYear
            Custom
        End Enum

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly _picker As ReportPicker
        Private ReadOnly cboRange As New LsSelect With {.LabelText = "Dates"}
        Private ReadOnly dtpFrom As New LsDatePicker With {.LabelText = "From"}
        Private ReadOnly dtpTo As New LsDatePicker With {.LabelText = "To"}
        Private ReadOnly cboStatus As New LsSelect With {.LabelText = "Status"}
        Private ReadOnly cboUser As New LsSelect With {.LabelText = "Person"}
        Private ReadOnly lkpClient As New LsLookup With {.LabelText = "Client", .Placeholder = "All clients, or type a name", .MaxLength = 80}
        Private ReadOnly chkArchived As New LsCheck With {.Text = "Include archived clients"}
        Private ReadOnly btnShow As New LsButton With {.Text = "Show report", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Report}
        Private ReadOnly pnlBar As New Panel With {.BackColor = Theme.White}
        Private ReadOnly lblPage As New LsText With {.ForeColor = Theme.Charcoal, .TextAlign = ContentAlignment.MiddleLeft}
        Private ReadOnly btnPrev As New LsButton With {.Kind = LsButtonKind.Ghost, .Glyph = Glyphs.ChevronLeft, .Text = String.Empty}
        Private ReadOnly btnNext As New LsButton With {.Kind = LsButtonKind.Ghost, .Glyph = Glyphs.ChevronRight, .Text = String.Empty}
        Private ReadOnly cboZoom As New LsSelect()
        Private ReadOnly btnPrint As New LsButton With {.Text = "Print", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Print}
        Private ReadOnly btnPdf As New LsButton With {.Text = "PDF", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Save}
        Private ReadOnly btnExcel As New LsButton With {.Text = "Excel", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Save}
        Private ReadOnly btnWord As New LsButton With {.Text = "Word", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Save}
        Private ReadOnly rvReport As New ReportViewer()
        Private ReadOnly ntcEmpty As New LsNotice()
        Private _data As ReportData
        Private _filling As Boolean
        Private _showing As Boolean
        ' Which option fields this report uses. Kept here because Visible reads False while the view is hidden.
        Private ReadOnly _wanted As New HashSet(Of Control)

        Private Sub Wanted(c As Control, show As Boolean)
            c.Visible = show
            If show Then _wanted.Add(c) Else _wanted.Remove(c)
        End Sub

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            Title = "Reports"
            Subtitle = "Pick a report on the right, choose the dates, then print or export it."
            _picker = New ReportPicker(ReportService.Available(user))
            Inspector = _picker

            For Each p In {(RangePreset.Today, "Today"), (RangePreset.ThisWeek, "This week"), (RangePreset.ThisMonth, "This month"),
                           (RangePreset.LastMonth, "Last month"), (RangePreset.Last30Days, "Past 30 days"), (RangePreset.ThisYear, "This year"),
                           (RangePreset.Custom, "Custom dates")}
                cboRange.Items.Add(New LsSelectItem(p.Item2, p.Item1))
            Next
            cboStatus.Items.Add(New LsSelectItem("Any status", New AppointmentStatus() {}))
            cboStatus.Items.Add(New LsSelectItem("Still active", StatusCodes.Active))
            For Each s In [Enum].GetValues(GetType(AppointmentStatus)).Cast(Of AppointmentStatus)()
                cboStatus.Items.Add(New LsSelectItem(StatusCodes.Display(s), New AppointmentStatus() {s}))
            Next
            cboStatus.SelectedIndex = 0
            For Each z In {("Page width", ZoomMode.PageWidth), ("Whole page", ZoomMode.FullPage), ("100%", ZoomMode.Percent)}
                cboZoom.Items.Add(New LsSelectItem(z.Item1, z.Item2))
            Next
            cboZoom.SelectedIndex = 0

            rvReport.ProcessingMode = ProcessingMode.Local
            rvReport.ShowToolBar = False
            rvReport.ShowParameterPrompts = False
            rvReport.ShowCredentialPrompts = False
            rvReport.BackColor = Theme.Snow
            rvReport.BorderStyle = BorderStyle.None
            rvReport.SetDisplayMode(DisplayMode.PrintLayout)
            rvReport.ZoomMode = ZoomMode.PageWidth
            rvReport.Visible = False

            pnlBar.Controls.AddRange(New Control() {lblPage, btnPrev, btnNext, cboZoom, btnPrint, btnPdf, btnExcel, btnWord})
            AddHandler pnlBar.Paint, Sub(s, e)
                                         Using p As New Pen(Theme.Mist, 1)
                                             e.Graphics.DrawRectangle(p, 0, 0, pnlBar.Width - 1, pnlBar.Height - 1)
                                         End Using
                                     End Sub
            Body.Controls.AddRange(New Control() {cboRange, dtpFrom, dtpTo, cboStatus, cboUser, lkpClient, chkArchived, btnShow, pnlBar, rvReport, ntcEmpty})

            AddHandler _picker.ReportPicked, Sub(k) KindChanged()
            AddHandler cboRange.SelectionChanged, Sub(s, e) If Not _filling Then ApplyPreset()
            AddHandler dtpFrom.ValueChanged, Sub(s, e) DatesEdited()
            AddHandler dtpTo.ValueChanged, Sub(s, e) DatesEdited()
            AddHandler lkpClient.SearchRequested, AddressOf SearchClients
            AddHandler btnShow.Click, Sub(s, e) ShowReport()
            AddHandler btnPrev.Click, Sub(s, e) GoPage(-1)
            AddHandler btnNext.Click, Sub(s, e) GoPage(1)
            AddHandler cboZoom.SelectionChanged, Sub(s, e) ApplyZoom()
            AddHandler btnPrint.Click, Sub(s, e) PrintReport()
            AddHandler btnPdf.Click, Sub(s, e) Export(ExportFormat.Pdf)
            AddHandler btnExcel.Click, Sub(s, e) Export(ExportFormat.Excel)
            AddHandler btnWord.Click, Sub(s, e) Export(ExportFormat.Word)
            AddHandler rvReport.RenderingComplete, Sub(s, e) UpdatePager()
            AddHandler rvReport.PageNavigation, Sub(s, e) BeginInvoke(New Action(AddressOf UpdatePager))
            AddHandler Body.Resize, Sub(s, e) LayoutBody()
            LoadUsers()
            KindChanged()
            ShowReport()
        End Sub

        Private ReadOnly Property Kind As ReportKind
            Get
                Return _picker.Selected
            End Get
        End Property

        Public Overrides Sub RefreshView()
            If _data IsNot Nothing Then ShowReport()
        End Sub

        ' ---------------------------------------------------------------- options
        Private Sub LoadUsers()
            cboUser.Items.Clear()
            cboUser.Items.Add(New LsSelectItem("Everyone", Nothing))
            If User.IsOwner Then
                Try
                    Dim r = Svc.Staff.List(User)
                    If r.Ok Then
                        For Each u In r.Value
                            cboUser.Items.Add(New LsSelectItem(u.FullName & If(u.IsActive, "", " (turned off)"), u.UserId))
                        Next
                    End If
                Catch ex As Exception
                    AppLog.Error("The account list for the Activity Log couldn't load.", ex)
                End Try
            End If
            cboUser.SelectedIndex = 0
        End Sub

        Private Sub KindChanged()
            Dim k = Kind
            _filling = True
            Try
                Dim usesRange = k <> ReportKind.DailySchedule AndAlso k <> ReportKind.ClientDirectory
                Wanted(cboRange, usesRange)
                Wanted(dtpFrom, k <> ReportKind.ClientDirectory)
                Wanted(dtpTo, usesRange)
                dtpFrom.LabelText = If(k = ReportKind.DailySchedule, "Day", "From")
                Wanted(cboStatus, k = ReportKind.AppointmentSummary)
                Wanted(cboUser, k = ReportKind.ActivityLog)
                Wanted(lkpClient, k = ReportKind.ClientDirectory)
                Wanted(chkArchived, k = ReportKind.ClientDirectory)
                If k = ReportKind.DailySchedule Then
                    dtpFrom.Value = Clock.Today
                ElseIf usesRange Then
                    cboRange.SelectValue(If(k = ReportKind.ActivityLog, RangePreset.Last30Days, RangePreset.ThisMonth))
                    ApplyPresetDates()
                End If
            Finally
                _filling = False
            End Try
            LayoutBody()
        End Sub

        Private Sub ApplyPreset()
            _filling = True
            Try
                ApplyPresetDates()
            Finally
                _filling = False
            End Try
        End Sub

        Private Sub ApplyPresetDates()
            Dim today = Clock.Today
            Dim f = today, t = today
            Select Case CType(If(cboRange.SelectedValue, RangePreset.Custom), RangePreset)
                Case RangePreset.Today
                Case RangePreset.ThisWeek
                    f = FrontDeskService.WeekStart(today) : t = f.AddDays(6)
                Case RangePreset.ThisMonth
                    f = New DateTime(today.Year, today.Month, 1) : t = f.AddMonths(1).AddDays(-1)
                Case RangePreset.LastMonth
                    f = New DateTime(today.Year, today.Month, 1).AddMonths(-1) : t = f.AddMonths(1).AddDays(-1)
                Case RangePreset.Last30Days
                    f = today.AddDays(-29)
                Case RangePreset.ThisYear
                    f = New DateTime(today.Year, 1, 1) : t = New DateTime(today.Year, 12, 31)
                Case Else
                    Return
            End Select
            dtpFrom.Value = f
            dtpTo.Value = t
        End Sub

        ''' <summary>Typing a date by hand switches the preset to "Custom dates".</summary>
        Private Sub DatesEdited()
            If _filling OrElse Not _wanted.Contains(cboRange) Then Return
            _filling = True
            cboRange.SelectValue(RangePreset.Custom)
            _filling = False
        End Sub

        Private Sub SearchClients(text As String)
            Dim q = If(text, String.Empty).Trim()
            If q.Length < 2 Then
                lkpClient.SetResults(New List(Of LsSelectItem))
                Return
            End If
            Try
                Dim found = Svc.Clients.Search(q, True).Take(8).
                    Select(Function(c) New LsSelectItem($"{c.FullName} · {Validators.FormatMobile(c.MobileNo)}", c.ClientId)).ToList()
                lkpClient.SetResults(found, $"No client matches ""{q}"".")
            Catch ex As Exception
                AppLog.Error("Client search failed.", ex)
            End Try
        End Sub

        ' ---------------------------------------------------------------- layout
        Private Sub LayoutBody()
            Dim w = Body.ClientSize.Width
            If w <= 0 Then Return
            Dim gap = Theme.Dpi(12)
            Dim x = 0, y = 0, rowH = 0
            Dim place = Sub(c As Control, width As Integer, height As Integer)
                            If Not _wanted.Contains(c) Then Return
                            If x > 0 AndAlso x + width > w Then
                                x = 0
                                y += rowH + Theme.Dpi(4)
                                rowH = 0
                            End If
                            c.Bounds = New Rectangle(x, y, width, height)
                            x += width + gap
                            rowH = Math.Max(rowH, height)
                        End Sub
            Dim fieldH = cboRange.PreferredFieldHeight()
            place(cboRange, Theme.Dpi(160), fieldH)
            place(dtpFrom, Theme.Dpi(170), fieldH)
            place(dtpTo, Theme.Dpi(170), fieldH)
            place(cboStatus, Theme.Dpi(170), fieldH)
            place(cboUser, Theme.Dpi(210), fieldH)
            place(lkpClient, Theme.Dpi(320), fieldH)
            If _wanted.Contains(chkArchived) Then place(chkArchived, Theme.Dpi(210), fieldH)
            btnShow.Width = btnShow.PreferredWidth()
            ' The button sits on the input line, below the labels.
            Dim labelH = Theme.Dpi(Theme.FieldLabelHeight)
            If x > 0 AndAlso x + btnShow.Width > w Then
                x = 0 : y += rowH + Theme.Dpi(4) : rowH = fieldH
            End If
            btnShow.Bounds = New Rectangle(x, y + labelH, btnShow.Width, Theme.Dpi(Theme.ButtonHeight))
            If _wanted.Contains(chkArchived) Then chkArchived.Bounds = New Rectangle(chkArchived.Left, chkArchived.Top + labelH + Theme.Dpi(8), chkArchived.Width, Theme.Dpi(26))
            y += Math.Max(rowH, fieldH) + Theme.Dpi(12)

            Dim barH = Theme.Dpi(52)
            pnlBar.Bounds = New Rectangle(0, y, w, barH)
            LayoutBar()
            y += barH
            Dim area As New Rectangle(0, y, w, Math.Max(Theme.Dpi(120), Body.ClientSize.Height - y))
            rvReport.Bounds = area
            ntcEmpty.Bounds = New Rectangle(0, y + Theme.Dpi(16), Math.Min(w, Theme.Dpi(620)), ntcEmpty.Height)
        End Sub

        Private Sub LayoutBar()
            Dim h = Theme.Dpi(36)
            Dim top = (pnlBar.Height - h) \ 2
            Dim pad = Theme.Dpi(10)
            btnPrev.Bounds = New Rectangle(pad, top, Theme.Dpi(36), h)
            btnNext.Bounds = New Rectangle(btnPrev.Right + Theme.Dpi(2), top, Theme.Dpi(36), h)
            lblPage.Bounds = New Rectangle(btnNext.Right + Theme.Dpi(8), top, Theme.Dpi(110), h)
            cboZoom.Bounds = New Rectangle(lblPage.Right, top - Theme.Dpi(2), Theme.Dpi(130), cboZoom.PreferredFieldHeight())
            Dim x = pnlBar.Width - pad
            For Each b In {btnWord, btnExcel, btnPdf, btnPrint}
                b.Width = b.PreferredWidth() - Theme.Dpi(16)
                x -= b.Width
                b.Bounds = New Rectangle(x, top, b.Width, h)
                x -= Theme.Dpi(8)
            Next
        End Sub

        ' ---------------------------------------------------------------- show
        Private Function BuildRequest() As ReportRequest
            Dim r As New ReportRequest With {.Kind = Kind, .FromDate = dtpFrom.Value, .ToDate = If(_wanted.Contains(dtpTo), dtpTo.Value, dtpFrom.Value),
                                             .IncludeArchived = chkArchived.Checked}
            If Kind = ReportKind.AppointmentSummary Then r.Statuses.AddRange(DirectCast(cboStatus.SelectedValue, AppointmentStatus()))
            If Kind = ReportKind.ClientDirectory AndAlso lkpClient.SelectedValue IsNot Nothing Then r.ClientId = CInt(lkpClient.SelectedValue)
            If Kind = ReportKind.ActivityLog AndAlso cboUser.SelectedValue IsNot Nothing Then r.UserId = CInt(cboUser.SelectedValue)
            Return r
        End Function

        Private Sub ShowReport()
            If Kind = ReportKind.ClientDirectory AndAlso lkpClient.Text.Trim().Length > 0 AndAlso lkpClient.SelectedValue Is Nothing Then
                lkpClient.SetError("Pick a client from the list, or clear the box for all clients.")
                Return
            End If
            Dim result As Result(Of ReportData) = Nothing
            If Not TryRun(Sub() result = Svc.Reports.Build(User, BuildRequest()), "The report couldn't load.") Then Return
            If Not result.Ok Then
                If result.Field = "range" Then dtpTo.SetError(result.Message) Else LsDialog.Warning(FindForm(), "Report not shown", result.Message)
                Return
            End If
            _data = result.Value
            Try
                Cursor.Current = Cursors.WaitCursor
                rvReport.Reset()
                rvReport.ProcessingMode = ProcessingMode.Local
                rvReport.ShowToolBar = False
                ReportHost.Bind(rvReport.LocalReport, _data)
                rvReport.SetDisplayMode(DisplayMode.PrintLayout)
                ApplyZoom()
                rvReport.Visible = True
                _showing = True
                ntcEmpty.HideMessage()
                rvReport.RefreshReport()
            Catch ex As Exception
                AppLog.Error("The report couldn't be drawn.", ex)
                rvReport.Visible = False
                _showing = False
                ntcEmpty.ShowMessage(LsNoticeKind.Error, "The report couldn't be drawn.", "The details are in the LenSync log.")
            Finally
                Cursor.Current = Cursors.Default
            End Try
            UpdatePager()
        End Sub

        Private Sub ApplyZoom()
            Dim mode = CType(If(cboZoom.SelectedValue, ZoomMode.PageWidth), ZoomMode)
            rvReport.ZoomMode = mode
            If mode = ZoomMode.Percent Then rvReport.ZoomPercent = 100
        End Sub

        Private Sub GoPage(delta As Integer)
            If _data Is Nothing Then Return
            Try
                Dim total = rvReport.GetTotalPages()
                Dim target = Math.Max(1, Math.Min(total, rvReport.CurrentPage + delta))
                If target <> rvReport.CurrentPage Then rvReport.CurrentPage = target
            Catch ex As Exception
                AppLog.Error("Page navigation failed.", ex)
            End Try
            UpdatePager()
        End Sub

        Private Sub UpdatePager()
            Dim has = _data IsNot Nothing AndAlso _showing
            Dim total = 0, current = 0
            If has Then
                Try
                    total = rvReport.GetTotalPages()
                    current = rvReport.CurrentPage
                Catch
                    ' The page count isn't known until rendering finishes.
                End Try
            End If
            lblPage.Text = If(total > 0, $"Page {current} of {total}", If(has, "Preparing…", "No report yet"))
            btnPrev.Enabled = has AndAlso current > 1
            btnNext.Enabled = has AndAlso current < total
            For Each b In {btnPrint, btnPdf, btnExcel, btnWord}
                b.Enabled = has
            Next
        End Sub

        Private Sub PrintReport()
            If _data Is Nothing Then Return
            Try
                rvReport.PrintDialog()
            Catch ex As Exception
                AppLog.Error("Printing a report failed.", ex)
                LsDialog.Error(FindForm(), "The report wasn't printed.", "Check that the printer is on and connected, or export it as PDF instead.")
            End Try
        End Sub

        Private Sub Export(format As ExportFormat)
            If _data Is Nothing Then Return
            Using dlg As New SaveFileDialog With {
                .Title = "Export " & _data.Title, .Filter = ReportHost.FilterText(format), .DefaultExt = ReportHost.Extension(format).TrimStart("."c),
                .FileName = _data.FileStem & ReportHost.Extension(format), .OverwritePrompt = True,
                .InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)}
                If dlg.ShowDialog(FindForm()) <> DialogResult.OK Then Return
                Try
                    Cursor.Current = Cursors.WaitCursor
                    File.WriteAllBytes(dlg.FileName, ReportHost.Export(_data, format))
                    Svc.Audit.Record(User.UserId, AuditActions.ReportExported, "reports", Nothing, $"{_data.Title} · {_data.Subtitle} → {Path.GetFileName(dlg.FileName)}")
                    Toast($"Saved {Path.GetFileName(dlg.FileName)}.")
                Catch ex As IOException
                    AppLog.Error("Exporting a report failed.", ex)
                    LsDialog.Error(FindForm(), "The file wasn't saved.", "It may be open in another program (Excel or Word). Close it and try again.")
                Catch ex As Exception
                    AppLog.Error("Exporting a report failed.", ex)
                    LsDialog.Error(FindForm(), "The file wasn't saved.", "The details are in the LenSync log.")
                Finally
                    Cursor.Current = Cursors.Default
                End Try
            End Using
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then _picker.Dispose()
            MyBase.Dispose(disposing)
        End Sub

        ' ======================================================================== picker
        ''' <summary>The list of reports in the inspector: title and a line on what each shows.</summary>
        Private NotInheritable Class ReportPicker
            Inherits Panel

            Private ReadOnly _kinds As List(Of ReportKind)
            Private _selected As ReportKind
            Private _hover As Integer = -1

            Public Event ReportPicked(kind As ReportKind)

            Public Sub New(kinds As List(Of ReportKind))
                _kinds = kinds
                _selected = kinds(0)
                SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint Or ControlStyles.Selectable, True)
                BackColor = Theme.White
                Dock = DockStyle.Fill
                TabStop = True
            End Sub

            Public ReadOnly Property Selected As ReportKind
                Get
                    Return _selected
                End Get
            End Property

            Private ReadOnly Property ItemH As Integer
                Get
                    Return Theme.Dpi(72)
                End Get
            End Property

            Private ReadOnly Property ListTop As Integer
                Get
                    Return Theme.Dpi(70)
                End Get
            End Property

            Private Function ItemRect(i As Integer) As Rectangle
                Return New Rectangle(Theme.Dpi(14), ListTop + i * (ItemH + Theme.Dpi(4)), Width - Theme.Dpi(28), ItemH)
            End Function

            Private Function IndexAt(p As Point) As Integer
                For i = 0 To _kinds.Count - 1
                    If ItemRect(i).Contains(p) Then Return i
                Next
                Return -1
            End Function

            Private Sub Pick(i As Integer)
                If i < 0 OrElse i >= _kinds.Count Then Return
                _selected = _kinds(i)
                Invalidate()
                RaiseEvent ReportPicked(_selected)
            End Sub

            Protected Overrides Sub OnMouseDown(e As MouseEventArgs)
                MyBase.OnMouseDown(e)
                Focus()
                Pick(IndexAt(e.Location))
            End Sub

            Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
                MyBase.OnMouseMove(e)
                Dim i = IndexAt(e.Location)
                If i <> _hover Then
                    _hover = i
                    Cursor = If(i >= 0, Cursors.Hand, Cursors.Default)
                    Invalidate()
                End If
            End Sub

            Protected Overrides Sub OnMouseLeave(e As EventArgs)
                MyBase.OnMouseLeave(e)
                _hover = -1
                Invalidate()
            End Sub

            Protected Overrides Function IsInputKey(keyData As Keys) As Boolean
                Return keyData = Keys.Up OrElse keyData = Keys.Down OrElse MyBase.IsInputKey(keyData)
            End Function

            Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
                MyBase.OnKeyDown(e)
                Dim i = _kinds.IndexOf(_selected)
                If e.KeyCode = Keys.Down Then Pick(Math.Min(_kinds.Count - 1, i + 1))
                If e.KeyCode = Keys.Up Then Pick(Math.Max(0, i - 1))
            End Sub

            Protected Overrides Sub OnGotFocus(e As EventArgs)
                Invalidate()
                MyBase.OnGotFocus(e)
            End Sub

            Protected Overrides Sub OnLostFocus(e As EventArgs)
                Invalidate()
                MyBase.OnLostFocus(e)
            End Sub

            Protected Overrides Sub OnPaint(e As PaintEventArgs)
                Dim g = e.Graphics
                Gfx.HighQuality(g)
                g.Clear(Theme.White)
                Using p As New Pen(Theme.Mist, 1)
                    g.DrawLine(p, 0, 0, 0, Height)
                End Using
                Dim x = Theme.Dpi(24)
                Gfx.Text(g, "Choose a report", Theme.TitleSmall, Theme.Ink, New Rectangle(x, Theme.Dpi(26), Width - x * 2, Theme.Dpi(28)))
                For i = 0 To _kinds.Count - 1
                    Dim k = _kinds(i)
                    Dim r = ItemRect(i)
                    Dim sel = k = _selected
                    If sel Then
                        Gfx.FillRounded(g, Theme.Ink, r, Theme.DpiF(Theme.RadiusSmall))
                    ElseIf i = _hover Then
                        Gfx.FillRounded(g, Theme.SnowHover, r, Theme.DpiF(Theme.RadiusSmall))
                    End If
                    If sel AndAlso Focused Then Gfx.DrawRounded(g, Color.White, New RectangleF(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6), Theme.DpiF(4), Theme.DpiF(1), dashed:=True)
                    Dim glyph = If(k = ReportKind.ActivityLog, Glyphs.Key, If(k = ReportKind.ClientDirectory, Glyphs.People, If(k = ReportKind.DailySchedule, Glyphs.CalendarDay, Glyphs.Report)))
                    Gfx.Glyph(g, glyph, 12.0F, If(sel, Color.White, Theme.Ink), New Rectangle(r.X + Theme.Dpi(12), r.Y + Theme.Dpi(12), Theme.Dpi(22), Theme.Dpi(22)))
                    Dim tx = r.X + Theme.Dpi(46), tw = r.Right - tx - Theme.Dpi(10)
                    Gfx.Text(g, ReportService.TitleOf(k), Theme.BodyBold, If(sel, Color.White, Theme.Ink), New Rectangle(tx, r.Y + Theme.Dpi(10), tw, Theme.Dpi(22)))
                    Gfx.Paragraph(g, ReportService.DescriptionOf(k), Theme.Hint, If(sel, Theme.Mist, Theme.Slate), New Rectangle(tx, r.Y + Theme.Dpi(32), tw, Theme.Dpi(36)))
                Next
                Dim y = ListTop + _kinds.Count * (ItemH + Theme.Dpi(4)) + Theme.Dpi(14)
                Dim note = "Every report prints on A4 and exports to PDF, Excel and Word. None shows money: billing is handled by the studio's billing app."
                Gfx.Paragraph(g, note, Theme.Hint, Theme.Slate, New Rectangle(x, y, Width - x * 2, Theme.Dpi(60)))
            End Sub

        End Class

    End Class

End Namespace
