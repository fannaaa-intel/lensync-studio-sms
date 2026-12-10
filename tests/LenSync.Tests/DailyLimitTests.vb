Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models
Imports LenSync.Core.Services
Imports Microsoft.VisualStudio.TestTools.UnitTesting

''' <summary>v1.6 daily session limits: every-day limit, date limits, and one rule for the calendar and the save.</summary>
<TestClass>
Public Class DailyLimitTests

    <TestMethod>
    Public Sub NoLimit_ByDefault_HoursAreTheOnlyLimit()
        Dim rig As New Bench()
        Dim snap = rig.Repo.LoadSchedule(Bench.Tue, Bench.Tue.AddDays(1))
        Assert.IsFalse(ScheduleRules.SessionLimit(snap, Bench.Tue).HasValue)
        Dim day = rig.Availability.GetDay(Bench.Tue, 15)
        Assert.IsFalse(day.SessionLimit.HasValue)
        Assert.IsFalse(day.LimitReached)
    End Sub

    <TestMethod>
    Public Sub EveryDayLimit_FillsTheDay_AndTheSaveRefusesTheNextBooking()
        Dim rig As New Bench()
        rig.Repo.MaxSessionsPerDay = 2
        rig.Book(Bench.At(Bench.Tue, 9, 0))
        Dim day = rig.Availability.GetDay(Bench.Tue, 15)
        Assert.AreEqual(DayState.Open, day.State, "One of two booked: still open.")
        Assert.AreEqual(1, day.SessionsBooked)
        rig.Book(Bench.At(Bench.Tue, 11, 0))
        day = rig.Availability.GetDay(Bench.Tue, 15)
        Assert.AreEqual(DayState.Full, day.State)
        Assert.IsTrue(day.LimitReached)
        Assert.AreEqual(0, day.Chips.Count, "A full day offers no time.")
        Assert.AreEqual("Full (limit)", day.Label)
        Dim r = rig.Appointments.Create(Sessions.Staff, rig.Input(Bench.At(Bench.Tue, 15, 0)))
        Assert.IsFalse(r.Ok)
        Assert.AreEqual("time", r.Field)
        StringAssert.Contains(r.Message, "the most the studio takes that day")
        Assert.IsTrue(rig.Availability.GetDay(Bench.Tue.AddDays(1), 15).Chips.Count > 0, "Other days aren't affected.")
    End Sub

    <TestMethod>
    Public Sub DateLimit_OverridesTheEveryDayLimit_UpAndDown()
        Dim rig As New Bench()
        rig.Repo.MaxSessionsPerDay = 1
        Dim wed = Bench.Tue.AddDays(1)
        rig.Repo.DayLimits.Add(New DayLimit With {.Date = Bench.Tue, .MaxSessions = 3})
        rig.Book(Bench.At(Bench.Tue, 9, 0))
        rig.Book(Bench.At(Bench.Tue, 10, 0))
        Assert.AreEqual(DayState.Open, rig.Availability.GetDay(Bench.Tue, 15).State, "Tuesday takes 3.")
        rig.Book(Bench.At(wed, 9, 0))
        Assert.IsTrue(rig.Availability.GetDay(wed, 15).LimitReached, "Wednesday uses the every-day limit of 1.")
        rig.Repo.DayLimits.Add(New DayLimit With {.Date = wed.AddDays(1), .MaxSessions = 1})
        rig.Repo.MaxSessionsPerDay = Nothing
        rig.Book(Bench.At(wed.AddDays(1), 9, 0))
        Assert.IsTrue(rig.Availability.GetDay(wed.AddDays(1), 15).LimitReached, "A date limit works without an every-day limit.")
    End Sub

    <TestMethod>
    Public Sub OnlyActiveSessions_Count_AndAMoveWithinTheDayIsAllowed()
        Dim rig As New Bench()
        rig.Repo.MaxSessionsPerDay = 1
        rig.Repo.Seed(Bench.At(Bench.Tue, 9, 0), 15, AppointmentStatus.Cancelled)
        Dim a = rig.Book(Bench.At(Bench.Tue, 10, 0))
        Assert.IsTrue(rig.Availability.GetDay(Bench.Tue, 15).LimitReached)
        ' Rescheduling the day's only session to another time that day doesn't count it twice.
        Dim day = rig.Availability.GetDay(Bench.Tue, 15, excludeId:=a.AppointmentId)
        Assert.IsFalse(day.LimitReached)
        Dim r = rig.Appointments.Reschedule(Sessions.Staff, a.AppointmentId, rig.Input(Bench.At(Bench.Tue, 14, 0)))
        Assert.IsTrue(r.Ok, r.Message)
    End Sub

    <TestMethod>
    Public Sub OfferedTimes_AreExactlyTheBookableTimes_WithALimit()
        Dim rig As New Bench()
        rig.Repo.MaxSessionsPerDay = 2
        rig.Book(Bench.At(Bench.Tue, 9, 0))
        rig.Book(Bench.At(Bench.Tue, 13, 0))
        Dim snap = rig.Repo.LoadSchedule(Bench.Tue.AddDays(-1), Bench.Tue.AddDays(2))
        For Each s In ScheduleRules.CandidateStarts(snap, Bench.Tue, 15, Bench.BaseNow)
            Assert.AreEqual(SlotProblem.DayLimit, ScheduleRules.Check(snap, s, 15, Bench.BaseNow).Problem)
        Next
    End Sub

    <TestMethod>
    Public Sub Settings_OwnerOnly_RangeChecked_AndDateLimitsReplace()
        Dim repo As New FakeStudioSettingsRepository()
        Dim svc As New StudioService(repo, New FixedClock(New DateTime(2026, 12, 1, 10, 0, 0)))
        Assert.IsFalse(svc.SaveMaxSessionsPerDay(Sessions.Staff, 10).Ok)
        Assert.AreEqual("max", svc.SaveMaxSessionsPerDay(Sessions.Owner, 0).Field)
        Assert.AreEqual("max", svc.SaveMaxSessionsPerDay(Sessions.Owner, StudioService.MaxDailyLimit + 1).Field)
        Assert.IsTrue(svc.SaveMaxSessionsPerDay(Sessions.Owner, 10).Ok)
        Assert.AreEqual(10, repo.Profile.MaxSessionsPerDay)
        Assert.IsTrue(svc.SaveMaxSessionsPerDay(Sessions.Owner, Nothing).Ok)
        Assert.IsFalse(repo.Profile.MaxSessionsPerDay.HasValue)

        Dim xmasEve = New DateTime(2026, 12, 24)
        Assert.AreEqual("date", svc.SetDayLimit(Sessions.Owner, New DateTime(2026, 11, 30), 5, Nothing).Field)
        Assert.AreEqual("max", svc.SetDayLimit(Sessions.Owner, xmasEve, 0, Nothing).Field)
        Assert.IsFalse(svc.SetDayLimit(Sessions.Staff, xmasEve, 5, Nothing).Ok)
        Assert.IsTrue(svc.SetDayLimit(Sessions.Owner, xmasEve, 5, "Half day").Ok)
        Assert.IsTrue(svc.SetDayLimit(Sessions.Owner, xmasEve, 4, Nothing).Ok)
        Assert.AreEqual(4, svc.ListDayLimits(False).Single().MaxSessions, "Setting a date again replaces its limit.")
        Assert.IsFalse(svc.RemoveDayLimit(Sessions.Staff, xmasEve).Ok)
        Assert.IsTrue(svc.RemoveDayLimit(Sessions.Owner, xmasEve).Ok)
        Assert.AreEqual(0, svc.ListDayLimits(True).Count)
        Assert.AreEqual(5, repo.Audits.Count, "Refused changes write no audit row.")
    End Sub

    <TestMethod>
    Public Sub Schema_HasTheV16Additions_AndOldDatabasesUpgradeInPlace()
        CollectionAssert.Contains(SqlScripts.RequiredTables, "day_limits")
        CollectionAssert.Contains(SqlScripts.UpgradeTables, "day_limits")
        Assert.IsTrue(SqlScripts.UpgradeColumns.Any(Function(c) c.Table = "studio_profile" AndAlso c.Column = "max_sessions_per_day"))
        Dim schema = SqlScripts.ReadResource(SqlScripts.SchemaResource)
        StringAssert.Contains(schema, "max_sessions_per_day")
        StringAssert.Contains(schema, "CREATE TABLE IF NOT EXISTS day_limits")
    End Sub

End Class
