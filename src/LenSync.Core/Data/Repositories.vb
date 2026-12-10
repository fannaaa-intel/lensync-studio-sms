Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Models

Namespace Data

    ''' <summary>User storage used by <see cref="Services.AuthService"/>. Faked in unit tests.</summary>
    Public Interface IUserRepository
        Function FindByUsername(username As String) As AppUser
        Function FindById(userId As Integer) As AppUser
        Function CountActiveOwners() As Integer
        Sub SaveLoginFailure(userId As Integer, failedAttempts As Integer, lockedUntil As DateTime?)
        Sub SaveLoginSuccess(userId As Integer, at As DateTime)
        Sub UpdatePassword(userId As Integer, passwordHash As String, mustChange As Boolean)

        ' Sprint 5: staff accounts (each write saves its audit row in the same transaction).
        Function ListAll() As List(Of AppUser)
        Function UsernameTaken(username As String, excludeId As Integer?) As Boolean
        Function InsertUser(u As AppUser, audit As AuditEntry) As Integer
        Sub UpdateAccount(userId As Integer, fullName As String, role As UserRole, email As String, audit As AuditEntry)
        Sub SetActive(userId As Integer, active As Boolean, audit As AuditEntry)
        ''' <summary>New temporary password: must change at next sign-in, failed count and lock cleared.</summary>
        Sub ResetPassword(userId As Integer, passwordHash As String, audit As AuditEntry)
        ''' <summary>v1.4: a user's own email address (My account).</summary>
        Sub UpdateEmail(userId As Integer, email As String, audit As AuditEntry)
    End Interface

    ''' <summary>One-time codes for emailed password resets (v1.4), used by <see cref="Services.PasswordResetService"/>.</summary>
    Public Interface IPasswordResetRepository
        ''' <summary>When the user's codes were created since <paramref name="since"/> (newest first), for rate limits.</summary>
        Function RequestTimes(userId As Integer, since As DateTime) As List(Of DateTime)
        ''' <summary>Stores a new code and retires every older unused one, in one transaction. Returns the new id.</summary>
        Function Insert(userId As Integer, codeHash As String, createdAt As DateTime, expiresAt As DateTime) As Integer
        ''' <summary>Removes a code whose email could not be sent (it was never delivered, so it shouldn't count).</summary>
        Sub Discard(resetId As Integer)
        ''' <summary>The newest unused, unexpired code for the user, or Nothing.</summary>
        Function FindActive(userId As Integer, now As DateTime) As PasswordResetCode
        Sub AddAttempt(resetId As Integer)
        ''' <summary>
        ''' In one transaction: marks every unused code of the user as used, sets the new password (no forced change,
        ''' failed count and lock cleared) and writes the audit row.
        ''' </summary>
        Sub CompleteReset(userId As Integer, passwordHash As String, at As DateTime, audit As AuditEntry)
    End Interface

    ''' <summary>The report queries (Sprint 5). All read-only; ranges are [from, to).</summary>
    Public Interface IReportRepository
        ''' <summary>Appointments starting in the range, any status, with cancel details. <paramref name="clientId"/> narrows to one client.</summary>
        Function Appointments(fromDate As DateTime?, toDate As DateTime?, clientId As Integer?) As List(Of ReportAppointment)
        Function AddonLines(fromDate As DateTime?, toDate As DateTime?, clientId As Integer?) As List(Of ReportAddonLine)
        Function Clients(includeArchived As Boolean, clientId As Integer?) As List(Of ReportClient)
        Function Activity(fromDate As DateTime, toDate As DateTime, userId As Integer?, limit As Integer) As List(Of ReportActivity)
    End Interface

    ''' <summary>Audit storage used by <see cref="Services.AuditService"/>.</summary>
    Public Interface IAuditRepository
        Sub Insert(entry As AuditEntry)
        Function Recent(limit As Integer) As List(Of AuditEntry)
    End Interface

    ''' <summary>First-run setup storage used by <see cref="Services.SetupService"/>.</summary>
    Public Interface ISetupRepository
        Function HasActiveOwner() As Boolean
        ''' <summary>Writes the profile, all 7 weekdays, the Owner and an audit row in one transaction. Returns the new user id.</summary>
        Function CompleteSetup(profile As StudioProfile, hours As IList(Of BusinessHour), owner As AppUser) As Integer
    End Interface

    ''' <summary>Studio profile reads used by the shell header and later sprints.</summary>
    Public Interface IStudioRepository
        Function GetProfile() As StudioProfile
        Function GetHours() As List(Of BusinessHour)
    End Interface

    ' Every write below takes the audit row to record and saves both in one transaction.
    ' The repository fills AuditEntry.EntityId with the new id on inserts.

    ''' <summary>Client storage used by <see cref="Services.ClientService"/>.</summary>
    Public Interface IClientRepository
        Function Search(text As String, includeArchived As Boolean, limit As Integer) As List(Of ClientListItem)
        Function GetById(clientId As Integer) As Client
        Function GetProfile(clientId As Integer, now As DateTime) As ClientProfile
        ''' <summary>First client (archived or not) with this normalized mobile, other than <paramref name="excludeId"/>.</summary>
        Function FindByMobile(mobileNo As String, excludeId As Integer?) As Client
        Function Insert(c As Client, createdBy As Integer, audit As AuditEntry) As Integer
        Sub Update(c As Client, audit As AuditEntry)
        Sub SetArchived(clientId As Integer, archived As Boolean, audit As AuditEntry)
    End Interface

    ''' <summary>Packages and add-ons used by <see cref="Services.CatalogService"/>.</summary>
    Public Interface ICatalogRepository
        Function ListPackages(includeInactive As Boolean) As List(Of Package)
        Function GetPackage(packageId As Integer) As Package
        Function PackageNameTaken(name As String, excludeId As Integer?) As Boolean
        Function InsertPackage(p As Package, audit As AuditEntry) As Integer
        Sub UpdatePackage(p As Package, audit As AuditEntry)
        Sub SetPackageActive(packageId As Integer, active As Boolean, audit As AuditEntry)
        Function GetPackagePhoto(packageId As Integer) As Byte()
        Function ListPackagePhotos() As Dictionary(Of Integer, Byte())

        Function ListAddons(includeInactive As Boolean) As List(Of Addon)
        Function GetAddon(addonId As Integer) As Addon
        Function AddonNameTaken(name As String, excludeId As Integer?) As Boolean
        Function InsertAddon(a As Addon, audit As AuditEntry) As Integer
        Sub UpdateAddon(a As Addon, audit As AuditEntry)
        Sub SetAddonActive(addonId As Integer, active As Boolean, audit As AuditEntry)
    End Interface

    ''' <summary>Studio settings used by <see cref="Services.StudioService"/>.</summary>
    Public Interface IStudioSettingsRepository
        Inherits IStudioRepository
        Sub UpdateProfile(p As StudioProfile, audit As AuditEntry)
        Function GetLogo() As Byte()
        Sub SaveLogo(png As Byte(), audit As AuditEntry)
        Sub SaveHours(hours As IList(Of BusinessHour), audit As AuditEntry)
        Function ListClosedDates(fromDate As DateTime?) As List(Of ClosedDate)
        Function ClosedDateExists(d As DateTime) As Boolean
        Sub AddClosedDate(cd As ClosedDate, audit As AuditEntry)
        Sub RemoveClosedDate(d As DateTime, audit As AuditEntry)
        ''' <summary>Sets studio_profile.max_sessions_per_day (Nothing = no limit) without touching the rest of the profile.</summary>
        Sub SaveMaxSessionsPerDay(max As Integer?, audit As AuditEntry)
        Function ListDayLimits(fromDate As DateTime?) As List(Of DayLimit)
        ''' <summary>Adds a date's limit, or replaces the one it already has.</summary>
        Sub SaveDayLimit(limit As DayLimit, audit As AuditEntry)
        Sub RemoveDayLimit(d As DateTime, audit As AuditEntry)
        ''' <summary>Records a finished backup (studio_profile.last_backup_at) with its audit row.</summary>
        Sub MarkBackup(at As DateTime, audit As AuditEntry)
    End Interface

    ''' <summary>Appointments and the data the scheduling rule reads (Sprint 3).</summary>
    Public Interface IAppointmentRepository
        ''' <summary>
        ''' Slot step, buffer, hours, closed dates in [from, to) and the active appointments that overlap it.
        ''' Appointments come from one query, so a whole month loads at once (PLAN.md §6.5A).
        ''' </summary>
        Function LoadSchedule(fromDate As DateTime, toDate As DateTime) As ScheduleSnapshot

        ''' <summary>
        ''' In one transaction: locks the single <c>studio_profile</c> row (<c>SELECT … FOR UPDATE</c>), reloads the
        ''' schedule for the booking's day, and calls <paramref name="validate"/>. Only if it passes does it write:
        ''' a new appointment (new ref code, add-on snapshots, status log), a reschedule (new linked appointment and
        ''' the old one set to Rescheduled) or an edit (<see cref="BookingWrite.UpdateId"/>), plus the audit row.
        ''' </summary>
        Function Book(write As BookingWrite, validate As Func(Of ScheduleSnapshot, Result)) As Result(Of BookingOutcome)

        Function Search(filter As AppointmentFilter) As List(Of AppointmentListItem)
        Function GetDetail(appointmentId As Integer) As AppointmentDetail

        ''' <summary>
        ''' Per day and status: how many appointments start in [from, to) and their total minutes (one GROUP BY
        ''' query). Feeds the Today KPIs and the bookings calendar (Sprint 4).
        ''' </summary>
        Function DayTotals(fromDate As DateTime, toDate As DateTime) As List(Of DayStatusTotal)

        ''' <summary>
        ''' Moves an appointment from <paramref name="expectedFrom"/> to <paramref name="toStatus"/> with its status-log
        ''' and audit rows. Returns False (and changes nothing) when the row is no longer in <paramref name="expectedFrom"/>,
        ''' e.g. another PC changed it first.
        ''' </summary>
        Function ChangeStatus(appointmentId As Integer, expectedFrom As AppointmentStatus, toStatus As AppointmentStatus,
                              remark As String, cancelReason As String, userId As Integer, audit As AuditEntry) As Boolean
    End Interface

End Namespace
