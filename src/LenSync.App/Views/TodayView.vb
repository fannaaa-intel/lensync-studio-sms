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
    ''' Today board (PLAN.md §6.5): four KPI cards, the day's timeline for the one studio space with a "now" line,
    ''' and the Needs confirmation list in the inspector. Click a session to open it in the inspector (with the
    ''' workflow buttons, slip and message); click a free quarter hour to book there. Reloads after any save, on F5,
    ''' every five minutes (bookings from other PCs) and when the date rolls over.
    ''' </summary>
    Public NotInheritable Class TodayView
        Inherits ModuleView

        Private ReadOnly _en As CultureInfo = CultureInfo.GetCultureInfo("en-US")
        Private ReadOnly btnNewAppt As New LsButton With {.Text = "New appointment", .Kind = LsButtonKind.Primary, .Glyph = Glyphs.Add}
        Private ReadOnly kpiToday As New LsStatCard With {.Glyph = Glyphs.CalendarDay, .Label = "Today's sessions"}
        Private ReadOnly kpiPending As New LsStatCard With {.Glyph = Glyphs.Pending, .Label = "Pending confirmations", .Note = "Today and tomorrow", .Clickable = True}
        Private ReadOnly kpiWeek As New LsStatCard With {.Glyph = Glyphs.CalendarWeek, .Label = "This week's sessions"}
        Private ReadOnly kpiCancel As New LsStatCard With {.Glyph = Glyphs.Stats, .Label = "Cancellation rate", .Note = "Last 30 days"}
        Private ReadOnly tlDay As New TimelineControl With {.MinPixelsPerMinute = 1.6F}
        Private ReadOnly _confirm As New ConfirmationPanel()
        Private ReadOnly _detail As New AppointmentInspector With {.EmptyHint = "Click a session on the timeline to see it here."}
        Private ReadOnly _detailWrap As BackLinkInspector
        Private ReadOnly _desk As AppointmentDesk
        Private ReadOnly tmrReload As New Timer With {.Interval = 5 * 60 * 1000}
        Private _loadedFor As DateTime
        Private _firstLoad As Boolean = True

        Public Sub New(svc As AppServices, user As SessionUser)
            MyBase.New(svc, user)
            Title = "Today"
            AddHeaderAction(btnNewAppt)
            _detailWrap = New BackLinkInspector(_detail, "Needs confirmation")
            Inspector = _confirm
            _desk = New AppointmentDesk(svc, user, Me)

            Body.Controls.AddRange(New Control() {kpiToday, kpiPending, kpiWeek, kpiCancel, tlDay})
            AddHandler Body.Resize, Sub(s, e) LayoutBody()
            AddHandler btnNewAppt.Click, Sub(s, e) _desk.NewAppointment()
            AddHandler kpiPending.Click, Sub(s, e) ShowConfirmations()
            AddHandler tlDay.AppointmentClicked, Sub(id) OpenAppointment(id)
            AddHandler tlDay.SlotClicked, Sub(t) _desk.NewAppointment(t)
            AddHandler _confirm.OpenRequested, Sub(id) OpenAppointment(id)
            AddHandler _confirm.CopyRequested, Sub(id) _desk.CopyConfirmation(id)
            AddHandler _confirm.ConfirmRequested, Sub(id) _desk.MoveStatus(AppointmentActions.Confirm, id)
            AddHandler _detailWrap.BackRequested, Sub(s, e) ShowConfirmations()
            AddHandler _detail.ActionRequested, Sub(a) _desk.Run(a, _detail.Detail)
            AddHandler _detail.SlipRequested, Sub(id) _desk.PrintSlip(id)
            AddHandler _detail.CopyRequested, Sub(id) _desk.CopyConfirmation(id)
            AddHandler _detail.OpenRequested, Sub(id) OpenAppointment(id)
            AddHandler _desk.Changed, Sub(id) AfterChange(id)
            AddHandler tmrReload.Tick, Sub(s, e) If Parent IsNot Nothing AndAlso Not _desk.IsDrawerOpen Then LoadAll()
            tmrReload.Start()
            LoadAll()
        End Sub

        Protected Overrides ReadOnly Property RefreshOnScheduleChange As Boolean
            Get
                Return True
            End Get
        End Property

        Public Overrides Sub RefreshView()
            LoadAll()
        End Sub

        Public Overrides Function TryNewAppointment() As Boolean
            _desk.NewAppointment()
            Return True
        End Function

        Protected Overrides Sub OnParentChanged(e As EventArgs)
            ' Coming back to Today on a new day reloads it, even without a change notice.
            If Parent IsNot Nothing AndAlso _loadedFor <> Clock.Today AndAlso Not _firstLoad Then LoadAll()
            MyBase.OnParentChanged(e)
        End Sub

        ' ---------------------------------------------------------------- layout
        Private Sub LayoutBody()
            Dim w = Body.ClientSize.Width
            Dim gap = Theme.Dpi(12)
            Dim cardH = Theme.Dpi(84)
            Dim cw = (w - gap * 3) \ 4
            Dim cards = {kpiToday, kpiPending, kpiWeek, kpiCancel}
            For i = 0 To 3
                cards(i).Bounds = New Rectangle(i * (cw + gap), 0, If(i = 3, w - 3 * (cw + gap), cw), cardH)
            Next
            Dim top = cardH + Theme.Dpi(16)
            tlDay.Bounds = New Rectangle(0, top, w, Math.Max(Theme.Dpi(120), Body.ClientSize.Height - top))
        End Sub

        ' ---------------------------------------------------------------- data
        Private Sub LoadAll()
            Dim today = Clock.Today
            Dim day As ScheduleDay = Nothing, k As FrontDeskKpis = Nothing, pending As List(Of AppointmentListItem) = Nothing
            If Not TryRun(Sub()
                              day = Svc.FrontDesk.GetDay(today)
                              k = Svc.FrontDesk.GetKpis()
                              pending = Svc.FrontDesk.NeedsConfirmation()
                          End Sub, "Today's schedule couldn't load.") Then Return
            _loadedFor = today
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
            kpiCancel.Value = k.CancellationRateText
            kpiCancel.Note = If(k.BookedLast30 = 0, "Last 30 days · nothing booked", $"Last 30 days · {k.CancelledLast30} of {k.BookedLast30}")

            tlDay.SetDays({day})
            If _firstLoad Then
                tlDay.ScrollToTime(Clock.Now.TimeOfDay)
                _firstLoad = False
            End If
            _confirm.ShowItems(pending)
            ' Keep the open appointment current (or drop it if it vanished).
            If Inspector Is _detailWrap AndAlso _detail.Detail IsNot Nothing Then ShowDetail(_detail.Detail.AppointmentId)
        End Sub

        Private Sub OpenAppointment(id As Integer)
            ShowDetail(id)
            Inspector = _detailWrap
        End Sub

        Private Sub ShowDetail(id As Integer)
            Dim d As AppointmentDetail = Nothing
            If Not TryRun(Sub() d = Svc.Appointments.GetDetail(id), "The appointment's details couldn't load.") Then Return
            _detail.ShowDetail(d, Svc.Appointments.AllowedActions(d))
            tlDay.SelectedId = If(d Is Nothing, CType(Nothing, Integer?), d.AppointmentId)
        End Sub

        Private Sub ShowConfirmations()
            tlDay.SelectedId = Nothing
            Inspector = _confirm
        End Sub

        Private Sub AfterChange(id As Integer)
            LoadAll()
            If Inspector Is _detailWrap Then ShowDetail(id)
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                tmrReload.Dispose()
                _desk.Dispose()
                _confirm.Dispose()
                _detailWrap.Dispose()
            End If
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
