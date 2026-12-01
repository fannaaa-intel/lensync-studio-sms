Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>What the client drawer submits. Mobile is raw text; the service normalizes it.</summary>
    Public Class ClientInput
        Public Property ClientId As Integer?
        Public Property FullName As String = String.Empty
        Public Property Mobile As String = String.Empty
        Public Property Email As String
        Public Property SocialHandle As String
        Public Property Notes As String
    End Class

    ''' <summary>
    ''' Clients (PLAN.md §6.2). Owner and Staff add and edit; only the Owner archives or restores.
    ''' Clients are never deleted. A mobile number already on file is reported (field "mobile.duplicate")
    ''' and saved only when the user confirms it's a different person.
    ''' </summary>
    Public NotInheritable Class ClientService

        Public Const DuplicateField As String = "mobile.duplicate"
        Public Const SearchLimit As Integer = 500

        Private ReadOnly _repo As IClientRepository
        Private ReadOnly _clock As IClock

        Public Sub New(repo As IClientRepository, Optional timeSource As IClock = Nothing)
            _repo = repo
            _clock = If(timeSource, Common.Clock.Current)
        End Sub

        Public Function Search(text As String, includeArchived As Boolean) As List(Of ClientListItem)
            Return _repo.Search(text, includeArchived, SearchLimit)
        End Function

        Public Function GetProfile(clientId As Integer) As ClientProfile
            Return _repo.GetProfile(clientId, _clock.Now)
        End Function

        Public Function GetClient(clientId As Integer) As Client
            Return _repo.GetById(clientId)
        End Function

        ''' <summary>The client who already has this mobile number, or Nothing (also when the number isn't valid yet).</summary>
        Public Function FindDuplicate(mobileInput As String, excludeId As Integer?) As Client
            Dim m = Validators.NormalizeMobile(mobileInput)
            If m Is Nothing Then Return Nothing
            Return _repo.FindByMobile(m, excludeId)
        End Function

        ''' <summary>Field names: fullName, mobile, email, social, notes.</summary>
        Public Shared Function Validate(input As ClientInput) As Result
            Dim name = If(input.FullName, String.Empty).Trim()
            If name.Length = 0 Then Return Result.Fail("Enter the client's full name.", "fullName")
            If name.Length > 120 Then Return Result.Fail("Use at most 120 characters.", "fullName")
            If String.IsNullOrWhiteSpace(input.Mobile) Then Return Result.Fail("Enter a mobile number.", "mobile")
            If Validators.NormalizeMobile(input.Mobile) Is Nothing Then Return Result.Fail("Use a PH mobile number like 0917 555 0140 or +63 917 555 0140.", "mobile")
            If Validators.Clean(input.Email) IsNot Nothing AndAlso Not Validators.IsValidEmail(input.Email) Then Return Result.Fail("That email address doesn't look right.", "email")
            If Validators.Clean(input.SocialHandle) IsNot Nothing AndAlso input.SocialHandle.Trim().Length > 120 Then Return Result.Fail("Use at most 120 characters.", "social")
            If Validators.Clean(input.Notes) IsNot Nothing AndAlso input.Notes.Trim().Length > 2000 Then Return Result.Fail("Keep notes under 2,000 characters.", "notes")
            Return Result.Success()
        End Function

        ''' <summary>Adds or updates a client. Returns the client id.</summary>
        Public Function Save(session As SessionUser, input As ClientInput, Optional allowDuplicateMobile As Boolean = False) As Result(Of Integer)
            Dim allowed = Permissions.Check(session, Permission.EditClients)
            If Not allowed.Ok Then Return Result(Of Integer).Fail(allowed.Message)
            Dim v = Validate(input)
            If Not v.Ok Then Return Result(Of Integer).Fail(v.Message, v.Field)

            Dim c As New Client With {
                .ClientId = input.ClientId.GetValueOrDefault(),
                .FullName = input.FullName.Trim(),
                .MobileNo = Validators.NormalizeMobile(input.Mobile),
                .Email = Validators.Clean(input.Email),
                .SocialHandle = Validators.Clean(input.SocialHandle),
                .Notes = Validators.Clean(input.Notes)
            }
            If input.ClientId.HasValue AndAlso _repo.GetById(input.ClientId.Value) Is Nothing Then
                Return Result(Of Integer).Fail("That client no longer exists. Refresh the list.")
            End If
            If Not allowDuplicateMobile Then
                Dim dup = _repo.FindByMobile(c.MobileNo, input.ClientId)
                If dup IsNot Nothing Then
                    Return Result(Of Integer).Fail($"{Validators.FormatMobile(c.MobileNo)} is already on file for {dup.FullName}{If(dup.IsArchived, " (archived)", "")}.", DuplicateField)
                End If
            End If

            If input.ClientId.HasValue Then
                _repo.Update(c, Audit(session, AuditActions.ClientUpdated, c.ClientId, c))
                Return Result(Of Integer).Success(c.ClientId, "Client saved.")
            End If
            Dim id = _repo.Insert(c, session.UserId, Audit(session, AuditActions.ClientCreated, Nothing, c))
            Return Result(Of Integer).Success(id, "Client added.")
        End Function

        ''' <summary>Archives (hides from pickers, keeps history) or restores a client. Owner only.</summary>
        Public Function SetArchived(session As SessionUser, clientId As Integer, archived As Boolean) As Result
            Dim allowed = Permissions.Check(session, Permission.ArchiveClients)
            If Not allowed.Ok Then Return allowed
            Dim c = _repo.GetById(clientId)
            If c Is Nothing Then Return Result.Fail("That client no longer exists. Refresh the list.")
            If c.IsArchived = archived Then Return Result.Success()
            _repo.SetArchived(clientId, archived, Audit(session, If(archived, AuditActions.ClientArchived, AuditActions.ClientRestored), clientId, c))
            Return Result.Success(If(archived, $"{c.FullName} archived.", $"{c.FullName} restored."))
        End Function

        Private Shared Function Audit(session As SessionUser, action As String, id As Integer?, c As Client) As AuditEntry
            Return New AuditEntry With {
                .UserId = session.UserId, .Action = action, .Entity = "clients", .EntityId = id,
                .Details = $"{c.FullName} · {Validators.FormatMobile(c.MobileNo)}"
            }
        End Function

    End Class

End Namespace
