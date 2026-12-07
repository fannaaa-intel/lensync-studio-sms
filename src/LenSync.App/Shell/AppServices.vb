Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Shell

    ''' <summary>
    ''' Composition root: builds Core services for the current connection. Forms ask this for services and
    ''' never touch repositories or SQL (CLAUDE.md layering rule).
    ''' </summary>
    Public NotInheritable Class AppServices

        Public ReadOnly Property Settings As ConnectionSettings
        Public ReadOnly Property Auth As AuthService
        Public ReadOnly Property Setup As SetupService
        Public ReadOnly Property Audit As AuditService
        Public ReadOnly Property Studio As IStudioRepository
        Public ReadOnly Property Clients As ClientService
        Public ReadOnly Property Catalog As CatalogService
        Public ReadOnly Property StudioSettings As StudioService
        ''' <summary>Booking, edits, reschedules and the status workflow (times checked by its SchedulingService).</summary>
        Public ReadOnly Property Appointments As AppointmentService
        ''' <summary>Day states and free times for the availability calendar (same rule as the booking check).</summary>
        Public ReadOnly Property Availability As AvailabilityService
        ''' <summary>Today board, bookings calendar, confirmation list and slip (Sprint 4).</summary>
        Public ReadOnly Property FrontDesk As FrontDeskService
        ''' <summary>Staff accounts (Owner only, Sprint 5).</summary>
        Public ReadOnly Property Staff As StaffService
        ''' <summary>The six RDLC reports' data (Sprint 5).</summary>
        Public ReadOnly Property Reports As ReportService
        ''' <summary>Backup and restore with XAMPP's mysqldump / mysql (Owner only, Sprint 5).</summary>
        Public ReadOnly Property Backup As BackupService
        ''' <summary>This PC's Gmail settings for reset codes (Owner only, v1.4).</summary>
        Public ReadOnly Property Email As EmailService
        ''' <summary>"Forgot password?" by emailed code (v1.4).</summary>
        Public ReadOnly Property PasswordReset As PasswordResetService
        Private ReadOnly _db As Db

        ''' <summary>
        ''' Raised after an appointment is booked, changed or moved, or after hours and closed dates change, so other
        ''' open views reload (PLAN.md §6.5A "refreshes automatically"). <paramref name="source"/> is the view that
        ''' made the change; it has already reloaded itself.
        ''' </summary>
        Public Event ScheduleChanged(source As Object)

        Public Sub NotifyScheduleChanged(source As Object)
            RaiseEvent ScheduleChanged(source)
        End Sub

        Public Property CurrentUser As SessionUser

        Public Sub New(settings As ConnectionSettings)
            Me.Settings = settings.Clone()
            _db = New Db(settings)
            Audit = New AuditService(New AuditRepository(_db))
            Auth = New AuthService(New UserRepository(_db), Audit)
            Dim studioRepo As New StudioRepository(_db)
            Studio = studioRepo
            Setup = New SetupService(studioRepo)
            Dim clientRepo As New ClientRepository(_db)
            Dim catalogRepo As New CatalogRepository(_db)
            Clients = New ClientService(clientRepo)
            Catalog = New CatalogService(catalogRepo)
            StudioSettings = New StudioService(studioRepo)
            Dim appointmentRepo As New AppointmentRepository(_db)
            Appointments = New AppointmentService(appointmentRepo, catalogRepo, clientRepo, studioRepo)
            Availability = New AvailabilityService(appointmentRepo)
            FrontDesk = New FrontDeskService(appointmentRepo, studioRepo)
            Staff = New StaffService(New UserRepository(_db))
            Reports = New ReportService(New ReportRepository(_db), studioRepo)
            Dim config As New ConfigStore()
            Backup = New BackupService(settings, studioRepo, config, New ProcessRunner(), Audit)
            Dim mailer As New SmtpMailSender()
            Email = New EmailService(config, mailer, Audit)
            PasswordReset = New PasswordResetService(New UserRepository(_db), New PasswordResetRepository(_db), config, mailer, Audit)
        End Sub

        ''' <summary>Aligns the app clock with the database server (VERIFY R12). Failure keeps the PC clock.</summary>
        Public Sub SyncClock()
            Try
                Dim sys = TryCast(Clock.Current, SystemClock)
                If sys IsNot Nothing Then sys.SyncTo(_db.ServerNow())
            Catch ex As Exception
                AppLog.Error("Clock sync with the server failed.", ex)
            End Try
        End Sub

        ''' <summary>Studio name for headers, or a neutral fallback if the profile can't be read.</summary>
        Public Function StudioName() As String
            Try
                Dim p = Studio.GetProfile()
                If p IsNot Nothing AndAlso Not String.IsNullOrWhiteSpace(p.StudioName) Then Return p.StudioName
            Catch ex As Exception
                AppLog.Error("Studio profile could not be read.", ex)
            End Try
            Return "your studio"
        End Function

    End Class

End Namespace
