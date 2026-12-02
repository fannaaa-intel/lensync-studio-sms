Option Strict On
Option Explicit On
Option Infer On

Imports System.Globalization
Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>Reference codes like <c>LS-2612-0042</c> (PLAN.md §6.4). The prefix comes from the studio profile.</summary>
    Public NotInheritable Class RefCodes

        Private Sub New()
        End Sub

        ''' <summary>Prefix, year and month the booking was made, and the month's running number (4 digits, more past 9999).</summary>
        Public Shared Function Format(prefix As String, yymm As String, number As Integer) As String
            Dim p = If(String.IsNullOrWhiteSpace(prefix), "LS", prefix.Trim().ToUpperInvariant())
            Return $"{p}-{yymm}-{number.ToString("D4", CultureInfo.InvariantCulture)}"
        End Function

    End Class

    ''' <summary>Buttons the appointment inspector offers for a status.</summary>
    <Flags>
    Public Enum AppointmentActions
        None = 0
        Confirm = 1
        CheckIn = 2
        Complete = 4
        Cancel = 8
        Reschedule = 16
        Edit = 32
    End Enum

    ''' <summary>
    ''' The status workflow (PLAN.md §6.4, v1.2; no "No-show"):
    '''   Pending   → Confirmed, Cancelled, Rescheduled
    '''   Confirmed → Checked-in, Cancelled, Rescheduled
    '''   Checked-in → Completed
    '''   Completed, Cancelled, Rescheduled are final.
    ''' Check-in is allowed from the session's day on. Owner and Staff may do all of these (PLAN.md §4).
    ''' </summary>
    Public NotInheritable Class StatusWorkflow

        Private Sub New()
        End Sub

        Public Shared Function CanMove(fromStatus As AppointmentStatus, toStatus As AppointmentStatus) As Boolean
            Select Case fromStatus
                Case AppointmentStatus.Pending
                    Return toStatus = AppointmentStatus.Confirmed OrElse toStatus = AppointmentStatus.Cancelled OrElse toStatus = AppointmentStatus.Rescheduled
                Case AppointmentStatus.Confirmed
                    Return toStatus = AppointmentStatus.CheckedIn OrElse toStatus = AppointmentStatus.Cancelled OrElse toStatus = AppointmentStatus.Rescheduled
                Case AppointmentStatus.CheckedIn
                    Return toStatus = AppointmentStatus.Completed
                Case Else
                    Return False
            End Select
        End Function

        Public Shared Function IsFinal(s As AppointmentStatus) As Boolean
            Return s = AppointmentStatus.Completed OrElse s = AppointmentStatus.Cancelled OrElse s = AppointmentStatus.Rescheduled
        End Function

        ''' <summary>What can be done now with an appointment in <paramref name="status"/> that starts at <paramref name="startAt"/>.</summary>
        Public Shared Function Allowed(status As AppointmentStatus, startAt As DateTime, now As DateTime) As AppointmentActions
            Dim a = AppointmentActions.None
            Select Case status
                Case AppointmentStatus.Pending
                    a = AppointmentActions.Confirm Or AppointmentActions.Cancel Or AppointmentActions.Reschedule Or AppointmentActions.Edit
                Case AppointmentStatus.Confirmed
                    a = AppointmentActions.Cancel Or AppointmentActions.Reschedule Or AppointmentActions.Edit
                    If startAt.Date <= now.Date Then a = a Or AppointmentActions.CheckIn
                Case AppointmentStatus.CheckedIn
                    a = AppointmentActions.Complete
            End Select
            Return a
        End Function

    End Class

    ''' <summary>
    ''' Appointments (PLAN.md §6.4): booking with price and minute snapshots, edits, the status workflow with its
    ''' log, and reschedules that link the new booking to the old one. Times are always checked by
    ''' <see cref="SchedulingService"/>.
    ''' </summary>
    Public NotInheritable Class AppointmentService

        Public Const MaxAddonQty As Integer = 20
        Public Const MaxNotes As Integer = 2000
        Public Const MaxReason As Integer = 200
        Public Const ListLimit As Integer = 500

        ''' <summary>Ready-made cancel reasons; staff can also type their own.</summary>
        Public Shared ReadOnly CancelReasons As String() = {
            "Client asked to cancel", "Did not arrive", "Client unreachable", "Studio had to cancel"}

        Private Shared ReadOnly En As CultureInfo = CultureInfo.GetCultureInfo("en-US")

        Private ReadOnly _repo As IAppointmentRepository
        Private ReadOnly _catalog As ICatalogRepository
        Private ReadOnly _clients As IClientRepository
        Private ReadOnly _studio As IStudioSettingsRepository
        Private ReadOnly _scheduling As SchedulingService
        Private ReadOnly _clock As IClock

        Public Sub New(repo As IAppointmentRepository, catalog As ICatalogRepository, clients As IClientRepository,
                       studio As IStudioSettingsRepository, Optional timeSource As IClock = Nothing)
            _repo = repo
            _catalog = catalog
            _clients = clients
            _studio = studio
            _clock = If(timeSource, Common.Clock.Current)
            _scheduling = New SchedulingService(repo, _clock)
        End Sub

        Public ReadOnly Property Scheduling As SchedulingService
            Get
                Return _scheduling
            End Get
        End Property

        ' ---------------------------------------------------------------- reads
        ''' <summary>Turns the list's "When" and status choices into a query filter.</summary>
        Public Shared Function BuildFilter(text As String, period As AppointmentPeriod, statuses As IEnumerable(Of AppointmentStatus), now As DateTime) As AppointmentFilter
            Dim f As New AppointmentFilter With {.Text = text, .Limit = ListLimit}
            If statuses IsNot Nothing Then f.Statuses.AddRange(statuses)
            Dim today = now.Date
            Select Case period
                Case AppointmentPeriod.Upcoming
                    f.FromDate = today
                Case AppointmentPeriod.Today
                    f.FromDate = today : f.ToDate = today.AddDays(1)
                Case AppointmentPeriod.ThisWeek
                    Dim monday = today.AddDays(1 - BusinessHour.IsoWeekday(today))
                    f.FromDate = monday : f.ToDate = monday.AddDays(7)
                Case AppointmentPeriod.ThisMonth
                    f.FromDate = New DateTime(today.Year, today.Month, 1) : f.ToDate = f.FromDate.Value.AddMonths(1)
                Case AppointmentPeriod.Past30Days
                    f.FromDate = today.AddDays(-30) : f.ToDate = today.AddDays(1) : f.NewestFirst = True
                Case Else
                    f.NewestFirst = True
            End Select
            Return f
        End Function

        Public Function Search(text As String, period As AppointmentPeriod, statuses As IEnumerable(Of AppointmentStatus)) As List(Of AppointmentListItem)
            Return _repo.Search(BuildFilter(text, period, statuses, _clock.Now))
        End Function

        Public Function GetDetail(appointmentId As Integer) As AppointmentDetail
            Return _repo.GetDetail(appointmentId)
        End Function

        Public Function AllowedActions(d As AppointmentDetail) As AppointmentActions
            If d Is Nothing Then Return AppointmentActions.None
            Return StatusWorkflow.Allowed(d.Status, d.StartAt, _clock.Now)
        End Function

        ''' <summary>Active packages and add-ons for the booking form.</summary>
        Public Function ListPackages() As List(Of Package)
            Return _catalog.ListPackages(False)
        End Function

        Public Function ListAddons() As List(Of Addon)
            Return _catalog.ListAddons(False)
        End Function

        Public Function ListPhotographers() As List(Of Photographer)
            Return _studio.ListPhotographers(False)
        End Function

        ' ---------------------------------------------------------------- quote
        ''' <summary>end_at = start + package minutes + Σ add-on minutes × qty; total = base + Σ add-on price × qty.</summary>
        Public Shared Function ComputeQuote(p As Package, addons As IEnumerable(Of Addon), choices As IEnumerable(Of AddonChoice)) As Quote
            Dim q As New Quote With {.PackageId = p.PackageId, .PackageName = p.Name, .PackageMinutes = p.DurationMin, .BasePrice = p.BasePrice}
            For Each c In MergeChoices(choices)
                Dim a = addons.FirstOrDefault(Function(x) x.AddonId = c.AddonId)
                If a Is Nothing Then Continue For
                q.Lines.Add(New AddonLine With {.AddonId = a.AddonId, .Name = a.Name, .Qty = c.Qty, .UnitPrice = a.Price, .ExtraMin = a.ExtraMin})
            Next
            Return q
        End Function

        ''' <summary>Quote from the current price list, for the drawer's summary line.</summary>
        Public Function Quote(packageId As Integer, choices As IEnumerable(Of AddonChoice)) As Quote
            Dim p = _catalog.GetPackage(packageId)
            If p Is Nothing Then Return Nothing
            Return ComputeQuote(p, _catalog.ListAddons(True), choices)
        End Function

        Private Shared Function MergeChoices(choices As IEnumerable(Of AddonChoice)) As List(Of AddonChoice)
            If choices Is Nothing Then Return New List(Of AddonChoice)
            Return choices.Where(Function(c) c IsNot Nothing AndAlso c.Qty > 0).
                GroupBy(Function(c) c.AddonId).
                Select(Function(g) New AddonChoice With {.AddonId = g.Key, .Qty = g.Sum(Function(c) c.Qty)}).
                OrderBy(Function(c) c.AddonId).ToList()
        End Function

        ' ---------------------------------------------------------------- validation
        ''' <summary>
        ''' Checks the form. Field names: client, package, addons, pax, photographer, notes, time. Archived clients and
        ''' inactive items are refused unless the appointment already had them (<paramref name="existing"/>).
        ''' </summary>
        Private Function Validate(input As AppointmentInput, existing As AppointmentDetail, needsTime As Boolean,
                                  ByRef pkg As Package, ByRef addons As List(Of Addon)) As Result
            If input Is Nothing Then Return Result.Fail("Nothing to save.")
            If input.ClientId <= 0 Then Return Result.Fail("Choose a client, or add a new one.", "client")
            Dim c = _clients.GetById(input.ClientId)
            If c Is Nothing Then Return Result.Fail("That client no longer exists. Choose another.", "client")
            If c.IsArchived AndAlso (existing Is Nothing OrElse existing.ClientId <> c.ClientId) Then
                Return Result.Fail($"{c.FullName} is archived. Ask the Owner to restore them first.", "client")
            End If
            If input.PackageId <= 0 Then Return Result.Fail("Choose a package.", "package")
            pkg = _catalog.GetPackage(input.PackageId)
            If pkg Is Nothing Then Return Result.Fail("That package no longer exists. Choose another.", "package")
            If Not pkg.IsActive AndAlso (existing Is Nothing OrElse existing.PackageId <> pkg.PackageId) Then
                Return Result.Fail($"{pkg.Name} is no longer offered. Choose another package.", "package")
            End If
            addons = _catalog.ListAddons(True)
            For Each choice In MergeChoices(input.Addons)
                Dim id = choice.AddonId
                Dim a = addons.FirstOrDefault(Function(x) x.AddonId = id)
                If a Is Nothing Then Return Result.Fail("One of the add-ons no longer exists. Refresh and try again.", "addons")
                Dim hadIt = existing IsNot Nothing AndAlso existing.Lines.Any(Function(l) l.AddonId = id)
                If Not a.IsActive AndAlso Not hadIt Then Return Result.Fail($"{a.Name} is no longer offered.", "addons")
                If choice.Qty > MaxAddonQty Then Return Result.Fail($"Use at most {MaxAddonQty} of {a.Name}.", "addons")
            Next
            If input.PaxCount < 1 OrElse input.PaxCount > CatalogService.MaxPax Then Return Result.Fail($"Use 1 to {CatalogService.MaxPax} people.", "pax")
            If input.PhotographerId.HasValue Then
                Dim ph = _studio.GetPhotographer(input.PhotographerId.Value)
                If ph Is Nothing Then Return Result.Fail("That photographer no longer exists.", "photographer")
                Dim hadPh = existing IsNot Nothing AndAlso Nullable.Equals(existing.PhotographerId, input.PhotographerId)
                If Not ph.IsActive AndAlso Not hadPh Then Return Result.Fail($"{ph.FullName} is no longer active.", "photographer")
            End If
            If Validators.Clean(input.Notes) IsNot Nothing AndAlso input.Notes.Trim().Length > MaxNotes Then
                Return Result.Fail("Keep notes under 2,000 characters.", "notes")
            End If
            If needsTime AndAlso Not input.StartAt.HasValue Then Return Result.Fail("Pick a day, then a time, on the calendar.", "time")
            Return Result.Success()
        End Function

        ' ---------------------------------------------------------------- create, edit, reschedule
        ''' <summary>Books a new appointment (Pending). The time is checked again inside the locked transaction.</summary>
        Public Function Create(session As SessionUser, input As AppointmentInput) As Result(Of BookingOutcome)
            Dim allowed = Permissions.Check(session, Permission.ManageAppointments)
            If Not allowed.Ok Then Return Result(Of BookingOutcome).Fail(allowed.Message)
            Dim pkg As Package = Nothing, addons As List(Of Addon) = Nothing
            Dim v = Validate(input, Nothing, True, pkg, addons)
            If Not v.Ok Then Return Result(Of BookingOutcome).Fail(v.Message, v.Field)
            Dim q = ComputeQuote(pkg, addons, input.Addons)
            Dim w = NewWrite(session, input, q, input.StartAt.Value)
            w.Remark = "Booked"
            w.Audit = CatalogService.Entry(session, AuditActions.AppointmentCreated, "appointments", Nothing, Describe("{ref}", input.ClientId, q, w.StartAt))
            Dim r = _scheduling.Book(w)
            If Not r.Ok Then Return r
            Return Result(Of BookingOutcome).Success(r.Value, $"Booked {r.Value.RefCode} for {Moment(r.Value.StartAt)}.")
        End Function

        ''' <summary>
        ''' Saves changes to a Pending or Confirmed appointment without moving it. Changing the day or time is a
        ''' reschedule. Prices and minutes are re-read from the price list only when the package or add-ons change.
        ''' </summary>
        Public Function Update(session As SessionUser, input As AppointmentInput) As Result(Of BookingOutcome)
            Dim allowed = Permissions.Check(session, Permission.ManageAppointments)
            If Not allowed.Ok Then Return Result(Of BookingOutcome).Fail(allowed.Message)
            If input Is Nothing OrElse Not input.AppointmentId.HasValue Then Return Result(Of BookingOutcome).Fail("Nothing to save.")
            Dim existing = _repo.GetDetail(input.AppointmentId.Value)
            If existing Is Nothing Then Return Result(Of BookingOutcome).Fail("That appointment no longer exists. Refresh the list.")
            If (StatusWorkflow.Allowed(existing.Status, existing.StartAt, _clock.Now) And AppointmentActions.Edit) = 0 Then
                Return Result(Of BookingOutcome).Fail($"A {StatusCodes.Display(existing.Status).ToLowerInvariant()} appointment can't be edited.")
            End If
            If input.StartAt.HasValue AndAlso input.StartAt.Value <> existing.StartAt Then
                Return Result(Of BookingOutcome).Fail("To change the day or time, use Reschedule.", "time")
            End If
            Dim pkg As Package = Nothing, addons As List(Of Addon) = Nothing
            Dim v = Validate(input, existing, False, pkg, addons)
            If Not v.Ok Then Return Result(Of BookingOutcome).Fail(v.Message, v.Field)

            Dim newChoices = MergeChoices(input.Addons)
            Dim oldChoices = existing.Lines.Select(Function(l) New AddonChoice With {.AddonId = l.AddonId, .Qty = l.Qty}).OrderBy(Function(c) c.AddonId).ToList()
            Dim sameItems = input.PackageId = existing.PackageId AndAlso newChoices.Count = oldChoices.Count AndAlso
                            newChoices.Zip(oldChoices, Function(a, b) a.AddonId = b.AddonId AndAlso a.Qty = b.Qty).All(Function(x) x)
            Dim w As BookingWrite
            If sameItems Then
                ' Keep the snapshot taken at booking time.
                w = New BookingWrite With {
                    .ClientId = input.ClientId, .PackageId = existing.PackageId, .PhotographerId = input.PhotographerId,
                    .PaxCount = input.PaxCount, .StartAt = existing.StartAt, .EndAt = existing.EndAt,
                    .QuotedTotal = existing.QuotedTotal, .Notes = Validators.Clean(input.Notes), .CreatedBy = session.UserId,
                    .CreatedAt = _clock.Now}
                w.Lines.AddRange(existing.Lines)
            Else
                w = NewWrite(session, input, ComputeQuote(pkg, addons, input.Addons), existing.StartAt)
            End If
            w.UpdateId = existing.AppointmentId
            Dim q = ComputeQuote(pkg, addons, input.Addons)
            w.Audit = CatalogService.Entry(session, AuditActions.AppointmentUpdated, "appointments", existing.AppointmentId, Describe(existing.RefCode, input.ClientId, q, existing.StartAt))
            Dim r = _scheduling.Book(w)
            If Not r.Ok Then Return r
            Return Result(Of BookingOutcome).Success(r.Value, $"{existing.RefCode} saved.")
        End Function

        ''' <summary>
        ''' Moves a Pending or Confirmed appointment: a new linked appointment with a new reference code is booked,
        ''' and the old one becomes Rescheduled, in one transaction. The old appointment's own time counts as free.
        ''' </summary>
        Public Function Reschedule(session As SessionUser, oldAppointmentId As Integer, input As AppointmentInput) As Result(Of BookingOutcome)
            Dim allowed = Permissions.Check(session, Permission.ManageAppointments)
            If Not allowed.Ok Then Return Result(Of BookingOutcome).Fail(allowed.Message)
            Dim old = _repo.GetDetail(oldAppointmentId)
            If old Is Nothing Then Return Result(Of BookingOutcome).Fail("That appointment no longer exists. Refresh the list.")
            If Not StatusWorkflow.CanMove(old.Status, AppointmentStatus.Rescheduled) Then
                Return Result(Of BookingOutcome).Fail($"A {StatusCodes.Display(old.Status).ToLowerInvariant()} appointment can't be rescheduled.")
            End If
            If input Is Nothing Then Return Result(Of BookingOutcome).Fail("Nothing to save.")
            input.ClientId = old.ClientId
            Dim pkg As Package = Nothing, addons As List(Of Addon) = Nothing
            Dim v = Validate(input, old, True, pkg, addons)
            If Not v.Ok Then Return Result(Of BookingOutcome).Fail(v.Message, v.Field)
            If input.StartAt.Value = old.StartAt AndAlso input.PackageId = old.PackageId Then
                Return Result(Of BookingOutcome).Fail("Pick a different day or time to reschedule.", "time")
            End If
            Dim q = ComputeQuote(pkg, addons, input.Addons)
            Dim w = NewWrite(session, input, q, input.StartAt.Value)
            w.RescheduleFromId = old.AppointmentId
            w.Remark = "Rescheduled from " & old.RefCode
            w.Audit = CatalogService.Entry(session, AuditActions.AppointmentRescheduled, "appointments", Nothing,
                                           $"{old.RefCode} → {{ref}} · {old.ClientName} · {Moment(old.StartAt)} → {Moment(w.StartAt)}")
            Dim r = _scheduling.Book(w)
            If Not r.Ok Then Return r
            Return Result(Of BookingOutcome).Success(r.Value, $"{old.RefCode} moved to {Moment(r.Value.StartAt)} as {r.Value.RefCode}.")
        End Function

        Private Function NewWrite(session As SessionUser, input As AppointmentInput, q As Quote, startAt As DateTime) As BookingWrite
            Dim w As New BookingWrite With {
                .ClientId = input.ClientId, .PackageId = q.PackageId, .PhotographerId = input.PhotographerId,
                .PaxCount = input.PaxCount, .StartAt = startAt, .EndAt = startAt.AddMinutes(q.DurationMin),
                .QuotedTotal = q.Total, .Notes = Validators.Clean(input.Notes), .CreatedBy = session.UserId, .CreatedAt = _clock.Now}
            w.Lines.AddRange(q.Lines)
            Return w
        End Function

        ' ---------------------------------------------------------------- status changes
        Public Function Confirm(session As SessionUser, appointmentId As Integer) As Result
            Return Move(session, appointmentId, AppointmentStatus.Confirmed, Nothing, Nothing)
        End Function

        Public Function CheckIn(session As SessionUser, appointmentId As Integer) As Result
            Return Move(session, appointmentId, AppointmentStatus.CheckedIn, Nothing, Nothing)
        End Function

        Public Function Complete(session As SessionUser, appointmentId As Integer) As Result
            Return Move(session, appointmentId, AppointmentStatus.Completed, Nothing, Nothing)
        End Function

        ''' <summary>Cancels with a reason (required). A client who never arrived is cancelled as "Did not arrive".</summary>
        Public Function Cancel(session As SessionUser, appointmentId As Integer, reason As String) As Result
            Dim why = Validators.Clean(reason)
            If why Is Nothing Then Return Result.Fail("Give a reason for cancelling.", "reason")
            If why.Length > MaxReason Then Return Result.Fail($"Keep the reason under {MaxReason} characters.", "reason")
            Return Move(session, appointmentId, AppointmentStatus.Cancelled, why, why)
        End Function

        Private Function Move(session As SessionUser, appointmentId As Integer, toStatus As AppointmentStatus, remark As String, cancelReason As String) As Result
            Dim allowed = Permissions.Check(session, Permission.ManageAppointments)
            If Not allowed.Ok Then Return allowed
            Dim d = _repo.GetDetail(appointmentId)
            If d Is Nothing Then Return Result.Fail("That appointment no longer exists. Refresh the list.")
            If Not StatusWorkflow.CanMove(d.Status, toStatus) Then
                Return Result.Fail($"{d.RefCode} is {StatusCodes.Display(d.Status)}, so it can't be marked {StatusCodes.Display(toStatus)}.")
            End If
            If toStatus = AppointmentStatus.CheckedIn AndAlso d.StartAt.Date > _clock.Now.Date Then
                Return Result.Fail($"{d.RefCode} is on {d.StartAt.ToString("MMM d", En)}. Check clients in on the day of their session.")
            End If
            Dim action As String
            Select Case toStatus
                Case AppointmentStatus.Confirmed : action = AuditActions.AppointmentConfirmed
                Case AppointmentStatus.CheckedIn : action = AuditActions.AppointmentCheckedIn
                Case AppointmentStatus.Completed : action = AuditActions.AppointmentCompleted
                Case Else : action = AuditActions.AppointmentCancelled
            End Select
            Dim audit = CatalogService.Entry(session, action, "appointments", appointmentId,
                                             $"{d.RefCode} · {d.ClientName} · {Moment(d.StartAt)}" & If(cancelReason Is Nothing, "", " · " & cancelReason))
            If Not _repo.ChangeStatus(appointmentId, d.Status, toStatus, remark, cancelReason, session.UserId, audit) Then
                Return Result.Fail($"{d.RefCode} was changed on another PC. Refresh to see its status.")
            End If
            Select Case toStatus
                Case AppointmentStatus.Confirmed : Return Result.Success($"{d.RefCode} confirmed.")
                Case AppointmentStatus.CheckedIn : Return Result.Success($"{d.ClientName} checked in.")
                Case AppointmentStatus.Completed : Return Result.Success($"{d.RefCode} completed.")
                Case Else : Return Result.Success($"{d.RefCode} cancelled. Its time is free again.")
            End Select
        End Function

        ' ---------------------------------------------------------------- text
        Private Function Describe(refCode As String, clientId As Integer, q As Quote, startAt As DateTime) As String
            Dim c = _clients.GetById(clientId)
            Return $"{refCode} · {If(c Is Nothing, "client " & clientId, c.FullName)} · {q.PackageName} ({q.DurationMin} min) · {Moment(startAt)}"
        End Function

        Public Shared Function Moment(t As DateTime) As String
            Return t.ToString("ddd, MMM d", En) & ", " & t.ToString("h:mm tt", En)
        End Function

    End Class

End Namespace
