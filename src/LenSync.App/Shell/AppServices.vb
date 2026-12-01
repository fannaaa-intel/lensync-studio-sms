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
        Private ReadOnly _db As Db

        Public Property CurrentUser As SessionUser

        Public Sub New(settings As ConnectionSettings)
            Me.Settings = settings.Clone()
            _db = New Db(settings)
            Audit = New AuditService(New AuditRepository(_db))
            Auth = New AuthService(New UserRepository(_db), Audit)
            Dim studioRepo As New StudioRepository(_db)
            Studio = studioRepo
            Setup = New SetupService(studioRepo)
            Clients = New ClientService(New ClientRepository(_db))
            Catalog = New CatalogService(New CatalogRepository(_db))
            StudioSettings = New StudioService(studioRepo)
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
