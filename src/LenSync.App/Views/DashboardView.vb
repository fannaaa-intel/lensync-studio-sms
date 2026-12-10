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

    ''' <summary>
    ''' Dashboard (v1.7, replaces Today, Availability and Calendar): the four KPI cards on top; the availability month
    ''' (<see cref="AvailabilityMonthControl"/>) on the left; on the right the Package and Extra time that set the
    ''' session length, then either
    '''   • before a day is picked: the upcoming Pending appointments (click one to slide its details in), or
    '''   • after a day is picked: that day's free times (<see cref="SlotChipBoard"/>), the picked-time card, Book this
    '''     time and Copy free times, and "← Back to appointments", which clears the day.
    ''' Every free time comes from <see cref="AvailabilityService"/>, the same rule the save runs, so a booked time is
    ''' never offered. Reloads after any save, cancel or reschedule (here or in another view), on F5, and every 60
    ''' seconds while no drawer is open (bookings from other PCs).
    ''' </summary>
    Public NotInheritable Class DashboardView
        Inherits ModuleView

        Private Const ReloadSeconds As Integer = 60

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly btnNewAppt As New LsButton With {.Text = "New appointment", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Add}
        Private ReadOnly kpiToday As New LsStatCard With {.Glyph = Glyphs.CalendarDay, .Label = "Today's sessions"}
        Private ReadOnly kpiPending As New LsStatCard With {.Glyph = Glyphs.Pending, .Label = "Pending sessions", .Note = "Today and tomorrow"}
        Private ReadOnly kpiWeek As New LsStatCard With {.Glyph = Glyphs.CalendarWeek, .Label = "This week's sessions"}
        Private ReadOnly kpiCancel As New LsStatCard With {.Glyph = Glyphs.Stats, .Label = "Cancelled", .Note = "Last 30 days"}

        ' Left: the month.
        Private ReadOnly capDay As LsText = Caption("Pick a day")
        Private ReadOnly calDays As New AvailabilityMonthControl()

        ' Right, always: the session length.
        Private ReadOnly capSession As LsText = Caption("Session")
        Private ReadOnly cboPackage As New LsSelect With {.LabelText = "Package", .Placeholder = "Choose a package"}
        Private ReadOnly cboExtra As New LsSelect With {.LabelText = "Extra time"}

        ' Right, before a day is picked: upcoming appointments.
        Private ReadOnly capList As LsText = Caption("Appointments · upcoming pending")
        Private ReadOnly pnlList As New LsCard With {.HasShadow = False}
        Private ReadOnly dgvUpcoming As New LsGrid With {.EmptyText = "No upcoming appointments. Pick a day to book one."}

        ' Right, after a day is picked: its free times.
        Private ReadOnly capTime As LsText = Caption("Free times")
        Private ReadOnly lnkBack As New LsLink With {.Text = "Back to appointments", .Glyph = Glyphs.Back}
        Private ReadOnly pnlTimes As New Panel With {.BackColor = Theme.White}
        Private ReadOnly sbTimes As New LsScrollBar()
        Private ReadOnly chpTimes As New SlotChipBoard()
        Private ReadOnly crdPicked As New PickedCard()
        Private ReadOnly btnBook As New LsButton With {.Text = "Book this time", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Forward, .GlyphAfter = True}
        Private ReadOnly btnCopy As New LsButton With {.Text = "Copy free times", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Copy}

        Private ReadOnly _detail As New AppointmentInspector With {.EmptyHint = "Click an appointment in the list to see it here."}
        Private ReadOnly _desk As AppointmentDesk
        Private ReadOnly tmrReload As New Timer With {.Interval = ReloadSeconds * 1000}
        Private _packages As New List(Of Package)
        Private _addons As New List(Of Addon)
        Private _start As DateTime?
        Private _filling As Boolean
        Private _loadingList As Boolean

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            Title = "Dashboard"
            AddHeaderAction(btnNewAppt)
            UseDetailPanel(_detail)
            _desk = New AppointmentDesk(svc, user, Me)

            pnlList.Padding = New Padding(Theme.Dpi(1))
            dgvUpcoming.Dock = DockStyle.Fill
            ' Two lines per row so all five fields fit the right column at 1280 × 720: date / time, client / package, status.
            dgvUpcoming.AddColumn("when", "Date · time", 34).MinimumWidth = Theme.Dpi(136)
            dgvUpcoming.AddColumn("client", "Client · package", 66)
            dgvUpcoming.AddColumn("status", "Status", 1).MinimumWidth = Theme.Dpi(112)
            dgvUpcoming.RowTemplate.Height = Theme.Dpi(54)
            pnlList.Controls.Add(dgvUpcoming)
            pnlTimes.Controls.Add(chpTimes)
            pnlTimes.Controls.Add(sbTimes)
            Body.Controls.AddRange(New Control() {kpiToday, kpiPending, kpiWeek, kpiCancel, capDay, calDays,
                                                  capSession, cboPackage, cboExtra,
                                                  capList, pnlList,
                                                  capTime, lnkBack, pnlTimes, crdPicked, btnBook, btnCopy})
            calDays.SelectedDate = Nothing

            AddHandler Body.Resize, Sub(s, e) LayoutBody()
            AddHandler btnNewAppt.Click, Sub(s, e) TryNewAppointment()
            AddHandler cboPackage.SelectionChanged, Sub(s, e) If Not _filling Then LengthChanged()
            AddHandler cboExtra.SelectionChanged, Sub(s, e) If Not _filling Then LengthChanged()
            AddHandler calDays.DayPicked, Sub(s, e) DayPicked()
            AddHandler calDays.MonthRequested, Sub(m) LoadMonth(m)
            AddHandler calDays.NextAvailableRequested, Sub(s, e) GoToNextFree()
            AddHandler lnkBack.Click, Sub(s, e) BackToAppointments()
            AddHandler chpTimes.TimePicked, Sub(s, e) TimePicked()
            AddHandler chpTimes.JumpRequested, Sub(d) GoToDay(d)
            AddHandler chpTimes.SizeChanged, Sub(s, e) FitScroll()
            AddHandler pnlTimes.Resize, Sub(s, e) FitChips()
            AddHandler sbTimes.ValueChanged, Sub(s, e) chpTimes.Top = -sbTimes.Value
            AddHandler chpTimes.MouseWheel, AddressOf WheelTimes
            AddHandler pnlTimes.MouseWheel, AddressOf WheelTimes
            AddHandler btnBook.Click, Sub(s, e) BookPicked()
            AddHandler btnCopy.Click, Sub(s, e) CopyFreeTimes()
            AddHandler dgvUpcoming.SelectionChanged, Sub(s, e)
                                                         If _loadingList Then Return
                                                         If dgvUpcoming.Focused AndAlso SelectedListId().HasValue Then OpenAppointment(SelectedListId().Value)
                                                     End Sub
            AddHandler dgvUpcoming.CellMouseClick, Sub(s, e) If e.RowIndex >= 0 AndAlso SelectedListId().HasValue Then OpenAppointment(SelectedListId().Value)
            AddHandler dgvUpcoming.CellPainting, AddressOf PaintListCell
            AddHandler _detail.ActionRequested, Sub(a) _desk.Run(a, _detail.Detail)
            AddHandler _detail.SlipRequested, Sub(id) _desk.PrintSlip(id)
            AddHandler _detail.CopyRequested, Sub(id) _desk.CopyConfirmation(id)
            AddHandler _detail.OpenRequested, Sub(id) OpenAppointment(id)
            AddHandler _desk.Changed, Sub(id) AfterChange(id)
            AddHandler tmrReload.Tick, Sub(s, e) AutoReload()

            ShowMode()
            LoadLists()
            LoadAll()
            tmrReload.Start()
        End Sub

        Private Shared Function Caption(text As String) As LsText
            Return New LsText With {.Text = text.ToUpperInvariant(), .Font = Theme.Caption, .ForeColor = Theme.Slate}
        End Function

        Protected Overrides ReadOnly Property RefreshOnScheduleChange As Boolean
            Get
                Return True
            End Get
        End Property

        ''' <summary>F5 and change notices from other views: packages too (they may have changed in Services).</summary>
        Public Overrides Sub RefreshView()
            LoadLists()
            LoadAll()
        End Sub

        ''' <summary>Ctrl+N and New appointment: books the picked time, or opens the drawer with the chosen package.</summary>
        Public Overrides Function TryNewAppointment() As Boolean
            Dim p = SelectedPackage()
            _desk.NewAppointment(_start, If(p Is Nothing, CType(Nothing, Integer?), p.PackageId), Choices())
            Return True
        End Function

        ''' <summary>A day is picked: the right column shows its free times instead of the appointment list.</summary>
        Private ReadOnly Property DayMode As Boolean
            Get
                Return calDays.SelectedDate.HasValue
            End Get
        End Property

        ' ---------------------------------------------------------------- layout
        Private Sub ShowMode()
            Dim dayMode = Me.DayMode
            capList.Visible = Not dayMode
            pnlList.Visible = Not dayMode
            For Each c In New Control() {capTime, lnkBack, pnlTimes, crdPicked, btnBook, btnCopy}
                c.Visible = dayMode
            Next
            LayoutBody()
        End Sub

        Private Sub LayoutBody()
            Dim w = Body.ClientSize.Width, h = Body.ClientSize.Height
            If w <= 0 OrElse h <= 0 Then Return
            ' KPI cards.
            Dim gap = Theme.Dpi(12)
            Dim cardH = Theme.Dpi(84)
            Dim cw = (w - gap * 3) \ 4
            Dim cards = {kpiToday, kpiPending, kpiWeek, kpiCancel}
            For i = 0 To 3
                cards(i).Bounds = New Rectangle(i * (cw + gap), 0, If(i = 3, w - 3 * (cw + gap), cw), cardH)
            Next
            Dim top = cardH + Theme.Dpi(20)

            ' Two columns under the cards.
            Dim gapCols = Theme.Dpi(28)
            Dim rightW = Math.Max(Theme.Dpi(360), Math.Min(Theme.Dpi(600), CInt(w * 0.42)))
            Dim leftW = Math.Max(Theme.Dpi(400), w - rightW - gapCols)
            Dim xR = leftW + gapCols

            capDay.Bounds = New Rectangle(0, top, leftW, Theme.Dpi(22))
            calDays.Width = leftW
            FitMonth()
            calDays.Location = New Point(0, top + Theme.Dpi(26))

            Dim y = top
            capSession.Bounds = New Rectangle(xR, y, rightW, Theme.Dpi(22)) : y += Theme.Dpi(26)
            Dim gapS = Theme.Dpi(12)
            Dim pkgW = (rightW - gapS) * 3 \ 5
            cboPackage.Bounds = New Rectangle(xR, y, pkgW, cboPackage.PreferredFieldHeight())
            cboExtra.Bounds = New Rectangle(xR + pkgW + gapS, y, rightW - pkgW - gapS, cboExtra.PreferredFieldHeight())
            y += cboPackage.Height + Theme.Dpi(16)
            Dim bottom = h - Theme.Dpi(12)

            ' Appointments list.
            capList.Bounds = New Rectangle(xR, y, rightW, Theme.Dpi(22))
            pnlList.Bounds = New Rectangle(xR, y + Theme.Dpi(28), rightW, Math.Max(Theme.Dpi(120), bottom - y - Theme.Dpi(28)))

            ' Free times of the picked day.
            capTime.Bounds = New Rectangle(xR, y, rightW \ 2, Theme.Dpi(22))
            lnkBack.Location = New Point(xR + rightW - lnkBack.Width, y - Theme.Dpi(1))
            y += Theme.Dpi(28)
            Dim btnH = Theme.Dpi(Theme.ButtonHeight)
            Dim gapB = Theme.Dpi(10)
            Dim bw = (rightW - gapB) \ 2
            btnCopy.Bounds = New Rectangle(xR, bottom - btnH, bw, btnH)
            btnBook.Bounds = New Rectangle(xR + bw + gapB, bottom - btnH, rightW - bw - gapB, btnH)
            crdPicked.Bounds = New Rectangle(xR, btnBook.Top - Theme.Dpi(10) - Theme.Dpi(66), rightW, Theme.Dpi(66))
            pnlTimes.Bounds = New Rectangle(xR, y, rightW, Math.Max(Theme.Dpi(80), crdPicked.Top - Theme.Dpi(12) - y))
            FitChips()
        End Sub

        ''' <summary>Day cells grow with the window (52–96 px at 96 dpi) so the month fills the space under the cards.</summary>
        Private Sub FitMonth()
            Dim avail = Body.ClientSize.Height - (Theme.Dpi(84) + Theme.Dpi(20)) - Theme.Dpi(26) - Theme.Dpi(12)
            Dim cell = (avail - calDays.ChromeHeight()) \ Math.Max(1, calDays.WeekRows)
            calDays.CellHeight = Math.Max(Theme.Dpi(52), Math.Min(Theme.Dpi(96), cell))
        End Sub

        Private Sub FitChips()
            Dim viewW = pnlTimes.ClientSize.Width, viewH = pnlTimes.ClientSize.Height
            If viewW <= 0 OrElse viewH <= 0 Then Return
            If chpTimes.Width <> viewW Then chpTimes.Width = viewW
            If chpTimes.Height > viewH Then chpTimes.Width = viewW - sbTimes.Width - Theme.Dpi(6)
            FitScroll()
        End Sub

        Private Sub FitScroll()
            Dim viewW = pnlTimes.ClientSize.Width, viewH = Math.Max(1, pnlTimes.ClientSize.Height)
            sbTimes.Maximum = chpTimes.Height
            sbTimes.LargeChange = viewH
            sbTimes.Bounds = New Rectangle(viewW - sbTimes.Width, 0, sbTimes.Width, viewH)
            sbTimes.Visible = sbTimes.IsNeeded
            sbTimes.BringToFront()
            chpTimes.Location = New Point(0, -sbTimes.Value)
        End Sub

        Private Sub WheelTimes(sender As Object, e As MouseEventArgs)
            If Not sbTimes.IsNeeded Then Return
            sbTimes.Value -= e.Delta * Theme.Dpi(72) \ 120
            Dim h = TryCast(e, HandledMouseEventArgs)
            If h IsNot Nothing Then h.Handled = True
        End Sub

        ' ---------------------------------------------------------------- data
        ''' <summary>KPIs, the month, the picked day and the appointment list, keeping every selection.</summary>
        Private Sub LoadAll()
            LoadHeader()
            LoadMonth(calDays.Month)
            LoadUpcoming()
            If IsDetailOpen AndAlso _detail.Detail IsNot Nothing Then ShowDetail(_detail.Detail.AppointmentId)
        End Sub

        ''' <summary>Every 60 s while this view is shown and no drawer is open: bookings made on other PCs appear.</summary>
        Private Sub AutoReload()
            If Parent Is Nothing OrElse Not Visible OrElse _desk.IsDrawerOpen Then Return
            LoadAll()
        End Sub

        Private Sub LoadHeader()
            Dim today = Clock.Today
            Dim day As ScheduleDay = Nothing, k As FrontDeskKpis = Nothing
            If Not TryRun(Sub()
                              day = Svc.FrontDesk.GetDay(today)
                              k = Svc.FrontDesk.GetKpis()
                          End Sub, "The dashboard couldn't load.") Then Return
            Subtitle = today.ToString(Theme.LongDateFormat, _en) & " · " &
                       If(day.IsClosed, "Closed: " & day.ClosedReason,
                          $"Open {today.Add(day.OpensAt.Value).ToString(Theme.TimeFormat, _en)} – {today.Add(day.ClosesAt.Value).ToString(Theme.TimeFormat, _en)}")
            kpiToday.Value = k.TodaySessions.ToString()
            kpiToday.Note = If(day.Items.Count = 0, "None booked", $"{day.Items.Where(Function(a) a.Status = AppointmentStatus.Completed).Count()} completed")
            kpiPending.Value = k.PendingConfirmations.ToString()
            kpiPending.Emphasis = k.PendingConfirmations > 0
            kpiWeek.Value = k.WeekSessions.ToString()
            Dim monday = FrontDeskService.WeekStart(today)
            kpiWeek.Note = $"{monday.ToString("MMM d", _en)} – {monday.AddDays(6).ToString("MMM d", _en)}"
            kpiCancel.Value = k.CancelledLast30.ToString()
            kpiCancel.Note = If(k.CancelledLast30 = 1, "Appointment · last 30 days", "Appointments · last 30 days")
        End Sub

        Private Sub LoadLists()
            Dim keepPkg = cboPackage.SelectedValue
            Dim keepExtra = cboExtra.SelectedValue
            Try
                _packages = Svc.Appointments.ListPackages()
                _addons = Svc.Appointments.ListAddons()
            Catch ex As Exception
                AppLog.Error("The package list couldn't load.", ex)
                LsDialog.Error(FindForm(), "The package list couldn't load.", "Check that MySQL is running in XAMPP, then press F5.")
                Return
            End Try
            _filling = True
            Try
                cboPackage.Items.Clear()
                For Each p In _packages
                    cboPackage.Items.Add(New LsSelectItem($"{p.Name} ({p.DurationMin} min)", p.PackageId))
                Next
                cboExtra.Items.Clear()
                cboExtra.Items.Add(New LsSelectItem("None", Nothing))
                For Each a In _addons.Where(Function(x) x.ExtraMin > 0).OrderBy(Function(x) x.ExtraMin)
                    cboExtra.Items.Add(New LsSelectItem($"+{a.ExtraMin} min", a.AddonId))
                Next
                cboPackage.SelectedIndex = -1
                If keepPkg IsNot Nothing Then cboPackage.SelectValue(keepPkg)
                If cboPackage.SelectedIndex < 0 AndAlso cboPackage.Items.Count > 0 Then cboPackage.SelectedIndex = 0
                cboExtra.SelectedIndex = -1
                cboExtra.SelectValue(keepExtra)
                If cboExtra.SelectedIndex < 0 Then cboExtra.SelectedIndex = 0
            Finally
                _filling = False
            End Try
            cboPackage.Invalidate()
            cboExtra.Invalidate()
        End Sub

        Private Function SelectedPackage() As Package
            Dim id = cboPackage.SelectedValue
            If id Is Nothing Then Return Nothing
            Return _packages.FirstOrDefault(Function(p) p.PackageId = CInt(id))
        End Function

        Private Function Choices() As List(Of AddonChoice)
            Dim list As New List(Of AddonChoice)
            If cboExtra.SelectedValue IsNot Nothing Then list.Add(New AddonChoice With {.AddonId = CInt(cboExtra.SelectedValue), .Qty = 1})
            Return list
        End Function

        Private Function CurrentQuote() As Quote
            Dim p = SelectedPackage()
            If p Is Nothing Then Return Nothing
            Return AppointmentService.ComputeQuote(p, _addons, Choices())
        End Function

        ''' <summary>"Family / Barkada" or "Family / Barkada + Additional 10 minutes" for the line above the times.</summary>
        Private Function SessionName() As String
            Dim q = CurrentQuote()
            If q Is Nothing Then Return String.Empty
            Return q.PackageName & If(q.Lines.Count > 0, " + " & q.Lines(0).Name, "")
        End Function

        Private Sub LengthChanged()
            _start = Nothing
            LoadMonth(calDays.Month)
        End Sub

        Private Sub LoadMonth(month As DateTime)
            Dim q = CurrentQuote()
            calDays.ShowLoading(month)
            FitMonth()
            If q Is Nothing Then
                chpTimes.ShowHint(If(_packages.Count = 0, "No packages are offered yet. Add one in Services.", "Choose a package first. Its length decides which times fit."))
                UpdatePicked()
                Return
            End If
            Dim m As MonthAvailability = Nothing
            If Not TryRun(Sub() m = Svc.Availability.GetMonth(month, q.DurationMin), "Free times couldn't load.") Then Return
            calDays.SetData(m)
            FitMonth()
            ShowSelectedDay()
        End Sub

        Private Sub ShowSelectedDay()
            Dim q = CurrentQuote()
            Dim day = calDays.SelectedDay
            Dim shownBefore = If(chpTimes.Day Is Nothing, Date.MinValue, chpTimes.Day.Date)
            capTime.Text = If(calDays.SelectedDate.HasValue, "FREE TIMES · " & calDays.SelectedDate.Value.ToString("MMM d, yyyy", _en).ToUpperInvariant(), "FREE TIMES")
            If q Is Nothing Then
                chpTimes.ShowHint("Choose a package first. Its length decides which times fit.")
            ElseIf day Is Nothing Then
                chpTimes.ShowHint(If(calDays.SelectedDate.HasValue, "That day is in another month. Use ◀ ▶ or pick a day here.", "Pick a day on the calendar. Each day says how many times are left."))
            Else
                Dim nextFree As DateTime? = Nothing
                If day.FreeCount = 0 AndAlso day.State <> DayState.Past Then
                    Try
                        Dim n = Svc.Availability.NextAvailableDay(day.Date.AddDays(1), q.DurationMin)
                        If n IsNot Nothing Then nextFree = n.Date
                    Catch ex As Exception
                        AppLog.Error("Next free day lookup failed.", ex)
                    End Try
                End If
                chpTimes.ShowDay(day, SessionName(), nextFree)
                ' A picked time that was booked meanwhile (here or on another PC) is no longer offered: drop it.
                chpTimes.SelectStart(_start)
                If _start.HasValue AndAlso chpTimes.SelectedChip Is Nothing Then _start = Nothing
            End If
            FitChips()
            If day Is Nothing OrElse day.Date <> shownBefore Then sbTimes.Value = 0
            UpdatePicked()
        End Sub

        ''' <summary>Upcoming Pending bookings, earliest first. The selected row stays selected across reloads.</summary>
        Private Sub LoadUpcoming()
            Dim items As List(Of AppointmentListItem) = Nothing
            If Not TryRun(Sub() items = Svc.Appointments.Search(String.Empty, AppointmentPeriod.Upcoming, {AppointmentStatus.Pending}),
                          "The appointment list couldn't load.") Then Return
            Dim keep = SelectedListId()
            If IsDetailOpen AndAlso _detail.Detail IsNot Nothing Then keep = _detail.Detail.AppointmentId
            _loadingList = True
            Try
                dgvUpcoming.Rows.Clear()
                For Each a In items
                    Dim i = dgvUpcoming.Rows.Add(
                        a.StartAt.ToString("ddd, MMM d, yyyy", _en) & " · " & a.StartAt.ToString(Theme.TimeFormat, _en),
                        a.ClientName & " · " & a.PackageName,
                        StatusCodes.Display(a.Status))
                    dgvUpcoming.Rows(i).Tag = a
                Next
                dgvUpcoming.ClearSelection()
                If keep.HasValue Then dgvUpcoming.SelectWhere(Function(o) DirectCast(o, AppointmentListItem).AppointmentId = keep.Value)
            Finally
                _loadingList = False
            End Try
            capList.Text = If(items.Count = 0, "APPOINTMENTS · UPCOMING PENDING", $"APPOINTMENTS · UPCOMING PENDING · {items.Count}")
        End Sub

        Private Function SelectedListId() As Integer?
            Dim item = TryCast(dgvUpcoming.SelectedItem, AppointmentListItem)
            Return If(item Is Nothing, CType(Nothing, Integer?), item.AppointmentId)
        End Function

        ''' <summary>
        ''' Paints the list's cells: "when" = date (with year) over the time, "client" = name (bold) over the package,
        ''' "status" = the status pill. The cell values stay plain text for copying and screen readers.
        ''' </summary>
        Private Sub PaintListCell(sender As Object, e As DataGridViewCellPaintingEventArgs)
            If e.RowIndex < 0 OrElse e.ColumnIndex < 0 Then Return
            Dim item = TryCast(dgvUpcoming.Rows(e.RowIndex).Tag, AppointmentListItem)
            If item Is Nothing Then Return
            Dim selected = (e.State And DataGridViewElementStates.Selected) <> 0
            e.PaintBackground(e.CellBounds, selected)
            Dim g = e.Graphics
            Gfx.HighQuality(g)
            Dim b = e.CellBounds
            Dim pad = Theme.Dpi(12)
            Dim name = dgvUpcoming.Columns(e.ColumnIndex).Name
            If name = "status" Then
                Dim w = LsPill.StatusWidth(item.Status)
                Dim h = Theme.Dpi(24)
                LsPill.DrawStatus(g, New RectangleF(b.Left + Theme.Dpi(10), b.Top + (b.Height - h) / 2.0F, w, h), item.Status)
            Else
                Dim line1 = If(name = "when", item.StartAt.ToString("ddd, MMM d, yyyy", _en), item.ClientName)
                Dim line2 = If(name = "when", item.StartAt.ToString(Theme.TimeFormat, _en), item.PackageName)
                Dim fore1 = If(selected, dgvUpcoming.DefaultCellStyle.SelectionForeColor, Theme.Ink)
                Dim fore2 = If(selected, dgvUpcoming.DefaultCellStyle.SelectionForeColor, Theme.Slate)
                Dim mid = b.Top + b.Height \ 2
                Gfx.Text(g, line1, If(name = "client", Theme.BodyBold, Theme.Label), fore1, New Rectangle(b.Left + pad, mid - Theme.Dpi(21), b.Width - pad * 2, Theme.Dpi(21)))
                Gfx.Text(g, line2, Theme.Small, fore2, New Rectangle(b.Left + pad, mid, b.Width - pad * 2, Theme.Dpi(20)))
            End If
            e.Handled = True
        End Sub

        ' ---------------------------------------------------------------- day and time
        Private Sub DayPicked()
            If _start.HasValue AndAlso calDays.SelectedDate.HasValue AndAlso _start.Value.Date <> calDays.SelectedDate.Value Then _start = Nothing
            ShowMode()
            ShowSelectedDay()
        End Sub

        ''' <summary>"← Back to appointments": clears the day and the picked time, and shows the list again.</summary>
        Private Sub BackToAppointments()
            calDays.SelectedDate = Nothing
            _start = Nothing
            ShowMode()
            UpdatePicked()
            LoadUpcoming()
        End Sub

        Private Sub TimePicked()
            Dim c = chpTimes.SelectedChip
            _start = If(c Is Nothing, CType(Nothing, DateTime?), c.StartAt)
            UpdatePicked()
        End Sub

        Private Sub GoToDay(d As DateTime)
            calDays.SelectedDate = d
            _start = Nothing
            ShowMode()
            If d.Month <> calDays.Month.Month OrElse d.Year <> calDays.Month.Year Then
                LoadMonth(d)
            Else
                ShowSelectedDay()
            End If
        End Sub

        Private Sub GoToNextFree()
            Dim q = CurrentQuote()
            If q Is Nothing Then
                Toast("Choose a package first. Its length decides which times fit.", LsToastKind.Warning)
                Return
            End If
            Dim from = If(calDays.SelectedDate.HasValue, calDays.SelectedDate.Value.AddDays(1), Clock.Today)
            Dim n As DayAvailability = Nothing
            If Not TryRun(Sub() n = Svc.Availability.NextAvailableDay(from, q.DurationMin), "The next free day couldn't be found.") Then Return
            If n Is Nothing Then
                LsDialog.Info(FindForm(), $"No free time for {q.DurationMin} minutes in the next six months.", "Check the business hours and closed dates in Settings.")
                Return
            End If
            GoToDay(n.Date)
        End Sub

        Private Sub UpdatePicked()
            Dim q = CurrentQuote()
            If _start.HasValue AndAlso q IsNot Nothing Then
                Dim e = _start.Value.AddMinutes(q.DurationMin)
                crdPicked.SetText($"{_start.Value.ToString("ddd, MMM d, yyyy", _en)} · {_start.Value.ToString("h:mm", _en)} – {e.ToString("h:mm tt", _en)}",
                                  $"{SessionName()} · {q.DurationMin} min", True)
            ElseIf q IsNot Nothing Then
                crdPicked.SetText("No time picked yet", $"{SessionName()} · {q.DurationMin} min. Pick a time above.", False)
            Else
                crdPicked.SetText("No time picked yet", "Choose a package to see which times fit.", False)
            End If
            btnBook.Enabled = _start.HasValue AndAlso q IsNot Nothing
            Dim day = calDays.SelectedDay
            btnCopy.Enabled = q IsNot Nothing AndAlso day IsNot Nothing AndAlso day.State <> DayState.Past
        End Sub

        ' ---------------------------------------------------------------- actions
        Private Sub BookPicked()
            Dim p = SelectedPackage()
            If p Is Nothing OrElse Not _start.HasValue Then Return
            _desk.NewAppointment(_start, p.PackageId, Choices())
        End Sub

        Private Sub CopyFreeTimes()
            Dim day = calDays.SelectedDay
            If day Is Nothing OrElse CurrentQuote() Is Nothing Then
                Toast("Pick a day first.", LsToastKind.Warning)
                Return
            End If
            Dim text = AvailabilityService.CopyText(day, SessionName())
            If AppointmentDesk.CopyToClipboard(text) Then
                Toast(If(day.Chips.Count > 0, $"{day.Chips.Count} free time{If(day.Chips.Count = 1, "", "s")} copied. Paste them into Messenger or SMS.",
                         "Copied. The message says the day has no free time."))
            End If
        End Sub

        Private Sub OpenAppointment(id As Integer)
            ShowDetail(id)
            OpenDetail()
        End Sub

        Private Sub ShowDetail(id As Integer)
            Dim d As AppointmentDetail = Nothing
            If Not TryRun(Sub() d = Svc.Appointments.GetDetail(id), "The appointment's details couldn't load.") Then Return
            _detail.ShowDetail(d, Svc.Appointments.AllowedActions(d))
        End Sub

        Protected Overrides Sub CloseDetail()
            dgvUpcoming.ClearSelection()
            MyBase.CloseDetail()
        End Sub

        ''' <summary>After a booking, cancel, completion or reschedule made here: the booked time disappears from the free times.</summary>
        Private Sub AfterChange(id As Integer)
            _start = Nothing
            LoadAll()
            If IsDetailOpen Then ShowDetail(id)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                tmrReload.Dispose()
                _desk.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

        ''' <summary>The session a picked time would make ("Sat, Dec 12, 2026 · 2:15 – 2:45 PM"). Viewfinder brackets once picked.</summary>
        Private NotInheritable Class PickedCard
            Inherits Control

            Private _title As String = String.Empty
            Private _detail As String = String.Empty
            Private _picked As Boolean

            Public Sub New()
                SetStyle(ControlStyles.AllPaintingInWmPaint Or ControlStyles.OptimizedDoubleBuffer Or ControlStyles.ResizeRedraw Or ControlStyles.UserPaint, True)
                BackColor = Theme.Snow
            End Sub

            Public Sub SetText(title As String, detail As String, picked As Boolean)
                _title = title
                _detail = detail
                _picked = picked
                Invalidate()
            End Sub

            Protected Overrides Sub OnPaint(e As PaintEventArgs)
                Dim g = e.Graphics
                Gfx.HighQuality(g)
                g.Clear(If(Parent IsNot Nothing, Parent.BackColor, Theme.Snow))
                Dim r As New RectangleF(0, 0, Width - 1, Height - 1)
                Gfx.FillRounded(g, Theme.White, r, Theme.DpiF(Theme.RadiusSmall))
                Gfx.DrawRounded(g, If(_picked, Theme.Ink, Theme.Mist), r, Theme.DpiF(Theme.RadiusSmall), Theme.DpiF(If(_picked, 1.5F, 1.0F)))
                If _picked Then Gfx.Viewfinder(g, New RectangleF(Theme.DpiF(5), Theme.DpiF(5), Width - Theme.DpiF(11), Height - Theme.DpiF(11)), Theme.Ink, Theme.DpiF(9), Theme.DpiF(1.5F))
                Dim x = Theme.Dpi(18)
                Gfx.Glyph(g, Glyphs.Clock, 13.0F, If(_picked, Theme.Ink, Theme.Silver), New Rectangle(x, 0, Theme.Dpi(24), Height))
                Dim tx = x + Theme.Dpi(36), tw = Width - tx - Theme.Dpi(14)
                Gfx.Text(g, _title, Theme.TitleSmall, If(_picked, Theme.Ink, Theme.Slate), New Rectangle(tx, Theme.Dpi(12), tw, Theme.Dpi(28)))
                Gfx.Text(g, _detail, Theme.Small, Theme.Charcoal, New Rectangle(tx, Theme.Dpi(42), tw, Theme.Dpi(20)))
            End Sub

        End Class

    End Class

End Namespace
