Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    ''' <summary>Everything the first-run wizard collects (PLAN.md §6.1).</summary>
    Public Class SetupInput
        Public Property Profile As New StudioProfile()
        Public Property Hours As New List(Of BusinessHour)
        Public Property OwnerFullName As String = String.Empty
        Public Property OwnerUsername As String = String.Empty
        Public Property OwnerPassword As String = String.Empty
        Public Property OwnerPasswordConfirm As String = String.Empty
    End Class

    ''' <summary>
    ''' First-run setup: studio profile → business hours → Owner account. It only runs while the database has
    ''' no active Owner, and it writes everything in one transaction. The wizard validates each step with the
    ''' same functions before moving on, so the user sees problems on the step where they are.
    ''' </summary>
    Public NotInheritable Class SetupService

        Private ReadOnly _repo As ISetupRepository

        Public Sub New(repo As ISetupRepository)
            _repo = repo
        End Sub

        Public Function NeedsSetup() As Boolean
            Return Not _repo.HasActiveOwner()
        End Function

        ''' <summary>Step 1. Field names: studioName, contactNo, email, refPrefix.</summary>
        Public Shared Function ValidateProfile(p As StudioProfile) As Result
            Dim name = If(p.StudioName, String.Empty).Trim()
            If name.Length = 0 Then Return Result.Fail("Enter the studio's name.", "studioName")
            If name.Length > 120 Then Return Result.Fail("Use at most 120 characters.", "studioName")
            If Validators.Clean(p.Address) IsNot Nothing AndAlso p.Address.Trim().Length > 200 Then Return Result.Fail("Use at most 200 characters.", "address")
            If Validators.Clean(p.ContactNo) IsNot Nothing AndAlso Not Validators.IsValidPhone(p.ContactNo) Then Return Result.Fail("Use digits, spaces, + or - only (7 to 20 characters).", "contactNo")
            If Validators.Clean(p.Email) IsNot Nothing AndAlso Not Validators.IsValidEmail(p.Email) Then Return Result.Fail("That email address doesn't look right.", "email")
            If Not Validators.IsValidRefPrefix(p.RefPrefix) Then Return Result.Fail("Use 1 to 4 capital letters, like LS.", "refPrefix")
            Return Result.Success()
        End Function

        ''' <summary>Step 2. Field name is the ISO weekday number of the first bad row, e.g. "3".</summary>
        Public Shared Function ValidateHours(hours As IList(Of BusinessHour)) As Result
            If hours Is Nothing OrElse hours.Count <> 7 OrElse hours.Select(Function(h) h.Weekday).Distinct().Count() <> 7 OrElse hours.Any(Function(h) h.Weekday < 1 OrElse h.Weekday > 7) Then
                Return Result.Fail("Set hours for all seven days.")
            End If
            For Each h In hours.OrderBy(Function(x) x.Weekday)
                If Not h.IsClosed AndAlso h.OpensAt >= h.ClosesAt Then
                    Return Result.Fail(h.DayName & ": closing time must be after opening time.", h.Weekday.ToString())
                End If
            Next
            If hours.All(Function(h) h.IsClosed) Then Return Result.Fail("Open at least one day a week.")
            Return Result.Success()
        End Function

        ''' <summary>Step 3. Field names: fullName, username, password, confirm.</summary>
        Public Shared Function ValidateOwner(fullName As String, username As String, password As String, confirm As String) As Result
            Dim n = If(fullName, String.Empty).Trim()
            If n.Length = 0 Then Return Result.Fail("Enter the Owner's full name.", "fullName")
            If n.Length > 120 Then Return Result.Fail("Use at most 120 characters.", "fullName")
            Dim u = Validators.CheckUsername(username)
            If u IsNot Nothing Then Return Result.Fail(u, "username")
            Dim p = Validators.CheckPassword(password)
            If p IsNot Nothing Then Return Result.Fail(p, "password")
            If Not String.Equals(password, confirm, StringComparison.Ordinal) Then Return Result.Fail("The two passwords don't match.", "confirm")
            Return Result.Success()
        End Function

        ''' <summary>Validates every step again and saves. Returns the Owner as a signed-in session user.</summary>
        Public Function Complete(input As SetupInput) As Result(Of SessionUser)
            Dim check = ValidateProfile(input.Profile)
            If Not check.Ok Then Return Result(Of SessionUser).Fail(check.Message, check.Field)
            check = ValidateHours(input.Hours)
            If Not check.Ok Then Return Result(Of SessionUser).Fail(check.Message, check.Field)
            check = ValidateOwner(input.OwnerFullName, input.OwnerUsername, input.OwnerPassword, input.OwnerPasswordConfirm)
            If Not check.Ok Then Return Result(Of SessionUser).Fail(check.Message, check.Field)

            If Not NeedsSetup() Then Return Result(Of SessionUser).Fail("This studio is already set up. Sign in instead.")

            Dim p = input.Profile
            Dim profile As New StudioProfile With {
                .StudioName = p.StudioName.Trim(),
                .Address = Validators.Clean(p.Address),
                .ContactNo = Validators.Clean(p.ContactNo),
                .Email = Validators.Clean(p.Email),
                .RefPrefix = p.RefPrefix,
                .SlotStepMin = If(p.SlotStepMin > 0, p.SlotStepMin, 5),
                .BufferMin = Math.Max(0, p.BufferMin),
                .IdleLockMin = If(p.IdleLockMin > 0, p.IdleLockMin, 15)
            }
            Dim owner As New AppUser With {
                .FullName = input.OwnerFullName.Trim(),
                .Username = Validators.NormalizeUsername(input.OwnerUsername),
                .PasswordHash = PasswordHasher.Hash(input.OwnerPassword),
                .Role = UserRole.Owner,
                .IsActive = True,
                .MustChangePassword = False
            }
            Try
                owner.UserId = _repo.CompleteSetup(profile, input.Hours.OrderBy(Function(h) h.Weekday).ToList(), owner)
            Catch ex As InvalidOperationException
                Return Result(Of SessionUser).Fail(ex.Message)
            End Try
            Return Result(Of SessionUser).Success(SessionUser.FromUser(owner), "Studio set up.")
        End Function

    End Class

End Namespace
