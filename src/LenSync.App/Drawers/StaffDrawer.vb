Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models

Namespace Drawers

    ''' <summary>
    ''' Add a staff account or edit its name and role (Owner only, PLAN.md §6.1). A new account gets a temporary
    ''' password that is shown once; the person chooses their own at first sign-in. The username can't change.
    ''' </summary>
    Public NotInheritable Class StaffDrawer
        Inherits FormDrawer

        Private ReadOnly _svc As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _existing As AppUser
        Private ReadOnly txtName As New LsInput With {.LabelText = "Full name", .Required = True, .MaxLength = 120, .Placeholder = "As it should appear in the log"}
        Private ReadOnly txtUsername As New LsInput With {.LabelText = "Username", .Required = True, .MaxLength = 40, .Glyph = Glyphs.Contact,
                                                         .HintText = "Letters, numbers, dots or underscores. Used to sign in."}
        Private ReadOnly txtEmail As New LsInput With {.LabelText = "Email (optional)", .MaxLength = 120, .Glyph = Glyphs.Mail, .Placeholder = "name@gmail.com",
                                                      .HintText = "Forgot password? emails a reset code here."}
        Private ReadOnly cboRole As New LsSelect With {.LabelText = "Role"}
        Private ReadOnly lblRole As LsText = LsText.Para(String.Empty, Theme.Small)

        ''' <summary>After a save. <paramref name="issued"/> holds the temporary password for a new account; Nothing for an edit.</summary>
        Public Event Saved(userId As Integer, issued As TempPasswordIssued, message As String)

        Public Sub New(svc As AppServices, user As SessionUser, existing As AppUser)
            MyBase.New(440)
            _svc = svc
            _user = user
            _existing = existing
            Title = If(existing Is Nothing, "Add a staff account", "Edit " & existing.FullName)
            Subtitle = If(existing Is Nothing, "LenSync makes a temporary password for them", "Signs in as " & existing.Username)
            btnSave.Text = If(existing Is Nothing, "Create account", "Save changes")
            FooterHint = "Accounts are deactivated, never deleted."
            cboRole.Items.Add(New LsSelectItem("Staff · front desk", UserRole.Staff))
            cboRole.Items.Add(New LsSelectItem("Owner · everything, including staff and backups", UserRole.Owner))
            cboRole.SelectValue(If(existing Is Nothing, UserRole.Staff, existing.Role))
            If existing IsNot Nothing Then
                txtName.Text = existing.FullName
                txtUsername.Text = existing.Username
                txtEmail.Text = If(existing.Email, String.Empty)
                txtUsername.Enabled = False
                txtUsername.HintText = "Usernames can't change; make a new account if needed."
            End If
            Section("Person")
            Stack(txtName)
            Stack(txtUsername)
            Stack(txtEmail)
            Section("Access")
            Stack(cboRole, 8)
            Stack(lblRole)
            UpdateRoleText()
            AddHandler cboRole.SelectionChanged, Sub(s, e) UpdateRoleText()
        End Sub

        Private Sub UpdateRoleText()
            Dim owner = cboRole.SelectedValue IsNot Nothing AndAlso CType(cboRole.SelectedValue, UserRole) = UserRole.Owner
            lblRole.Text = If(owner,
                "Owners can change prices, hours and studio details, manage staff accounts, back up and restore, and see the Activity Log.",
                "Staff run the front desk: appointments, clients and reports (except the Activity Log). They can't archive clients or change settings.")
            lblRole.Height = lblRole.NeededHeight()
        End Sub

        Public Sub FocusFirst()
            txtName.Focus()
        End Sub

        Protected Overrides Sub SaveClicked()
            If btnSave.IsBusy Then Return
            Dim input As New StaffInput With {
                .UserId = If(_existing Is Nothing, CType(Nothing, Integer?), _existing.UserId),
                .FullName = txtName.Text, .Username = txtUsername.Text, .Email = txtEmail.Text,
                .Role = CType(If(cboRole.SelectedValue, UserRole.Staff), UserRole)}
            Try
                btnSave.SetBusy(True, "Saving…")
                If _existing Is Nothing Then
                    Dim r = _svc.Staff.Create(_user, input)
                    btnSave.SetBusy(False)
                    If Not r.Ok Then
                        ShowError(r.Message, If(r.Field = "fullName", txtName, If(r.Field = "username", txtUsername, If(r.Field = "email", txtEmail, Nothing))))
                        Return
                    End If
                    RaiseEvent Saved(r.Value.UserId, r.Value, r.Message)
                Else
                    Dim r = _svc.Staff.Update(_user, input)
                    btnSave.SetBusy(False)
                    If Not r.Ok Then
                        ShowError(r.Message, If(r.Field = "fullName", txtName, If(r.Field = "email", txtEmail, Nothing)))
                        Return
                    End If
                    RaiseEvent Saved(_existing.UserId, Nothing, r.Message)
                End If
                CloseDrawer()
            Catch ex As Exception
                btnSave.SetBusy(False)
                AppLog.Error("Saving a staff account failed.", ex)
                LsDialog.Error(FindForm(), "The account wasn't saved.", "LenSync couldn't reach the database. Nothing was changed.")
            End Try
        End Sub

    End Class

End Namespace
