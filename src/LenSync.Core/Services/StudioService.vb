Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>
    ''' Studio settings (PLAN.md §6.7): profile and logo, business hours, closed dates.
    ''' Everyone can read them; only the Owner changes them.
    ''' </summary>
    Public NotInheritable Class StudioService

        Public Shared ReadOnly SlotSteps As Integer() = {5, 10, 15}
        Public Shared ReadOnly BufferChoices As Integer() = {0, 5, 10, 15, 20, 30}
        Public Shared ReadOnly IdleLockChoices As Integer() = {5, 10, 15, 30, 60}
        Public Const MaxLogoBytes As Integer = 512 * 1024

        Private ReadOnly _repo As IStudioSettingsRepository
        Private ReadOnly _clock As IClock

        Public Sub New(repo As IStudioSettingsRepository, Optional timeSource As IClock = Nothing)
            _repo = repo
            _clock = If(timeSource, Common.Clock.Current)
        End Sub

        ' ---------------------------------------------------------------- profile
        Public Function GetProfile() As StudioProfile
            Return _repo.GetProfile()
        End Function

        Public Function GetLogo() As Byte()
            Return _repo.GetLogo()
        End Function

        ''' <summary>Field names as SetupService.ValidateProfile plus slotStep, buffer, idleLock.</summary>
        Public Shared Function ValidateProfile(p As StudioProfile) As Result
            Dim basic = SetupService.ValidateProfile(p)
            If Not basic.Ok Then Return basic
            If Not SlotSteps.Contains(p.SlotStepMin) Then Return Result.Fail("Choose 5, 10 or 15 minutes.", "slotStep")
            If Not BufferChoices.Contains(p.BufferMin) Then Return Result.Fail("Choose a buffer from the list.", "buffer")
            If Not IdleLockChoices.Contains(p.IdleLockMin) Then Return Result.Fail("Choose a time from the list.", "idleLock")
            Return ValidateTerms(p.TermsText)
        End Function

        ''' <summary>The slip's terms and conditions (v1.7). Blank means the standard text. Field name: terms.</summary>
        Public Shared Function ValidateTerms(text As String) As Result
            Dim n = StudioTerms.Normalize(text)
            If n Is Nothing Then Return Result.Success()
            If n.Length > StudioTerms.MaxLength Then
                Return Result.Fail($"Use at most {StudioTerms.MaxLength:N0} characters so the slip still fits one page (now {n.Length:N0}).", "terms")
            End If
            If StudioTerms.LineCount(n) > StudioTerms.MaxLines Then
                Return Result.Fail($"Use at most {StudioTerms.MaxLines} lines so the slip still fits one page.", "terms")
            End If
            Return Result.Success()
        End Function

        Public Function SaveProfile(session As SessionUser, p As StudioProfile) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStudio)
            If Not allowed.Ok Then Return allowed
            Dim v = ValidateProfile(p)
            If Not v.Ok Then Return v
            Dim clean As New StudioProfile With {
                .StudioName = p.StudioName.Trim(), .Address = Validators.Clean(p.Address), .ContactNo = Validators.Clean(p.ContactNo),
                .Email = Validators.Clean(p.Email), .RefPrefix = p.RefPrefix, .SlotStepMin = p.SlotStepMin, .BufferMin = p.BufferMin,
                .IdleLockMin = p.IdleLockMin, .TermsText = StudioTerms.Normalize(p.TermsText)}
            Dim terms = If(clean.TermsText Is Nothing, "standard terms", $"own terms ({clean.TermsText.Length:N0} characters)")
            _repo.UpdateProfile(clean, CatalogService.Entry(session, AuditActions.StudioUpdated, "studio_profile", 1,
                $"{clean.StudioName} · prefix {clean.RefPrefix} · slots {clean.SlotStepMin} min · buffer {clean.BufferMin} min · {terms}"))
            Return Result.Success("Studio profile saved.")
        End Function

        ''' <summary>Saves an already-resized PNG (the UI shrinks it first). Nothing removes the logo.</summary>
        Public Function SaveLogo(session As SessionUser, png As Byte()) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStudio)
            If Not allowed.Ok Then Return allowed
            If png IsNot Nothing AndAlso png.Length > MaxLogoBytes Then Return Result.Fail("The logo is still larger than 512 KB. Choose a smaller image.", "logo")
            _repo.SaveLogo(png, CatalogService.Entry(session, AuditActions.LogoChanged, "studio_profile", 1, If(png Is Nothing, "Logo removed.", $"Logo updated ({png.Length \ 1024} KB).")))
            Return Result.Success(If(png Is Nothing, "Logo removed.", "Logo saved."))
        End Function

        ' ---------------------------------------------------------------- hours and closed dates
        Public Function GetHours() As List(Of BusinessHour)
            Dim hours = _repo.GetHours()
            ' Fill any missing weekday (hand-imported databases) so the form always shows seven rows.
            For Each d In BusinessHour.Defaults()
                If Not hours.Any(Function(h) h.Weekday = d.Weekday) Then hours.Add(d)
            Next
            Return hours.OrderBy(Function(h) h.Weekday).ToList()
        End Function

        Public Function SaveHours(session As SessionUser, hours As IList(Of BusinessHour)) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStudio)
            If Not allowed.Ok Then Return allowed
            Dim v = SetupService.ValidateHours(hours)
            If Not v.Ok Then Return v
            Dim summary = String.Join(", ", hours.OrderBy(Function(h) h.Weekday).Select(
                Function(h) h.DayName.Substring(0, 3) & " " & If(h.IsClosed, "closed", $"{DateTime.Today.Add(h.OpensAt):h:mm tt}–{DateTime.Today.Add(h.ClosesAt):h:mm tt}")))
            _repo.SaveHours(hours.OrderBy(Function(h) h.Weekday).ToList(), CatalogService.Entry(session, AuditActions.HoursUpdated, "business_hours", Nothing, summary))
            Return Result.Success("Business hours saved.")
        End Function

        ''' <summary>Closed dates from today on, or all of them.</summary>
        Public Function ListClosedDates(includePast As Boolean) As List(Of ClosedDate)
            Return _repo.ListClosedDates(If(includePast, CType(Nothing, DateTime?), _clock.Now.Date))
        End Function

        ''' <summary>Field names: date, reason.</summary>
        Public Function AddClosedDate(session As SessionUser, d As DateTime, reason As String) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStudio)
            If Not allowed.Ok Then Return allowed
            If d.Date < _clock.Now.Date Then Return Result.Fail("Pick today or a later date.", "date")
            Dim r = Validators.Clean(reason)
            If r IsNot Nothing AndAlso r.Length > 120 Then Return Result.Fail("Use at most 120 characters.", "reason")
            If _repo.ClosedDateExists(d) Then Return Result.Fail($"{d:MMM d, yyyy} is already a closed date.", "date")
            _repo.AddClosedDate(New ClosedDate With {.Date = d.Date, .Reason = r},
                                CatalogService.Entry(session, AuditActions.ClosedDateAdded, "closed_dates", Nothing, $"{d:yyyy-MM-dd} {If(r, "")}".Trim()))
            Return Result.Success($"{d:MMM d, yyyy} marked closed.")
        End Function

        Public Function RemoveClosedDate(session As SessionUser, d As DateTime) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStudio)
            If Not allowed.Ok Then Return allowed
            If Not _repo.ClosedDateExists(d) Then Return Result.Success()
            _repo.RemoveClosedDate(d, CatalogService.Entry(session, AuditActions.ClosedDateRemoved, "closed_dates", Nothing, d.ToString("yyyy-MM-dd")))
            Return Result.Success($"{d:MMM d, yyyy} is open again.")
        End Function

        ' ---------------------------------------------------------------- daily limits (v1.6)
        ''' <summary>The highest limit a day can have; beyond it a limit means nothing in one studio space.</summary>
        Public Const MaxDailyLimit As Integer = 50

        ''' <summary>
        ''' Sets the every-day limit: the most sessions the studio takes on any day. Nothing removes the limit
        ''' (the day's hours are then the only limit). Field name: max.
        ''' </summary>
        Public Function SaveMaxSessionsPerDay(session As SessionUser, max As Integer?) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStudio)
            If Not allowed.Ok Then Return allowed
            If max.HasValue AndAlso (max.Value < 1 OrElse max.Value > MaxDailyLimit) Then
                Return Result.Fail($"Enter a number from 1 to {MaxDailyLimit}, or leave it blank for no limit.", "max")
            End If
            _repo.SaveMaxSessionsPerDay(max, CatalogService.Entry(session, AuditActions.DailyLimitChanged, "studio_profile", 1,
                If(max.HasValue, $"Every day: at most {max.Value} sessions", "Every day: no limit")))
            Return Result.Success(If(max.HasValue, $"The studio now takes at most {max.Value} {If(max.Value = 1, "session", "sessions")} a day.", "No daily limit. The opening hours decide how many sessions fit."))
        End Function

        ''' <summary>Date limits from today on, or all of them.</summary>
        Public Function ListDayLimits(includePast As Boolean) As List(Of DayLimit)
            Return _repo.ListDayLimits(If(includePast, CType(Nothing, DateTime?), _clock.Now.Date))
        End Function

        ''' <summary>
        ''' Sets the limit for one date (adds it, or replaces the date's limit). It overrides the every-day limit on that
        ''' date, up or down. Field names: date, max, note.
        ''' </summary>
        Public Function SetDayLimit(session As SessionUser, d As DateTime, max As Integer, note As String) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStudio)
            If Not allowed.Ok Then Return allowed
            If d.Date < _clock.Now.Date Then Return Result.Fail("Pick today or a later date.", "date")
            If max < 1 OrElse max > MaxDailyLimit Then Return Result.Fail($"Enter a number from 1 to {MaxDailyLimit}.", "max")
            Dim n = Validators.Clean(note)
            If n IsNot Nothing AndAlso n.Length > 120 Then Return Result.Fail("Use at most 120 characters.", "note")
            _repo.SaveDayLimit(New DayLimit With {.Date = d.Date, .MaxSessions = max, .Note = n},
                               CatalogService.Entry(session, AuditActions.DayLimitSet, "day_limits", Nothing, $"{d:yyyy-MM-dd} at most {max} {If(n, "")}".Trim()))
            Return Result.Success($"{d:MMM d, yyyy}: at most {max} {If(max = 1, "session", "sessions")}.")
        End Function

        Public Function RemoveDayLimit(session As SessionUser, d As DateTime) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageStudio)
            If Not allowed.Ok Then Return allowed
            _repo.RemoveDayLimit(d, CatalogService.Entry(session, AuditActions.DayLimitRemoved, "day_limits", Nothing, d.ToString("yyyy-MM-dd")))
            Return Result.Success($"{d:MMM d, yyyy} uses the every-day limit again.")
        End Function

    End Class

End Namespace
