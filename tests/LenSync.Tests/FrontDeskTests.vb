Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>Sprint 4 front desk: KPIs, calendar counts, timelines, confirmation list and message, slip (PLAN.md §6.4–§6.5).</summary>
<TestClass>
Public Class FrontDeskTests

    ' Bench.BaseNow is Saturday, Feb 20, 2027, 8:00 AM. Its ISO week starts Monday, Feb 15.
    Private Shared ReadOnly Today As DateTime = Bench.BaseNow.Date

    Private Shared Function T(d As DateTime, s As AppointmentStatus, n As Integer, Optional minutes As Integer = 30) As DayStatusTotal
        Return New DayStatusTotal With {.Day = d, .Status = s, .Count = n, .Minutes = n * minutes}
    End Function

    Private Shared Function Desk(b As Bench) As FrontDeskService
        Return New FrontDeskService(b.Repo, b.Studio, b.Clock)
    End Function

    ' ---------------------------------------------------------------- KPIs
    <TestMethod>
    Public Sub Kpis_CountToday_PendingTodayAndTomorrow_ThisWeek_AndThirtyDayCancellationRate()
        Dim totals = New List(Of DayStatusTotal) From {
            T(Today, AppointmentStatus.Pending, 1), T(Today, AppointmentStatus.Confirmed, 2), T(Today, AppointmentStatus.Completed, 1),
            T(Today, AppointmentStatus.Cancelled, 1),
            T(Today.AddDays(1), AppointmentStatus.Pending, 2),          ' Sunday: still this week, and tomorrow
            T(Today.AddDays(2), AppointmentStatus.Pending, 5),          ' next Monday: neither
            T(Today.AddDays(-4), AppointmentStatus.Confirmed, 1),       ' Tuesday this week
            T(Today.AddDays(-26), AppointmentStatus.Cancelled, 2), T(Today.AddDays(-26), AppointmentStatus.Completed, 3),
            T(Today.AddDays(-26), AppointmentStatus.Rescheduled, 4),    ' replaced by another booking: not counted
            T(Today.AddDays(-41), AppointmentStatus.Cancelled, 9)}      ' older than 30 days
        Dim k = FrontDeskService.BuildKpis(totals, Today)
        Assert.AreEqual(4, k.TodaySessions, "Pending, Confirmed and Completed today; not the cancelled one")
        Assert.AreEqual(3, k.PendingConfirmations)
        Assert.AreEqual(7, k.WeekSessions)
        Assert.AreEqual(11, k.BookedLast30)
        Assert.AreEqual(3, k.CancelledLast30)
        Assert.AreEqual("27%", k.CancellationRateText)
    End Sub

    <TestMethod>
    Public Sub Kpis_WithNothingBooked_ShowADashForTheRate()
        Dim k = FrontDeskService.BuildKpis(New List(Of DayStatusTotal), Today)
        Assert.AreEqual(0, k.TodaySessions)
        Assert.IsFalse(k.CancellationRate.HasValue)
        Assert.AreEqual("–", k.CancellationRateText)
    End Sub

    <TestMethod>
    Public Sub Kpis_FromTheService_MatchTheBookings()
        Dim b As New Bench()
        Dim sat = Today
        Dim a = b.Book(Bench.At(sat, 10, 0))
        b.Book(Bench.At(sat, 11, 0))
        b.Book(Bench.At(sat.AddDays(1), 10, 0))
        Assert.IsTrue(b.Appointments.Confirm(Sessions.Staff, a.AppointmentId).Ok)
        Dim c = b.Book(Bench.At(sat, 15, 0))
        Assert.IsTrue(b.Appointments.Cancel(Sessions.Staff, c.AppointmentId, "Client asked to cancel").Ok)
        Dim k = Desk(b).GetKpis()
        Assert.AreEqual(2, k.TodaySessions)
        Assert.AreEqual(2, k.PendingConfirmations)
        Assert.AreEqual(3, k.WeekSessions)
        Assert.AreEqual("33%", k.CancellationRateText)
    End Sub

    ' ---------------------------------------------------------------- calendar
    <TestMethod>
    Public Sub BusyLevel_UsesTheShareOfOpenTimeBooked()
        Assert.AreEqual(0, FrontDeskService.BusyLevel(0, 0, 540))
        Assert.AreEqual(1, FrontDeskService.BusyLevel(1, 30, 540))
        Assert.AreEqual(2, FrontDeskService.BusyLevel(5, 135, 540))
        Assert.AreEqual(3, FrontDeskService.BusyLevel(9, 270, 540))
        Assert.AreEqual(4, FrontDeskService.BusyLevel(14, 405, 540))
        Assert.AreEqual(4, FrontDeskService.BusyLevel(1, 30, 0), "Sessions on a day that is now closed still show as busy")
    End Sub

    <TestMethod>
    Public Sub Month_CountsSessionsPendingAndCancelled_AndMarksClosedDays()
        Dim b As New Bench()
        Dim tue = Bench.Tue
        b.Repo.Closed.Add(New ClosedDate With {.Date = tue.AddDays(1), .Reason = "Town fiesta"})
        Dim a = b.Book(Bench.At(tue, 9, 0), Bench.Family)
        b.Book(Bench.At(tue, 10, 0), Bench.Family)
        Dim c = b.Book(Bench.At(tue, 11, 0), Bench.Family)
        Assert.IsTrue(b.Appointments.Confirm(Sessions.Staff, a.AppointmentId).Ok)
        Assert.IsTrue(b.Appointments.Cancel(Sessions.Staff, c.AppointmentId, "Did not arrive").Ok)

        Dim m = Desk(b).GetMonth(tue)
        Assert.AreEqual(DateTime.DaysInMonth(tue.Year, tue.Month), m.Days.Count)
        Dim day = m.DayOf(tue)
        Assert.AreEqual(2, day.Sessions)
        Assert.AreEqual(1, day.Pending)
        Assert.AreEqual(1, day.Cancelled)
        Assert.AreEqual(60, day.BookedMinutes)
        Assert.AreEqual(540, day.OpenMinutes)
        Assert.AreEqual(1, day.BusyLevel)
        Assert.AreEqual("2 sessions", day.SessionsText)
        Assert.AreEqual("Town fiesta", m.DayOf(tue.AddDays(1)).ClosedReason)
        Assert.IsTrue(m.DayOf(tue.AddDays(-1)).IsClosed, "Mondays are closed in the default hours")
        Assert.AreEqual("Free", m.DayOf(tue.AddDays(2)).SessionsText)
    End Sub

    ' ---------------------------------------------------------------- timelines
    <TestMethod>
    Public Sub Week_RunsMondayToSunday_WithOnlySessionsThatHoldTime()
        Dim b As New Bench()
        Dim tue = Bench.Tue
        b.Book(Bench.At(tue, 14, 0))
        b.Book(Bench.At(tue, 9, 30))
        Dim c = b.Book(Bench.At(tue, 11, 0))
        Assert.IsTrue(b.Appointments.Cancel(Sessions.Staff, c.AppointmentId, "Client asked to cancel").Ok)
        Dim week = Desk(b).GetWeek(tue.AddDays(3))
        Assert.AreEqual(7, week.Count)
        Assert.AreEqual(DayOfWeek.Monday, week(0).Date.DayOfWeek)
        Assert.AreEqual(tue.AddDays(-1), week(0).Date)
        Assert.IsTrue(week(0).IsClosed)
        Assert.IsFalse(week(0).OpensAt.HasValue)
        Dim tueDay = week(1)
        Assert.AreEqual(New TimeSpan(9, 0, 0), tueDay.OpensAt.Value)
        Assert.AreEqual(New TimeSpan(18, 0, 0), tueDay.ClosesAt.Value)
        Assert.AreEqual(2, tueDay.Items.Count, "The cancelled booking frees its time, so it isn't drawn")
        Assert.AreEqual(Bench.At(tue, 9, 30), tueDay.Items(0).StartAt)
        Assert.AreEqual(Bench.At(tue, 14, 0), tueDay.Items(1).StartAt)
    End Sub

    <TestMethod>
    Public Sub WeekStart_IsTheIsoMonday()
        Assert.AreEqual(New DateTime(2027, 2, 15), FrontDeskService.WeekStart(New DateTime(2027, 2, 21, 18, 0, 0)))
        Assert.AreEqual(New DateTime(2027, 2, 15), FrontDeskService.WeekStart(New DateTime(2027, 2, 15)))
    End Sub

    ' ---------------------------------------------------------------- confirmations
    <TestMethod>
    Public Sub NeedsConfirmation_ListsPendingForTodayAndTomorrowOnly_EarliestFirst()
        Dim b As New Bench()
        Dim later = b.Book(Bench.At(Today.AddDays(1), 11, 0))
        Dim first = b.Book(Bench.At(Today, 10, 0))
        Dim confirmed = b.Book(Bench.At(Today.AddDays(1), 9, 0))
        Assert.IsTrue(b.Appointments.Confirm(Sessions.Staff, confirmed.AppointmentId).Ok)
        b.Book(Bench.Tue.AddHours(10))                                     ' next week
        b.Repo.Seed(Bench.At(Today.AddDays(-1), 10, 0), 15, AppointmentStatus.Pending)   ' yesterday
        Dim list = Desk(b).NeedsConfirmation()
        CollectionAssert.AreEqual({first.AppointmentId, later.AppointmentId}, list.Select(Function(a) a.AppointmentId).ToArray())
    End Sub

    <TestMethod>
    Public Sub ConfirmationMessage_HasStudioDateTimePackageAndCode_ButNoContactDetails()
        Dim m = FrontDeskService.ConfirmationMessage("Harbor Light Photo Studio", "Rhea Agustin", "Family / Barkada", New DateTime(2026, 12, 12, 14, 15, 0), "LS-2612-0042")
        StringAssert.StartsWith(m, "Hi Rhea! ")
        StringAssert.Contains(m, "Harbor Light Photo Studio")
        StringAssert.Contains(m, "Family / Barkada")
        StringAssert.Contains(m, "Sat, Dec 12 at 2:15 PM")
        StringAssert.Contains(m, "LS-2612-0042")
        Assert.IsFalse(m.Contains("Agustin"), "Only the first name is used")
    End Sub

    <TestMethod>
    Public Sub ConfirmationText_ReadsTheStudioNameAndTheAppointment()
        Dim b As New Bench()
        Dim a = b.Book(Bench.At(Bench.Tue, 10, 0), Bench.Family)
        Dim m = Desk(b).ConfirmationText(a.AppointmentId)
        StringAssert.Contains(m, "Test Studio")
        StringAssert.Contains(m, "Hi Rhea!")
        StringAssert.Contains(m, a.RefCode)
        StringAssert.Contains(m, "10:00 AM")
        Assert.IsNull(Desk(b).ConfirmationText(999))
    End Sub

    ' ---------------------------------------------------------------- slip
    <TestMethod>
    Public Sub Slip_FormatsEveryLine_WithoutAmounts()
        Dim b As New Bench()
        b.Studio.Profile.Address = "Rizal St., Aparri, Cagayan"
        b.Studio.Profile.ContactNo = "0917 555 0100"
        b.Studio.Profile.Email = "hello@studio.example"
        Dim r = b.Appointments.Create(Sessions.Staff, b.Input(Bench.At(Bench.Tue, 14, 15), Bench.Family, addons:={(Bench.Add10, 1), (Bench.AddPax, 2)}))
        Assert.IsTrue(r.Ok, r.Message)
        Dim s = Desk(b).GetSlip(r.Value.AppointmentId)
        Assert.AreEqual("Test Studio", s.StudioName)
        Assert.AreEqual("Rizal St., Aparri, Cagayan" & Environment.NewLine & "0917 555 0100 · hello@studio.example", s.StudioLines)
        Assert.AreEqual(r.Value.RefCode, s.RefCode)
        Assert.AreEqual("PENDING", s.StatusText)
        Assert.AreEqual("Rhea Agustin", s.ClientName)
        Assert.AreEqual(Bench.Tue.ToString("dddd, MMM d, yyyy", Globalization.CultureInfo.GetCultureInfo("en-US")), s.DateText)
        Assert.AreEqual("2:15 PM – 2:55 PM (40 min)", s.TimeText)
        Assert.AreEqual("Family / Barkada", s.PackageText)
        StringAssert.Contains(s.AddonsText, "Additional 10 minutes × 1")
        StringAssert.Contains(s.AddonsText, "Additional pax × 2")
        Assert.AreEqual("To be assigned", s.PhotographerText)
        Assert.IsNull(s.Logo, "No logo in the profile: the app draws its own mark")
        Assert.AreEqual(FrontDeskService.SlipReminders.Length, s.RemindersText.Split({Environment.NewLine}, StringSplitOptions.None).Length)
        Dim all = String.Join("|", s.StudioLines, s.TimeText, s.PackageText, s.AddonsText, s.NotesText)
        Assert.IsFalse(all.Contains("₱"), "The slip isn't a receipt")
        Assert.IsNull(Desk(b).GetSlip(999))
    End Sub

End Class
