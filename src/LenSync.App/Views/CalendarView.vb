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
    ''' Bookings calendar (PLAN.md §6.5): a month grid with the number of sessions and a busy level per day, and a
    ''' week view (Monday to Sunday) on the same timeline as Today. Click a day in the month to open its week;
    ''' in the week, click a session to open it in the inspector or a free quarter hour to book there.
    ''' </summary>
    Public NotInheritable Class CalendarView
        Inherits ModuleView

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly btnNewAppt As New LsButton With {.Text = "New appointment", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Add}
        Private ReadOnly btnPrev As New LsButton With {.Kind = LsButtonKind.Secondary, .Glyph = Glyphs.ChevronLeft, .Text = String.Empty}
        Private ReadOnly btnToday As New LsButton With {.Kind = LsButtonKind.Secondary, .Text = "Today"}
        Private ReadOnly btnNext As New LsButton With {.Kind = LsButtonKind.Secondary, .Glyph = Glyphs.ChevronRight, .Text = String.Empty}
        Private ReadOnly lblRange As New LsText With {.Font = Theme.TitleSmall, .ForeColor = Theme.Ink}
        Private ReadOnly tabMode As New LsTabs()
        Private ReadOnly grdMonth As New MonthGridControl()
        Private ReadOnly tlWeek As New TimelineControl With {.MinPixelsPerMinute = 1.6F, .EmptyText = String.Empty}
        Private ReadOnly _detail As New AppointmentInspector With {
            .EmptyHint = "Month: click a day to open its week. Week: click a session to see it here, or a free time to book it."}
        Private ReadOnly _desk As AppointmentDesk
        Private _anchor As DateTime
        Private _switching As Boolean

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            Title = "Calendar"
            Subtitle = "How busy each day is, and every session in its time slot."
            AddHeaderAction(btnNewAppt)
            UseDetailPanel(_detail)
            _desk = New AppointmentDesk(svc, user, Me)
            _anchor = Clock.Today

            tabMode.AddTab("month", "Month")
            tabMode.AddTab("week", "Week")
            btnPrev.Width = Theme.Dpi(44)
            btnNext.Width = Theme.Dpi(44)
            btnToday.Width = btnToday.PreferredWidth() - Theme.Dpi(24)
            lblRange.TextAlign = ContentAlignment.MiddleLeft
            Body.Controls.AddRange(New Control() {btnPrev, btnToday, btnNext, lblRange, tabMode, grdMonth, tlWeek})

            AddHandler Body.Resize, Sub(s, e) LayoutBody()
            AddHandler btnNewAppt.Click, Sub(s, e) _desk.NewAppointment()
            AddHandler btnPrev.Click, Sub(s, e) Shift(-1)
            AddHandler btnNext.Click, Sub(s, e) Shift(1)
            AddHandler btnToday.Click, Sub(s, e)
                                           _anchor = Clock.Today
                                           LoadCurrent()
                                       End Sub
            AddHandler tabMode.SelectedChanged, Sub(s, e) If Not _switching Then LoadCurrent()
            AddHandler grdMonth.DayPicked, Sub(d) OpenWeek(d)
            AddHandler tlWeek.AppointmentClicked, Sub(id) ShowDetail(id)
            AddHandler tlWeek.SlotClicked, Sub(t) _desk.NewAppointment(t)
            AddHandler _detail.ActionRequested, Sub(a) _desk.Run(a, _detail.Detail)
            AddHandler _detail.SlipRequested, Sub(id) _desk.PrintSlip(id)
            AddHandler _detail.CopyRequested, Sub(id) _desk.CopyConfirmation(id)
            AddHandler _detail.OpenRequested, Sub(id) OpenAppointmentWeek(id)
            AddHandler _desk.Changed, Sub(id) AfterChange(id)

            _switching = True
            tabMode.SelectKey("month")
            _switching = False
            LoadCurrent()
        End Sub

        Private ReadOnly Property IsWeek As Boolean
            Get
                Return tabMode.SelectedKey = "week"
            End Get
        End Property

        Protected Overrides ReadOnly Property RefreshOnScheduleChange As Boolean
            Get
                Return True
            End Get
        End Property

        Public Overrides Sub RefreshView()
            LoadCurrent()
            If IsDetailOpen AndAlso _detail.Detail IsNot Nothing Then ShowDetail(_detail.Detail.AppointmentId)
        End Sub

        Public Overrides Function TryNewAppointment() As Boolean
            _desk.NewAppointment()
            Return True
        End Function

        ' ---------------------------------------------------------------- layout
        Private Sub LayoutBody()
            Dim w = Body.ClientSize.Width
            Dim h = Theme.Dpi(Theme.ButtonHeight)
            btnPrev.Bounds = New Rectangle(0, 0, btnPrev.Width, h)
            btnToday.Bounds = New Rectangle(btnPrev.Right + Theme.Dpi(6), 0, btnToday.Width, h)
            btnNext.Bounds = New Rectangle(btnToday.Right + Theme.Dpi(6), 0, btnNext.Width, h)
            Dim tabsW = Theme.Dpi(190)
            tabMode.Bounds = New Rectangle(w - tabsW, 0, tabsW, Theme.Dpi(44))
            lblRange.Bounds = New Rectangle(btnNext.Right + Theme.Dpi(18), 0, Math.Max(0, tabMode.Left - btnNext.Right - Theme.Dpi(24)), h)
            Dim top = Theme.Dpi(56)
            Dim area As New Rectangle(0, top, w, Math.Max(Theme.Dpi(200), Body.ClientSize.Height - top))
            grdMonth.Bounds = area
            tlWeek.Bounds = area
        End Sub

        ' ---------------------------------------------------------------- navigation
        Private Sub Shift(direction As Integer)
            _anchor = If(IsWeek, _anchor.AddDays(7 * direction), New DateTime(_anchor.Year, _anchor.Month, 1).AddMonths(direction))
            LoadCurrent()
        End Sub

        Private Sub OpenWeek(d As DateTime)
            _anchor = d
            _switching = True
            tabMode.SelectKey("week")
            _switching = False
            LoadCurrent()
        End Sub

        ''' <summary>A linked appointment (rescheduled from/to) may be in another week: go there and open it.</summary>
        Private Sub OpenAppointmentWeek(id As Integer)
            Dim d As AppointmentDetail = Nothing
            If Not TryRun(Sub() d = Svc.Appointments.GetDetail(id), "The appointment couldn't load.") OrElse d Is Nothing Then Return
            OpenWeek(d.StartAt.Date)
            ShowDetail(id)
        End Sub

        Private Sub LoadCurrent()
            grdMonth.Visible = Not IsWeek
            tlWeek.Visible = IsWeek
            If IsWeek Then
                Dim days As List(Of ScheduleDay) = Nothing
                If Not TryRun(Sub() days = Svc.FrontDesk.GetWeek(_anchor), "The week couldn't load.") Then Return
                Dim monday = days(0).Date
                Dim sunday = days(6).Date
                lblRange.Text = If(monday.Month = sunday.Month,
                                   $"{monday.ToString("MMM d", _en)} – {sunday.Day}, {sunday.Year}",
                                   $"{monday.ToString("MMM d", _en)} – {sunday.ToString(Theme.DateFormat, _en)}")
                Dim previousFirst = If(tlWeek.Days.Count > 0, tlWeek.Days(0).Date, Date.MinValue)
                tlWeek.SetDays(days)
                If previousFirst <> monday Then
                    Dim today = Clock.Today
                    If today >= monday AndAlso today <= sunday Then
                        tlWeek.ScrollToTime(Clock.Now.TimeOfDay)
                    Else
                        tlWeek.ScrollToTime(TimeSpan.Zero)
                    End If
                End If
                Dim sel = If(IsDetailOpen, _detail.Detail, Nothing)
                tlWeek.SelectedId = If(sel IsNot Nothing AndAlso sel.StartAt.Date >= monday AndAlso sel.StartAt.Date <= sunday, sel.AppointmentId, CType(Nothing, Integer?))
            Else
                Dim m As CalendarMonth = Nothing
                If Not TryRun(Sub() m = Svc.FrontDesk.GetMonth(_anchor), "The month couldn't load.") Then Return
                lblRange.Text = m.Month.ToString("MMMM yyyy", _en)
                grdMonth.SetData(m)
            End If
        End Sub

        Private Sub ShowDetail(id As Integer)
            Dim d As AppointmentDetail = Nothing
            If Not TryRun(Sub() d = Svc.Appointments.GetDetail(id), "The appointment's details couldn't load.") Then Return
            If d Is Nothing Then
                CloseDetail()
                Return
            End If
            _detail.ShowDetail(d, Svc.Appointments.AllowedActions(d))
            tlWeek.SelectedId = d.AppointmentId
            OpenDetail()
        End Sub

        Protected Overrides Sub CloseDetail()
            tlWeek.SelectedId = Nothing
            MyBase.CloseDetail()
        End Sub

        Private Sub AfterChange(id As Integer)
            ' After a reschedule the new booking may be in another week: follow it.
            Dim d As AppointmentDetail = Nothing
            If TryRun(Sub() d = Svc.Appointments.GetDetail(id), "The appointment couldn't load.") AndAlso d IsNot Nothing AndAlso IsWeek Then
                _anchor = d.StartAt.Date
            End If
            LoadCurrent()
            If d IsNot Nothing Then ShowDetail(id)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                _desk.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
