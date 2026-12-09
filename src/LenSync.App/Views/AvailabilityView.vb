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
    ''' Availability (PLAN.md §6.5A, the adviser's recommendation), full size: "1 Pick a day → 2 Pick a time" for the
    ''' package (and extra time) a client asks about. The month says in words how many start times are left; the
    ''' time list offers only bookable times. Book this time opens the booking drawer with the day, time, package
    ''' and extra time filled in; Copy free times puts a ready-to-paste list on the clipboard; Next available day
    ''' jumps ahead. Every number comes from <see cref="AvailabilityService"/>, the same rule the save runs.
    ''' </summary>
    Public NotInheritable Class AvailabilityView
        Inherits ModuleView

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly capDay As LsText = Caption("1  Pick a day")
        Private ReadOnly calDays As New AvailabilityMonthControl()
        Private ReadOnly capSession As LsText = Caption("Session")
        Private ReadOnly cboPackage As New LsSelect With {.LabelText = "Package", .Placeholder = "Choose a package"}
        Private ReadOnly cboExtra As New LsSelect With {.LabelText = "Extra time"}
        Private ReadOnly capTime As LsText = Caption("2  Pick a time")
        Private ReadOnly pnlTimes As New Panel With {.BackColor = Theme.White}
        Private ReadOnly sbTimes As New LsScrollBar()
        Private ReadOnly chpTimes As New SlotChipBoard()
        Private ReadOnly crdPicked As New PickedCard()
        Private ReadOnly btnBook As New LsButton With {.Text = "Book this time", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Forward, .GlyphAfter = True}
        Private ReadOnly btnCopy As New LsButton With {.Text = "Copy free times", .Kind = LsButtonKind.Secondary, .Glyph = Glyphs.Copy}
        Private ReadOnly _desk As AppointmentDesk
        Private _packages As New List(Of Package)
        Private _addons As New List(Of Addon)
        Private _start As DateTime?
        Private _filling As Boolean

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            Title = "Availability"
            Subtitle = "Answer ""are you free on…?"" in two clicks."
            _desk = New AppointmentDesk(svc, user, Me)

            pnlTimes.Controls.Add(chpTimes)
            pnlTimes.Controls.Add(sbTimes)
            Body.Controls.AddRange(New Control() {capDay, calDays, capSession, cboPackage, cboExtra, capTime, pnlTimes, crdPicked, btnBook, btnCopy})
            calDays.SelectedDate = Clock.Today

            AddHandler Body.Resize, Sub(s, e) LayoutBody()
            AddHandler cboPackage.SelectionChanged, Sub(s, e) If Not _filling Then LengthChanged()
            AddHandler cboExtra.SelectionChanged, Sub(s, e) If Not _filling Then LengthChanged()
            AddHandler calDays.DayPicked, Sub(s, e) DayPicked()
            AddHandler calDays.MonthRequested, Sub(m) LoadMonth(m)
            AddHandler calDays.NextAvailableRequested, Sub(s, e) GoToNextFree()
            AddHandler chpTimes.TimePicked, Sub(s, e) TimePicked()
            AddHandler chpTimes.JumpRequested, Sub(d) GoToDay(d)
            AddHandler chpTimes.SizeChanged, Sub(s, e) FitScroll()
            AddHandler pnlTimes.Resize, Sub(s, e) FitChips()
            AddHandler sbTimes.ValueChanged, Sub(s, e) chpTimes.Top = -sbTimes.Value
            AddHandler chpTimes.MouseWheel, AddressOf WheelTimes
            AddHandler pnlTimes.MouseWheel, AddressOf WheelTimes
            AddHandler btnBook.Click, Sub(s, e) BookPicked()
            AddHandler btnCopy.Click, Sub(s, e) CopyFreeTimes()
            AddHandler _desk.Changed, Sub(id) AfterBooking()

            LoadLists()
            LoadMonth(calDays.Month)
        End Sub

        Private Shared Function Caption(text As String) As LsText
            Return New LsText With {.Text = text.ToUpperInvariant(), .Font = Theme.Caption, .ForeColor = Theme.Slate}
        End Function

        Protected Overrides ReadOnly Property RefreshOnScheduleChange As Boolean
            Get
                Return True
            End Get
        End Property

        Public Overrides Sub RefreshView()
            LoadLists()
            LoadMonth(calDays.Month)
        End Sub

        ''' <summary>Ctrl+N books the picked time (or opens the drawer with the package when no time is picked).</summary>
        Public Overrides Function TryNewAppointment() As Boolean
            Dim p = SelectedPackage()
            _desk.NewAppointment(_start, If(p Is Nothing, CType(Nothing, Integer?), p.PackageId), Choices())
            Return True
        End Function

        ' ---------------------------------------------------------------- layout
        Private Sub LayoutBody()
            Dim w = Body.ClientSize.Width, h = Body.ClientSize.Height
            If w <= 0 OrElse h <= 0 Then Return
            Dim gapCols = Theme.Dpi(28)
            Dim rightW = Math.Max(Theme.Dpi(344), Math.Min(Theme.Dpi(460), CInt(w * 0.38)))
            Dim leftW = Math.Max(Theme.Dpi(420), w - rightW - gapCols)
            Dim xR = leftW + gapCols

            ' Left: the month, as tall as the body allows.
            capDay.Bounds = New Rectangle(0, 0, leftW, Theme.Dpi(22))
            calDays.Width = leftW
            FitMonth()
            calDays.Location = New Point(0, Theme.Dpi(26))

            ' Right: session, then the times (scrolling), then the pick and the buttons pinned at the bottom.
            Dim y = 0
            capSession.Bounds = New Rectangle(xR, y, rightW, Theme.Dpi(22)) : y += Theme.Dpi(26)
            ' Package and extra time side by side, so the time list keeps its room on 720-pixel screens.
            Dim gapS = Theme.Dpi(12)
            Dim pkgW = (rightW - gapS) * 3 \ 5
            cboPackage.Bounds = New Rectangle(xR, y, pkgW, cboPackage.PreferredFieldHeight())
            cboExtra.Bounds = New Rectangle(xR + pkgW + gapS, y, rightW - pkgW - gapS, cboExtra.PreferredFieldHeight())
            y += cboPackage.Height + Theme.Dpi(16)
            capTime.Bounds = New Rectangle(xR, y, rightW, Theme.Dpi(22)) : y += Theme.Dpi(28)
            Dim btnH = Theme.Dpi(Theme.ButtonHeight)
            Dim bottom = h - Theme.Dpi(4)
            Dim gapB = Theme.Dpi(10)
            Dim bw = (rightW - gapB) \ 2
            btnCopy.Bounds = New Rectangle(xR, bottom - btnH, bw, btnH)
            btnBook.Bounds = New Rectangle(xR + bw + gapB, bottom - btnH, rightW - bw - gapB, btnH)
            crdPicked.Bounds = New Rectangle(xR, btnBook.Top - Theme.Dpi(10) - Theme.Dpi(66), rightW, Theme.Dpi(66))
            pnlTimes.Bounds = New Rectangle(xR, y, rightW, Math.Max(Theme.Dpi(80), crdPicked.Top - Theme.Dpi(12) - y))
            FitChips()
        End Sub

        ''' <summary>Day cells grow with the window (56–104 px at 96 dpi) so the month fills the left column.</summary>
        Private Sub FitMonth()
            Dim avail = Body.ClientSize.Height - Theme.Dpi(26) - Theme.Dpi(4)
            Dim cell = (avail - calDays.ChromeHeight()) \ Math.Max(1, calDays.WeekRows)
            calDays.CellHeight = Math.Max(Theme.Dpi(56), Math.Min(Theme.Dpi(104), cell))
        End Sub

        ''' <summary>The times use the full column width; only when they overflow do they give up a narrow lane
        ''' to the kit's thin scrollbar (no grey Windows bar, no empty strip on the right).</summary>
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
                chpTimes.SelectStart(_start)
                If _start.HasValue AndAlso chpTimes.SelectedChip Is Nothing Then _start = Nothing
            End If
            FitChips()
            ' A new day starts at the top of its times.
            If day Is Nothing OrElse day.Date <> shownBefore Then sbTimes.Value = 0
            UpdatePicked()
        End Sub

        Private Sub DayPicked()
            If _start.HasValue AndAlso calDays.SelectedDate.HasValue AndAlso _start.Value.Date <> calDays.SelectedDate.Value Then _start = Nothing
            ShowSelectedDay()
        End Sub

        Private Sub TimePicked()
            Dim c = chpTimes.SelectedChip
            _start = If(c Is Nothing, CType(Nothing, DateTime?), c.StartAt)
            UpdatePicked()
        End Sub

        Private Sub GoToDay(d As DateTime)
            calDays.SelectedDate = d
            _start = Nothing
            If d.Month <> calDays.Month.Month OrElse d.Year <> calDays.Month.Year Then
                LoadMonth(d)
            Else
                ShowSelectedDay()
            End If
        End Sub

        Private Sub GoToNextFree()
            Dim q = CurrentQuote()
            If q Is Nothing Then
                chpTimes.ShowHint("Choose a package first. Its length decides which times fit.")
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
                crdPicked.SetText($"{_start.Value.ToString("ddd, MMM d", _en)} · {_start.Value.ToString("h:mm", _en)} – {e.ToString("h:mm tt", _en)}",
                                  $"{SessionName()} · {q.DurationMin} min", True)
            ElseIf q IsNot Nothing Then
                crdPicked.SetText("No time picked yet", $"{SessionName()} · {q.DurationMin} min. Pick a day, then a time.", False)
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

        Private Sub AfterBooking()
            ' The time just booked is gone from the calendar.
            _start = Nothing
            LoadMonth(calDays.Month)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                _desk.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

        ''' <summary>The session a picked time would make ("Sat, Dec 12 · 2:15 – 2:45 PM"). Viewfinder brackets once picked.</summary>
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
