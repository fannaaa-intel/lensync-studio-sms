Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>
''' Fake data for scheduling tests: the PLAN.md §6.3 price list, three clients (one archived), one photographer,
''' default hours (Mon closed, Tue–Fri 9–6, Sat–Sun 9–7), 5-minute steps and a 5-minute buffer.
''' </summary>
Friend NotInheritable Class Bench

    Public Shared ReadOnly BaseNow As New DateTime(2027, 2, 20, 8, 0, 0)

    Public ReadOnly Clock As New FixedClock(BaseNow)
    Public ReadOnly Repo As New FakeAppointmentRepository()
    Public ReadOnly Clients As New FakeClientRepository()
    Public ReadOnly Catalog As New FakeCatalogRepository()
    Public ReadOnly Studio As New FakeStudioSettingsRepository()
    Public ReadOnly Appointments As AppointmentService
    Public ReadOnly Availability As AvailabilityService
    Public ReadOnly Scheduling As SchedulingService

    Public Const StudentPromo As Integer = 1, BirthdayTreat As Integer = 2, Family As Integer = 7
    Public Const Add5 As Integer = 1, Add10 As Integer = 2, AddPax As Integer = 3

    Public Sub New()
        Dim pk = {("Student Promo", 200D, 10, 1), ("Birthday Treat", 250D, 15, 1), ("Self-Love / Solo", 300D, 15, 1),
                  ("Soulmate / BFF", 450D, 20, 2), ("Kiddie Shoot", 450D, 20, 3), ("Besties / Trio", 550D, 25, 3), ("Family / Barkada", 800D, 30, 4)}
        For i = 0 To pk.Length - 1
            Catalog.Packages.Add(New Package With {.PackageId = i + 1, .Name = pk(i).Item1, .Category = "Solo", .BasePrice = pk(i).Item2,
                                                   .DurationMin = pk(i).Item3, .PaxIncluded = pk(i).Item4, .PaxMax = If(i = 6, 6, CType(Nothing, Integer?))})
        Next
        Catalog.Addons.Add(New Addon With {.AddonId = 1, .Name = "Additional 5 minutes", .Price = 50D, .ExtraMin = 5})
        Catalog.Addons.Add(New Addon With {.AddonId = 2, .Name = "Additional 10 minutes", .Price = 100D, .ExtraMin = 10})
        Catalog.Addons.Add(New Addon With {.AddonId = 3, .Name = "Additional pax", .UnitLabel = "person", .Price = 100D, .ExtraMin = 0})
        Clients.Clients.Add(New Client With {.ClientId = 1, .FullName = "Rhea Agustin", .MobileNo = "09175550140"})
        Clients.Clients.Add(New Client With {.ClientId = 2, .FullName = "Paolo Dela Cruz", .MobileNo = "09275550177"})
        Clients.Clients.Add(New Client With {.ClientId = 3, .FullName = "Ana Archived", .MobileNo = "09995550111", .IsArchived = True})
        Studio.Photographers.Add(New Photographer With {.PhotographerId = 1, .FullName = "Nico Reyes"})
        Repo.Clients = Clients
        Repo.Catalog = Catalog
        Appointments = New AppointmentService(Repo, Catalog, Clients, Studio, Clock)
        Availability = New AvailabilityService(Repo, Clock)
        Scheduling = New SchedulingService(Repo, Clock)
    End Sub

    ''' <summary>The first <paramref name="dow"/> on or after <paramref name="fromDate"/>.</summary>
    Public Shared Function NextDow(fromDate As DateTime, dow As DayOfWeek) As DateTime
        Dim d = fromDate.Date
        Do Until d.DayOfWeek = dow
            d = d.AddDays(1)
        Loop
        Return d
    End Function

    ''' <summary>A Tuesday (9:00 AM–6:00 PM) safely after <see cref="BaseNow"/>.</summary>
    Public Shared ReadOnly Property Tue As DateTime
        Get
            Return NextDow(New DateTime(2027, 3, 1), DayOfWeek.Tuesday)
        End Get
    End Property

    Public Shared Function At(d As DateTime, h As Integer, m As Integer) As DateTime
        Return d.Date.AddHours(h).AddMinutes(m)
    End Function

    Public Function Input(startAt As DateTime?, Optional packageId As Integer = BirthdayTreat, Optional clientId As Integer = 1,
                          Optional addons As (Integer, Integer)() = Nothing) As AppointmentInput
        Dim i As New AppointmentInput With {.ClientId = clientId, .PackageId = packageId, .StartAt = startAt, .PaxCount = 1}
        For Each a In If(addons, Array.Empty(Of (Integer, Integer))())
            i.Addons.Add(New AddonChoice With {.AddonId = a.Item1, .Qty = a.Item2})
        Next
        Return i
    End Function

    Public Function Book(startAt As DateTime, Optional packageId As Integer = BirthdayTreat) As BookingOutcome
        Dim r = Appointments.Create(Sessions.Staff, Input(startAt, packageId))
        Assert.IsTrue(r.Ok, r.Message)
        Return r.Value
    End Function

End Class

' =====================================================================================
' The shared rule
' =====================================================================================
<TestClass>
Public Class ScheduleRuleTests

    <TestMethod>
    Public Sub Overlap_UsesBufferOnBothSides()
        Dim s = Bench.At(Bench.Tue, 9, 0), e = Bench.At(Bench.Tue, 9, 30)
        ' After: needs 5 minutes after 9:30.
        Assert.IsTrue(ScheduleRules.Overlaps(s, e, Bench.At(Bench.Tue, 9, 30), Bench.At(Bench.Tue, 10, 0), 5))
        Assert.IsTrue(ScheduleRules.Overlaps(s, e, Bench.At(Bench.Tue, 9, 34), Bench.At(Bench.Tue, 10, 4), 5))
        Assert.IsFalse(ScheduleRules.Overlaps(s, e, Bench.At(Bench.Tue, 9, 35), Bench.At(Bench.Tue, 10, 5), 5))
        ' Before: must end 5 minutes before 9:00.
        Assert.IsTrue(ScheduleRules.Overlaps(s, e, Bench.At(Bench.Tue, 8, 30), Bench.At(Bench.Tue, 9, 0), 5))
        Assert.IsFalse(ScheduleRules.Overlaps(s, e, Bench.At(Bench.Tue, 8, 25), Bench.At(Bench.Tue, 8, 55), 5))
        ' Inside and around.
        Assert.IsTrue(ScheduleRules.Overlaps(s, e, Bench.At(Bench.Tue, 9, 10), Bench.At(Bench.Tue, 9, 20), 5))
        Assert.IsTrue(ScheduleRules.Overlaps(s, e, Bench.At(Bench.Tue, 8, 0), Bench.At(Bench.Tue, 11, 0), 5))
        ' No buffer: back to back is fine.
        Assert.IsFalse(ScheduleRules.Overlaps(s, e, Bench.At(Bench.Tue, 9, 30), Bench.At(Bench.Tue, 10, 0), 0))
        Assert.IsFalse(ScheduleRules.Overlaps(s, e, Bench.At(Bench.Tue, 8, 30), Bench.At(Bench.Tue, 9, 0), 0))
    End Sub

    <TestMethod>
    Public Sub Hours_StartAtOpening_And_EndExactlyAtClosing_AreAllowed()
        Dim rig As New Bench()
        Dim snap = rig.Repo.LoadSchedule(Bench.Tue, Bench.Tue.AddDays(1))
        Dim now = Bench.BaseNow
        Assert.IsTrue(ScheduleRules.Check(snap, Bench.At(Bench.Tue, 9, 0), 30, now).Ok, "Start at opening.")
        Assert.IsTrue(ScheduleRules.Check(snap, Bench.At(Bench.Tue, 17, 30), 30, now).Ok, "End exactly at closing (6:00 PM).")
        Assert.AreEqual(SlotProblem.OutsideHours, ScheduleRules.Check(snap, Bench.At(Bench.Tue, 17, 35), 30, now).Problem)
        Assert.AreEqual(SlotProblem.OutsideHours, ScheduleRules.Check(snap, Bench.At(Bench.Tue, 8, 55), 30, now).Problem)
        StringAssert.Contains(ScheduleRules.Check(snap, Bench.At(Bench.Tue, 17, 45), 30, now).Message, "after closing (6:00 PM)")
    End Sub

    <TestMethod>
    Public Sub ClosedWeekday_And_ClosedDate_AreRefused_WithTheReason()
        Dim rig As New Bench()
        Dim mon = Bench.Tue.AddDays(-1)
        rig.Repo.Closed.Add(New ClosedDate With {.Date = Bench.Tue.AddDays(2), .Reason = "Town fiesta"})
        Dim snap = rig.Repo.LoadSchedule(mon, mon.AddDays(7))
        Dim c = ScheduleRules.Check(snap, Bench.At(mon, 10, 0), 15, Bench.BaseNow)
        Assert.AreEqual(SlotProblem.Closed, c.Problem)
        StringAssert.Contains(c.Message, "Closed on Mondays")
        c = ScheduleRules.Check(snap, Bench.At(Bench.Tue.AddDays(2), 10, 0), 15, Bench.BaseNow)
        Assert.AreEqual(SlotProblem.Closed, c.Problem)
        StringAssert.Contains(c.Message, "Town fiesta")
    End Sub

    <TestMethod>
    Public Sub Past_IsNowRoundedDownToTheSlotStep()
        Dim rig As New Bench()
        Dim snap = rig.Repo.LoadSchedule(Bench.Tue, Bench.Tue.AddDays(1))
        Dim now = Bench.At(Bench.Tue, 10, 3)
        Assert.IsTrue(ScheduleRules.Check(snap, Bench.At(Bench.Tue, 10, 0), 15, now).Ok, "A walk-in at 10:03 can still take 10:00.")
        Assert.AreEqual(SlotProblem.Past, ScheduleRules.Check(snap, Bench.At(Bench.Tue, 9, 55), 15, now).Problem)
        Assert.AreEqual(SlotProblem.Past, ScheduleRules.Check(snap, Bench.At(Bench.Tue.AddDays(-7), 10, 0), 15, now).Problem)
    End Sub

    <TestMethod>
    Public Sub OffGrid_And_Seconds_AreRefused()
        Dim rig As New Bench()
        Dim snap = rig.Repo.LoadSchedule(Bench.Tue, Bench.Tue.AddDays(1))
        Assert.AreEqual(SlotProblem.OffGrid, ScheduleRules.Check(snap, Bench.At(Bench.Tue, 10, 7), 15, Bench.BaseNow).Problem)
        Assert.AreEqual(SlotProblem.OffGrid, ScheduleRules.Check(snap, Bench.At(Bench.Tue, 10, 0).AddSeconds(4), 15, Bench.BaseNow).Problem, "The prototype's 13:30:04 can't happen.")
        rig.Repo.SlotStepMin = 15
        snap = rig.Repo.LoadSchedule(Bench.Tue, Bench.Tue.AddDays(1))
        Assert.AreEqual(SlotProblem.OffGrid, ScheduleRules.Check(snap, Bench.At(Bench.Tue, 10, 5), 15, Bench.BaseNow).Problem)
        Assert.IsTrue(ScheduleRules.Check(snap, Bench.At(Bench.Tue, 10, 15), 15, Bench.BaseNow).Ok)
        Assert.AreEqual(SlotProblem.InvalidLength, ScheduleRules.Check(snap, Bench.At(Bench.Tue, 10, 15), 0, Bench.BaseNow).Problem)
    End Sub

    <TestMethod>
    Public Sub OnlyActiveAppointmentsBlock()
        Dim rig As New Bench()
        For Each s In {AppointmentStatus.Completed, AppointmentStatus.Cancelled, AppointmentStatus.Rescheduled}
            rig.Repo.Seed(Bench.At(Bench.Tue, 10, 0), 30, s)
        Next
        Dim snap = rig.Repo.LoadSchedule(Bench.Tue, Bench.Tue.AddDays(1))
        Assert.IsTrue(ScheduleRules.Check(snap, Bench.At(Bench.Tue, 10, 0), 30, Bench.BaseNow).Ok)
        For Each s In StatusCodes.Active
            Dim r2 As New Bench()
            r2.Repo.Seed(Bench.At(Bench.Tue, 10, 0), 30, s)
            Dim c = ScheduleRules.Check(r2.Repo.LoadSchedule(Bench.Tue, Bench.Tue.AddDays(1)), Bench.At(Bench.Tue, 10, 0), 30, Bench.BaseNow)
            Assert.AreEqual(SlotProblem.Conflict, c.Problem, s.ToString())
        Next
    End Sub

    <TestMethod>
    Public Sub Conflict_NamesTheBooking_AndExcludeIdFreesItsOwnTime()
        Dim rig As New Bench()
        Dim a = rig.Repo.Seed(Bench.At(Bench.Tue, 10, 0), 30, refCode:="LS-2703-0042")
        Dim snap = rig.Repo.LoadSchedule(Bench.Tue, Bench.Tue.AddDays(1))
        Dim c = ScheduleRules.Check(snap, Bench.At(Bench.Tue, 10, 15), 30, Bench.BaseNow)
        Assert.AreEqual(SlotProblem.Conflict, c.Problem)
        Assert.AreEqual(a.Id, c.ConflictWith.AppointmentId)
        StringAssert.Contains(c.Message, "LS-2703-0042")
        StringAssert.Contains(c.Message, "Rhea Agustin")
        Assert.IsTrue(ScheduleRules.Check(snap, Bench.At(Bench.Tue, 10, 15), 30, Bench.BaseNow, a.Id).Ok)
    End Sub

End Class

' =====================================================================================
' Availability calendar (PLAN.md §6.5A), including its four acceptance tests
' =====================================================================================
<TestClass>
Public Class AvailabilityTests

    ''' <summary>Acceptance 1: booking 9:00–9:30 with a 5-minute buffer means a 30-minute session can't start before 9:35.</summary>
    <TestMethod>
    Public Sub Acceptance1_Booked9To930_With5MinBuffer_Next30MinStartIs935()
        Dim rig As New Bench()
        rig.Book(Bench.At(Bench.Tue, 9, 0), Bench.Family)
        Dim day = rig.Availability.GetDay(Bench.Tue, 30)
        Assert.AreEqual(Bench.At(Bench.Tue, 9, 35), day.FreeStarts.First())
        Assert.AreEqual(Bench.At(Bench.Tue, 9, 35), day.Chips.First().StartAt, "The first time after a booking is offered as a chip.")
        Assert.AreEqual(SlotProblem.Conflict, rig.Scheduling.CheckSlot(Bench.At(Bench.Tue, 9, 30), 30).Problem)
        Assert.IsTrue(rig.Scheduling.CheckSlot(Bench.At(Bench.Tue, 9, 35), 30).Ok)
        Dim tooEarly = rig.Appointments.Create(Sessions.Staff, rig.Input(Bench.At(Bench.Tue, 9, 30), Bench.Family))
        Assert.IsFalse(tooEarly.Ok)
        Assert.AreEqual("time", tooEarly.Field)
        Assert.IsTrue(rig.Appointments.Create(Sessions.Staff, rig.Input(Bench.At(Bench.Tue, 9, 35), Bench.Family)).Ok)
    End Sub

    ''' <summary>Acceptance 2: a closed date shows as Closed and offers no times.</summary>
    <TestMethod>
    Public Sub Acceptance2_ClosedDate_ShowsClosed_WithReason_AndNoTimes()
        Dim rig As New Bench()
        Dim d = Bench.Tue.AddDays(3)
        rig.Repo.Closed.Add(New ClosedDate With {.Date = d, .Reason = "Rizal Day"})
        Dim m = rig.Availability.GetMonth(d, 15)
        Dim day = m.DayOf(d)
        Assert.AreEqual(DayState.Closed, day.State)
        Assert.AreEqual("Rizal Day", day.ClosedReason)
        Assert.AreEqual("Closed", day.Label)
        Assert.AreEqual(0, day.Chips.Count)
        Assert.AreEqual(0, day.FreeCount)
        ' Mondays are a closed weekday.
        Dim mon = m.DayOf(Bench.Tue.AddDays(-1))
        Assert.AreEqual(DayState.Closed, mon.State)
        Assert.AreEqual("Closed on Mondays", mon.ClosedReason)
    End Sub

    ''' <summary>
    ''' Acceptance 3: a day where only 15-minute gaps remain after buffers is Fully booked for Family (30 min) and
    ''' Filling up for Birthday Treat (15 min). Raw gaps are 25 minutes: 5 buffer + 15 + 5 buffer (VERIFY C4).
    ''' </summary>
    <TestMethod>
    Public Sub Acceptance3_Only15MinGapsLeft_FullFor30_FillingUpFor15()
        Dim rig As New Bench()
        Dim t = Bench.At(Bench.Tue, 9, 0)
        Dim lengths = {30, 30, 30, 30, 30, 30, 30, 30, 30, 45}
        For Each blockMin In lengths
            rig.Repo.Seed(t, blockMin)
            t = t.AddMinutes(blockMin + 25)
        Next
        Assert.AreEqual(Bench.At(Bench.Tue, 18, 25), t, "The last booking ends exactly at closing.")
        Dim m30 = rig.Availability.GetMonth(Bench.Tue, 30)
        Dim m15 = rig.Availability.GetMonth(Bench.Tue, 15)
        Assert.AreEqual(DayState.Full, m30.DayOf(Bench.Tue).State)
        Assert.AreEqual("Full", m30.DayOf(Bench.Tue).Label)
        Dim d15 = m15.DayOf(Bench.Tue)
        Assert.AreEqual(DayState.FillingUp, d15.State)
        Assert.AreEqual(9, d15.FreeCount, "One 15-minute start fits in each of the nine gaps.")
        Assert.AreEqual("9 times left", d15.Label)
        ' Each offered time is 5 minutes after a booking ends.
        Assert.AreEqual(Bench.At(Bench.Tue, 9, 35), d15.FreeStarts(0))
        For Each s In d15.FreeStarts
            Assert.IsTrue(rig.Scheduling.CheckSlot(s, 15).Ok)
        Next
    End Sub

    ''' <summary>
    ''' Acceptance 4 (property test): across random schedules, every time the calendar offers passes
    ''' SchedulingService once saved, and every time it doesn't offer is refused. Includes odd hours, closed
    ''' dates, buffers 0–15, slot steps 5–15, overlapping legacy rows, finished statuses and a "now" mid-day.
    ''' </summary>
    <TestMethod>
    Public Sub Acceptance4_RandomSchedules_OfferedTimes_AreExactlyTheBookableTimes()
        Dim offered = 0, refused = 0
        For seed = 1 To 40
            Dim rnd As New Random(seed)
            Dim rig As New Bench()
            Dim firstDay = Bench.Tue.AddDays(rnd.Next(0, 7))
            rig.Clock.SetNow(firstDay.AddMinutes(rnd.Next(6 * 12, 20 * 12) * 5))
            rig.Repo.SlotStepMin = {5, 10, 15}(rnd.Next(3))
            rig.Repo.BufferMin = {0, 5, 10, 15}(rnd.Next(4))
            rig.Repo.Hours = Enumerable.Range(1, 7).Select(
                Function(w)
                    Dim opens = TimeSpan.FromMinutes(rnd.Next(28, 43) * 15)          ' 7:00 AM – 10:30 AM
                    Dim closes = opens.Add(TimeSpan.FromMinutes(rnd.Next(16, 45) * 15)) ' 4 – 11 hours later
                    Return New BusinessHour(w, opens, closes, rnd.Next(100) < 15)
                End Function).ToList()
            For i = 1 To rnd.Next(0, 3)
                rig.Repo.Closed.Add(New ClosedDate With {.Date = firstDay.AddDays(rnd.Next(0, 10)), .Reason = "Random closure"})
            Next
            Dim statuses = [Enum].GetValues(GetType(AppointmentStatus)).Cast(Of AppointmentStatus)().ToArray()
            For i = 1 To rnd.Next(0, 25)
                Dim start = firstDay.AddDays(rnd.Next(-1, 10)).AddMinutes(rnd.Next(6 * 12, 21 * 12) * 5)
                rig.Repo.Seed(start, rnd.Next(2, 19) * 5, statuses(rnd.Next(statuses.Length)))
            Next

            For dayIndex = 0 To 9
                Dim d = firstDay.AddDays(dayIndex)
                Dim duration = rnd.Next(2, 13) * 5
                Dim day = rig.Availability.GetDay(d, duration)
                Dim free As New HashSet(Of DateTime)(day.FreeStarts)
                For Each chip In day.Chips
                    Assert.IsTrue(free.Contains(chip.StartAt), $"seed {seed}: chip {chip.StartAt} isn't a free start")
                Next
                ' Every 5-minute time of the day: offered ⇔ SchedulingService books it.
                For dayMin = 0 To 24 * 60 - 5 Step 5
                    Dim s = d.AddMinutes(dayMin)
                    Dim write As New BookingWrite With {.ClientId = 1, .PackageId = 1, .PaxCount = 1, .StartAt = s, .EndAt = s.AddMinutes(duration),
                                                        .CreatedBy = 1, .CreatedAt = rig.Clock.Now}
                    Dim r = rig.Scheduling.Book(write)
                    If free.Contains(s) Then
                        Assert.IsTrue(r.Ok, $"seed {seed}: {s:ddd MMM d HH:mm} ({duration} min) was offered but refused: {r.Message}")
                        rig.Repo.Remove(r.Value.AppointmentId)
                        offered += 1
                    Else
                        Assert.IsFalse(r.Ok, $"seed {seed}: {s:ddd MMM d HH:mm} ({duration} min) wasn't offered but was bookable")
                        refused += 1
                    End If
                Next
            Next
        Next
        Assert.IsTrue(offered > 1000, $"Too few offered times exercised ({offered}).")
        Assert.IsTrue(refused > offered, "Most times of a day are outside hours or taken.")
    End Sub

    <TestMethod>
    Public Sub MonthAndDay_Agree_AndAMonthIsOneQuery()
        Dim rig As New Bench()
        rig.Book(Bench.At(Bench.Tue, 10, 0), Bench.Family)
        rig.Book(Bench.At(Bench.Tue.AddDays(4), 14, 0))
        Dim before = rig.Repo.LoadCount
        Dim m = rig.Availability.GetMonth(Bench.Tue, 20)
        Assert.AreEqual(before + 1, rig.Repo.LoadCount, "One schedule load (one appointments query) per month.")
        Assert.AreEqual(DateTime.DaysInMonth(Bench.Tue.Year, Bench.Tue.Month), m.Days.Count)
        For Each d In m.Days
            Dim oneDay = rig.Availability.GetDay(d.Date, 20)
            Assert.AreEqual(oneDay.State, d.State, d.Date.ToString("MMM d"))
            CollectionAssert.AreEqual(oneDay.FreeStarts, d.FreeStarts, d.Date.ToString("MMM d"))
        Next
    End Sub

    <TestMethod>
    Public Sub Chips_EveryQuarterHour_PlusFirstFreeTimeAfterEachBooking_GroupedByPartOfDay()
        Dim rig As New Bench()
        rig.Repo.Seed(Bench.At(Bench.Tue, 11, 0), 20)     ' ends 11:20 → next free 11:25
        Dim day = rig.Availability.GetDay(Bench.Tue, 15)
        Dim times = day.Chips.Select(Function(c) c.StartAt.TimeOfDay).ToList()
        CollectionAssert.Contains(times, New TimeSpan(9, 0, 0))
        CollectionAssert.Contains(times, New TimeSpan(9, 15, 0))
        CollectionAssert.DoesNotContain(times, New TimeSpan(9, 5, 0))
        CollectionAssert.DoesNotContain(times, New TimeSpan(10, 45, 0), "10:45 + 15 + 5 buffer runs into 11:00.")
        CollectionAssert.DoesNotContain(times, New TimeSpan(10, 40, 0), "10:40 is free but is neither a quarter hour nor the first of a window.")
        CollectionAssert.Contains(day.FreeStarts, Bench.At(Bench.Tue, 10, 40))
        CollectionAssert.Contains(times, New TimeSpan(11, 25, 0), "First free time after the booking.")
        CollectionAssert.Contains(times, New TimeSpan(11, 30, 0))
        Assert.AreEqual(DayPart.Morning, day.Chips.First(Function(c) c.StartAt.Hour = 9).Part)
        Assert.AreEqual(DayPart.Afternoon, day.Chips.First(Function(c) c.StartAt.Hour = 12).Part)
        Assert.AreEqual(DayPart.Evening, day.Chips.First(Function(c) c.StartAt.Hour = 17).Part)
        Assert.AreEqual(Bench.At(Bench.Tue, 17, 45), day.Chips.Last().StartAt, "Last start that ends by 6:00 PM.")
        Assert.IsTrue(day.Chips.All(Function(c) c.EndAt = c.StartAt.AddMinutes(15)))
    End Sub

    <TestMethod>
    Public Sub DayStates_OpenFillingFullPast_FollowTheHalfRule()
        Dim rig As New Bench()
        Assert.AreEqual(DayState.Open, rig.Availability.GetDay(Bench.Tue, 15).State, "An empty day is open.")
        ' Block 9:00–1:30 PM: of 106 possible 15-min starts, 51 (1:35–5:45) still fit → under half → Filling up.
        rig.Repo.Seed(Bench.At(Bench.Tue, 9, 0), 270)
        Dim d = rig.Availability.GetDay(Bench.Tue, 15)
        Assert.AreEqual(106, d.PossibleCount)
        Assert.AreEqual(51, d.FreeCount)
        Assert.AreEqual(DayState.FillingUp, d.State)
        ' A session longer than the opening hours never fits.
        Assert.AreEqual(DayState.Full, rig.Availability.GetDay(Bench.Tue.AddDays(1), 600).State)
        ' Yesterday is past; today after the last possible start is past too.
        rig.Clock.SetNow(Bench.At(Bench.Tue.AddDays(1), 17, 50))
        Assert.AreEqual(DayState.Past, rig.Availability.GetDay(Bench.Tue, 15).State)
        Assert.AreEqual(DayState.Past, rig.Availability.GetDay(Bench.Tue.AddDays(1), 15).State)
        rig.Clock.SetNow(Bench.At(Bench.Tue.AddDays(1), 17, 40))
        Dim late = rig.Availability.GetDay(Bench.Tue.AddDays(1), 15)
        Assert.AreEqual(2, late.FreeCount, "5:40 and 5:45 are still bookable today.")
    End Sub

    <TestMethod>
    Public Sub NextAvailableDay_SkipsClosedAndFullDays()
        Dim rig As New Bench()
        Dim wed = Bench.Tue.AddDays(1)
        rig.Repo.Seed(Bench.At(Bench.Tue, 9, 0), 540)          ' Tue full
        rig.Repo.Closed.Add(New ClosedDate With {.Date = wed, .Reason = "Maintenance"})
        Dim nextDay = rig.Availability.NextAvailableDay(Bench.Tue.AddDays(-1), 30)   ' from Monday (closed)
        Assert.IsNotNull(nextDay)
        Assert.AreEqual(Bench.Tue.AddDays(2), nextDay.Date, "Mon closed, Tue full, Wed closed date → Thu.")
    End Sub

    <TestMethod>
    Public Sub Reschedule_ExcludeId_ShowsTheOwnTimeAsFree()
        Dim rig As New Bench()
        Dim a = rig.Book(Bench.At(Bench.Tue, 10, 0), Bench.Family)
        Assert.IsFalse(rig.Availability.GetDay(Bench.Tue, 30).FreeStarts.Contains(Bench.At(Bench.Tue, 10, 15)))
        Assert.IsTrue(rig.Availability.GetDay(Bench.Tue, 30, a.AppointmentId).FreeStarts.Contains(Bench.At(Bench.Tue, 10, 15)))
    End Sub

    <TestMethod>
    Public Sub CopyText_IsReadyToPaste_AndHasNoClientDetails()
        Dim rig As New Bench()
        rig.Repo.Seed(Bench.At(Bench.Tue, 9, 0), 480)                   ' leaves 5:05–6:00 PM
        Dim day = rig.Availability.GetDay(Bench.Tue, 30)
        Dim text = AvailabilityService.CopyText(day, "Family / Barkada")
        Dim en = Globalization.CultureInfo.GetCultureInfo("en-US")
        Assert.AreEqual($"Available on {Bench.Tue.ToString("ddd, MMM d", en)} for Family / Barkada (30 min): 5:05, 5:15, 5:30 PM", text)
        Assert.IsFalse(text.Contains("Rhea"))
        rig.Repo.Seed(Bench.At(Bench.Tue.AddDays(1), 9, 0), 540)
        StringAssert.StartsWith(AvailabilityService.CopyText(rig.Availability.GetDay(Bench.Tue.AddDays(1), 30), "Family / Barkada"), "Sorry,")
        Dim morning = rig.Availability.GetDay(Bench.Tue.AddDays(2), 30)
        StringAssert.Contains(AvailabilityService.CopyText(morning, "X"), "AM; ")
    End Sub

End Class

' =====================================================================================
' Appointments: booking, snapshots, ref codes, workflow, reschedule, edit
' =====================================================================================
<TestClass>
Public Class AppointmentServiceTests

    <TestMethod>
    Public Sub Create_ComputesEnd_AndSnapshotsPriceAndMinutes()
        Dim rig As New Bench()
        Dim input = rig.Input(Bench.At(Bench.Tue, 10, 0), Bench.Family, 1, {(Bench.Add10, 1), (Bench.AddPax, 2)})
        input.PaxCount = 6
        Dim r = rig.Appointments.Create(Sessions.Staff, input)
        Assert.IsTrue(r.Ok, r.Message)
        Assert.AreEqual(Bench.At(Bench.Tue, 10, 40), r.Value.EndAt, "30 + 10 minutes; the pax add-on adds none.")
        Dim row = rig.Repo.Find(r.Value.AppointmentId)
        Assert.AreEqual(1100D, row.QuotedTotal, "800 + 100 + 2 × 100.")
        Assert.AreEqual(2, row.Lines.Count)
        Assert.AreEqual(100D, row.Lines.Single(Function(l) l.AddonId = Bench.AddPax).UnitPrice)
        Assert.AreEqual(AppointmentStatus.Pending, row.Status)
        Assert.IsNull(row.Log.Single().FromStatus, "The first log row has no 'from' status.")
        ' Later price changes don't rewrite the booking.
        rig.Catalog.Packages.Single(Function(p) p.PackageId = Bench.Family).BasePrice = 999D
        Assert.AreEqual(1100D, rig.Appointments.GetDetail(row.Id).QuotedTotal)
        Assert.AreEqual(1, rig.Repo.Audits.Count)
        StringAssert.Contains(rig.Repo.Audits(0).Details, row.RefCode)
    End Sub

    <TestMethod>
    Public Sub Quote_SumsMinutesAndPrices()
        Dim rig As New Bench()
        Dim q = rig.Appointments.Quote(Bench.BirthdayTreat, {New AddonChoice With {.AddonId = Bench.Add5, .Qty = 2}, New AddonChoice With {.AddonId = Bench.Add5, .Qty = 1}})
        Assert.AreEqual(30, q.DurationMin, "15 + 3 × 5; duplicate lines merge.")
        Assert.AreEqual(400D, q.Total)
        Assert.AreEqual(1, q.Lines.Count)
    End Sub

    <TestMethod>
    Public Sub RefCodes_CountPerMonth_WithTheStudioPrefix()
        Dim rig As New Bench()
        Assert.AreEqual("LS-2702-0001", rig.Book(Bench.At(Bench.Tue, 9, 0)).RefCode)
        Assert.AreEqual("LS-2702-0002", rig.Book(Bench.At(Bench.Tue, 10, 0)).RefCode)
        rig.Clock.SetNow(New DateTime(2027, 3, 1, 8, 0, 0))
        Assert.AreEqual("LS-2703-0001", rig.Book(Bench.At(Bench.Tue, 11, 0)).RefCode, "Numbers restart each month.")
        rig.Repo.Prefix = "hl"
        Assert.AreEqual("HL-2703-0002", rig.Book(Bench.At(Bench.Tue, 12, 0)).RefCode)
        Assert.AreEqual("LS-2612-12345", RefCodes.Format("LS", "2612", 12345))
    End Sub

    <TestMethod>
    Public Sub Create_AnotherPcBookedTheTimeFirst_IsRefusedInsideTheSave()
        Dim rig As New Bench()
        Dim day = rig.Availability.GetDay(Bench.Tue, 15)
        Assert.IsTrue(day.FreeStarts.Contains(Bench.At(Bench.Tue, 10, 0)))
        rig.Repo.Seed(Bench.At(Bench.Tue, 10, 0), 30, AppointmentStatus.Pending, 2, "LS-2702-0099")   ' the other PC
        Dim r = rig.Appointments.Create(Sessions.Staff, rig.Input(Bench.At(Bench.Tue, 10, 0)))
        Assert.IsFalse(r.Ok)
        Assert.AreEqual("time", r.Field)
        StringAssert.Contains(r.Message, "LS-2702-0099")
        Assert.AreEqual(1, rig.Repo.Rows.Count, "Nothing was written.")
    End Sub

    <TestMethod>
    Public Sub Create_ValidatesTheForm()
        Dim rig As New Bench()
        Dim t = Bench.At(Bench.Tue, 10, 0)
        Assert.AreEqual("client", rig.Appointments.Create(Sessions.Staff, rig.Input(t, clientId:=0)).Field)
        Assert.AreEqual("client", rig.Appointments.Create(Sessions.Staff, rig.Input(t, clientId:=3)).Field, "Archived clients can't be booked.")
        Assert.AreEqual("package", rig.Appointments.Create(Sessions.Staff, rig.Input(t, packageId:=0)).Field)
        rig.Catalog.Packages(0).IsActive = False
        Assert.AreEqual("package", rig.Appointments.Create(Sessions.Staff, rig.Input(t, Bench.StudentPromo)).Field)
        Assert.AreEqual("time", rig.Appointments.Create(Sessions.Staff, rig.Input(Nothing)).Field)
        Dim pax = rig.Input(t) : pax.PaxCount = 0
        Assert.AreEqual("pax", rig.Appointments.Create(Sessions.Staff, pax).Field)
        Dim many = rig.Input(t, Bench.BirthdayTreat, 1, {(Bench.Add5, 21)})
        Assert.AreEqual("addons", rig.Appointments.Create(Sessions.Staff, many).Field)
        Dim ph = rig.Input(t) : ph.PhotographerId = 99
        Assert.AreEqual("photographer", rig.Appointments.Create(Sessions.Staff, ph).Field)
        Assert.IsFalse(rig.Appointments.Create(Nothing, rig.Input(t)).Ok, "Sign in first.")
        Assert.AreEqual(0, rig.Repo.Rows.Count)
    End Sub

    <TestMethod>
    Public Sub Workflow_TransitionTable()
        Dim allowedMoves = {
            (AppointmentStatus.Pending, AppointmentStatus.Confirmed), (AppointmentStatus.Pending, AppointmentStatus.Cancelled),
            (AppointmentStatus.Pending, AppointmentStatus.Rescheduled), (AppointmentStatus.Confirmed, AppointmentStatus.CheckedIn),
            (AppointmentStatus.Confirmed, AppointmentStatus.Cancelled), (AppointmentStatus.Confirmed, AppointmentStatus.Rescheduled),
            (AppointmentStatus.CheckedIn, AppointmentStatus.Completed)}
        Dim all = [Enum].GetValues(GetType(AppointmentStatus)).Cast(Of AppointmentStatus)().ToArray()
        For Each f In all
            For Each t In all
                Assert.AreEqual(allowedMoves.Contains((f, t)), StatusWorkflow.CanMove(f, t), $"{f} → {t}")
            Next
        Next
        Assert.IsTrue(StatusWorkflow.IsFinal(AppointmentStatus.Completed))
        Assert.IsFalse(StatusWorkflow.IsFinal(AppointmentStatus.CheckedIn))
    End Sub

    <TestMethod>
    Public Sub Workflow_ConfirmCheckInComplete_LogsEveryStep_CheckInOnlyOnTheDay()
        Dim rig As New Bench()
        Dim a = rig.Book(Bench.At(Bench.Tue, 10, 0))
        Assert.IsFalse(rig.Appointments.CheckIn(Sessions.Staff, a.AppointmentId).Ok, "Pending can't be checked in.")
        Assert.IsTrue(rig.Appointments.Confirm(Sessions.Staff, a.AppointmentId).Ok)
        Dim early = rig.Appointments.CheckIn(Sessions.Staff, a.AppointmentId)
        Assert.IsFalse(early.Ok)
        StringAssert.Contains(early.Message, "on the day")
        rig.Clock.SetNow(Bench.At(Bench.Tue, 9, 50))
        Assert.IsTrue(rig.Appointments.CheckIn(Sessions.Staff, a.AppointmentId).Ok)
        Assert.IsFalse(rig.Appointments.Cancel(Sessions.Staff, a.AppointmentId, "Changed mind").Ok, "Checked-in can only be completed.")
        Assert.IsTrue(rig.Appointments.Complete(Sessions.Staff, a.AppointmentId).Ok)
        Assert.IsFalse(rig.Appointments.Confirm(Sessions.Staff, a.AppointmentId).Ok, "Completed is final.")
        Dim log = rig.Appointments.GetDetail(a.AppointmentId).Log
        CollectionAssert.AreEqual({AppointmentStatus.Pending, AppointmentStatus.Confirmed, AppointmentStatus.CheckedIn, AppointmentStatus.Completed},
                                  log.Select(Function(l) l.ToStatus).ToArray())
        Assert.AreEqual(AppointmentStatus.CheckedIn, log.Last().FromStatus)
        Assert.AreEqual(4, rig.Repo.Audits.Count)
    End Sub

    <TestMethod>
    Public Sub AllowedActions_FollowStatusAndDay()
        Dim tue = Bench.At(Bench.Tue, 10, 0)
        Assert.AreEqual(AppointmentActions.Confirm Or AppointmentActions.Cancel Or AppointmentActions.Reschedule Or AppointmentActions.Edit,
                        StatusWorkflow.Allowed(AppointmentStatus.Pending, tue, Bench.BaseNow))
        Assert.AreEqual(0, CInt(StatusWorkflow.Allowed(AppointmentStatus.Confirmed, tue, Bench.BaseNow) And AppointmentActions.CheckIn))
        Assert.AreNotEqual(0, CInt(StatusWorkflow.Allowed(AppointmentStatus.Confirmed, tue, Bench.Tue) And AppointmentActions.CheckIn))
        Assert.AreEqual(AppointmentActions.Complete, StatusWorkflow.Allowed(AppointmentStatus.CheckedIn, tue, Bench.Tue))
        Assert.AreEqual(AppointmentActions.None, StatusWorkflow.Allowed(AppointmentStatus.Cancelled, tue, Bench.Tue))
    End Sub

    <TestMethod>
    Public Sub Cancel_NeedsAReason_AndFreesTheTime()
        Dim rig As New Bench()
        Dim a = rig.Book(Bench.At(Bench.Tue, 10, 0), Bench.Family)
        Assert.IsFalse(rig.Availability.GetDay(Bench.Tue, 30).FreeStarts.Contains(Bench.At(Bench.Tue, 10, 0)))
        Dim noReason = rig.Appointments.Cancel(Sessions.Staff, a.AppointmentId, "   ")
        Assert.IsFalse(noReason.Ok)
        Assert.AreEqual("reason", noReason.Field)
        Assert.AreEqual("reason", rig.Appointments.Cancel(Sessions.Staff, a.AppointmentId, New String("x"c, 201)).Field)
        Assert.IsTrue(rig.Appointments.Cancel(Sessions.Staff, a.AppointmentId, "Did not arrive").Ok)
        Dim d = rig.Appointments.GetDetail(a.AppointmentId)
        Assert.AreEqual(AppointmentStatus.Cancelled, d.Status)
        Assert.AreEqual("Did not arrive", d.CancelReason)
        Assert.AreEqual("Did not arrive", d.Log.Last().Remark)
        Assert.IsTrue(rig.Availability.GetDay(Bench.Tue, 30).FreeStarts.Contains(Bench.At(Bench.Tue, 10, 0)))
        Assert.IsFalse(rig.Appointments.Cancel(Sessions.Staff, a.AppointmentId, "again").Ok, "Cancelled is final.")
    End Sub

    <TestMethod>
    Public Sub StatusChange_LosingARace_ChangesNothing()
        Dim rig As New Bench()
        Dim a = rig.Book(Bench.At(Bench.Tue, 10, 0))
        ' Another PC cancels between this PC reading the row and writing it.
        Dim row = rig.Repo.Find(a.AppointmentId)
        Dim raced = rig.Repo.ChangeStatus(a.AppointmentId, AppointmentStatus.Confirmed, AppointmentStatus.CheckedIn, Nothing, Nothing, 1, Nothing)
        Assert.IsFalse(raced, "The expected 'from' status no longer matches.")
        Assert.AreEqual(AppointmentStatus.Pending, row.Status)
    End Sub

    <TestMethod>
    Public Sub Reschedule_LinksBothWays_NewRefCode_AndMayOverlapItsOwnOldTime()
        Dim rig As New Bench()
        Dim a = rig.Book(Bench.At(Bench.Tue, 10, 0), Bench.Family)
        Assert.IsTrue(rig.Appointments.Confirm(Sessions.Staff, a.AppointmentId).Ok)
        Dim r = rig.Appointments.Reschedule(Sessions.Staff, a.AppointmentId, rig.Input(Bench.At(Bench.Tue, 10, 15), Bench.Family, clientId:=2))
        Assert.IsTrue(r.Ok, r.Message)
        Assert.AreNotEqual(a.RefCode, r.Value.RefCode)
        Dim oldD = rig.Appointments.GetDetail(a.AppointmentId)
        Dim newD = rig.Appointments.GetDetail(r.Value.AppointmentId)
        Assert.AreEqual(AppointmentStatus.Rescheduled, oldD.Status)
        Assert.AreEqual(newD.RefCode, oldD.RescheduledToRef)
        Assert.AreEqual(a.AppointmentId, newD.RescheduledFromId)
        Assert.AreEqual(1, newD.ClientId, "A reschedule keeps the client.")
        Assert.AreEqual(AppointmentStatus.Pending, newD.Status)
        Assert.AreEqual(AppointmentStatus.Confirmed, oldD.Log.Last().FromStatus)
        StringAssert.Contains(newD.Log.Single().Remark, a.RefCode)
        Assert.IsFalse(rig.Availability.GetDay(Bench.Tue, 30).FreeStarts.Contains(Bench.At(Bench.Tue, 10, 15)))
        Assert.IsTrue(rig.Availability.GetDay(Bench.Tue, 15).FreeStarts.Contains(Bench.At(Bench.Tue, 9, 50)), "The old 10:00 hold is released.")
        Assert.IsFalse(rig.Appointments.Reschedule(Sessions.Staff, a.AppointmentId, rig.Input(Bench.At(Bench.Tue, 15, 0), Bench.Family)).Ok, "Rescheduled is final.")
    End Sub

    <TestMethod>
    Public Sub Reschedule_IntoAnotherBooking_IsRefused_AndTheOldOneStays()
        Dim rig As New Bench()
        Dim a = rig.Book(Bench.At(Bench.Tue, 10, 0))
        rig.Book(Bench.At(Bench.Tue, 14, 0))
        Dim r = rig.Appointments.Reschedule(Sessions.Staff, a.AppointmentId, rig.Input(Bench.At(Bench.Tue, 14, 5)))
        Assert.IsFalse(r.Ok)
        Assert.AreEqual("time", r.Field)
        Assert.AreEqual(AppointmentStatus.Pending, rig.Repo.Find(a.AppointmentId).Status)
        Assert.AreEqual(2, rig.Repo.Rows.Count)
        Assert.AreEqual("time", rig.Appointments.Reschedule(Sessions.Staff, a.AppointmentId, rig.Input(Bench.At(Bench.Tue, 10, 0))).Field, "Same time isn't a reschedule.")
    End Sub

    <TestMethod>
    Public Sub Edit_KeepsTheSnapshot_RechecksOnlyALongerSession()
        Dim rig As New Bench()
        Dim a = rig.Book(Bench.At(Bench.Tue, 10, 0))                    ' Birthday Treat 15 min, ₱250
        rig.Repo.Seed(Bench.At(Bench.Tue, 10, 45), 30)
        rig.Catalog.Packages.Single(Function(p) p.PackageId = Bench.BirthdayTreat).BasePrice = 300D

        ' Notes only: the price at booking time stays.
        Dim notes = rig.Input(Bench.At(Bench.Tue, 10, 0)) : notes.AppointmentId = a.AppointmentId : notes.Notes = "Bring a cake"
        Assert.IsTrue(rig.Appointments.Update(Sessions.Staff, notes).Ok)
        Assert.AreEqual(250D, rig.Repo.Find(a.AppointmentId).QuotedTotal)
        Assert.AreEqual("Bring a cake", rig.Repo.Find(a.AppointmentId).Notes)

        ' +10 minutes ends 10:25, +5 buffer = 10:30 < 10:45: fits, and re-prices from the current list.
        Dim longer = rig.Input(Bench.At(Bench.Tue, 10, 0), Bench.BirthdayTreat, 1, {(Bench.Add10, 1)}) : longer.AppointmentId = a.AppointmentId
        Dim ok = rig.Appointments.Update(Sessions.Staff, longer)
        Assert.IsTrue(ok.Ok, ok.Message)
        Assert.AreEqual(Bench.At(Bench.Tue, 10, 25), rig.Repo.Find(a.AppointmentId).EndAt)
        Assert.AreEqual(400D, rig.Repo.Find(a.AppointmentId).QuotedTotal)

        ' +30 minutes ends 10:45: runs into the next booking.
        Dim tooLong = rig.Input(Bench.At(Bench.Tue, 10, 0), Bench.BirthdayTreat, 1, {(Bench.Add10, 3)}) : tooLong.AppointmentId = a.AppointmentId
        Dim bad = rig.Appointments.Update(Sessions.Staff, tooLong)
        Assert.IsFalse(bad.Ok)
        Assert.AreEqual("time", bad.Field)
        Assert.AreEqual(Bench.At(Bench.Tue, 10, 25), rig.Repo.Find(a.AppointmentId).EndAt, "Nothing changed.")

        ' Moving the time isn't an edit.
        Dim moved = rig.Input(Bench.At(Bench.Tue, 11, 0)) : moved.AppointmentId = a.AppointmentId
        StringAssert.Contains(rig.Appointments.Update(Sessions.Staff, moved).Message, "Reschedule")
    End Sub

    <TestMethod>
    Public Sub Edit_TodaysStartedSession_NotesStillSave()
        Dim rig As New Bench()
        Dim a = rig.Book(Bench.At(Bench.Tue, 10, 0))
        Assert.IsTrue(rig.Appointments.Confirm(Sessions.Staff, a.AppointmentId).Ok)
        rig.Clock.SetNow(Bench.At(Bench.Tue, 10, 10))
        Dim edit = rig.Input(Bench.At(Bench.Tue, 10, 0)) : edit.AppointmentId = a.AppointmentId : edit.Notes = "Late by 5 min"
        Dim r = rig.Appointments.Update(Sessions.Staff, edit)
        Assert.IsTrue(r.Ok, r.Message)
    End Sub

    <TestMethod>
    Public Sub BuildFilter_Periods()
        Dim now = New DateTime(2027, 3, 3, 15, 0, 0)    ' a Wednesday
        Dim today = AppointmentService.BuildFilter("", AppointmentPeriod.Today, Nothing, now)
        Assert.AreEqual(now.Date, today.FromDate)
        Assert.AreEqual(now.Date.AddDays(1), today.ToDate)
        Dim week = AppointmentService.BuildFilter("", AppointmentPeriod.ThisWeek, Nothing, now)
        Assert.AreEqual(DayOfWeek.Monday, week.FromDate.Value.DayOfWeek)
        Assert.AreEqual(7, (week.ToDate.Value - week.FromDate.Value).Days)
        Assert.IsFalse(AppointmentService.BuildFilter("", AppointmentPeriod.Upcoming, Nothing, now).ToDate.HasValue)
        Assert.IsTrue(AppointmentService.BuildFilter("", AppointmentPeriod.All, Nothing, now).NewestFirst)
    End Sub

End Class
