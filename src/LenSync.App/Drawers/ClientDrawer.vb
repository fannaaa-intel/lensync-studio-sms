Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Kit
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Drawers

    ''' <summary>
    ''' Add or edit a client (PLAN.md §6.2). While the mobile number is typed, LenSync checks whether it is
    ''' already on file and offers to open that client instead.
    ''' </summary>
    Public NotInheritable Class ClientDrawer
        Inherits FormDrawer

        Private ReadOnly _svc As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _clientId As Integer?
        Private ReadOnly txtFullName As New LsInput With {.LabelText = "Full name", .Required = True, .MaxLength = 120}
        Private ReadOnly txtMobile As New LsInput With {.LabelText = "Mobile number", .Required = True, .MaxLength = 20, .Placeholder = "0917 555 0140"}
        Private ReadOnly txtEmail As New LsInput With {.LabelText = "Email (optional)", .MaxLength = 120}
        Private ReadOnly txtSocial As New LsInput With {.LabelText = "Facebook / Messenger name (optional)", .MaxLength = 120,
                                                       .HintText = "Many clients book through chat. This helps staff find the right conversation."}
        Private ReadOnly txtNotes As New LsInput With {.LabelText = "Notes", .MaxLength = 2000, .Multiline = True, .Placeholder = "Preferences, reminders"}
        Private ReadOnly ntcDuplicate As New LsNotice()
        Private ReadOnly lnkOpenDuplicate As New LsLink With {.Glyph = Glyphs.Contact}
        Private ReadOnly tmrDuplicate As New Timer With {.Interval = 300}
        Private _duplicate As Client
        Private _dupTop As Integer

        ''' <summary>Raised after a successful save with the client's id.</summary>
        Public Event Saved(clientId As Integer)
        ''' <summary>Raised when the user chooses to open the existing client with the same mobile.</summary>
        Public Event OpenClientRequested(clientId As Integer)

        Public Sub New(svc As AppServices, user As SessionUser, existing As Client)
            MyBase.New(460)
            _svc = svc
            _user = user
            _clientId = If(existing Is Nothing, CType(Nothing, Integer?), existing.ClientId)
            Title = If(existing Is Nothing, "Add a client", "Edit client")
            Subtitle = If(existing Is Nothing, "New client", existing.FullName)
            FooterHint = "Clients are archived, never deleted."
            btnSave.Text = If(existing Is Nothing, "Add client", "Save changes")

            If existing IsNot Nothing Then
                txtFullName.Text = existing.FullName
                txtMobile.Text = Validators.FormatMobile(existing.MobileNo)
                txtEmail.Text = existing.Email
                txtSocial.Text = existing.SocialHandle
                txtNotes.Text = existing.Notes
            End If

            Section("Contact")
            Stack(txtFullName)
            StackRow(txtMobile, txtEmail)
            _dupTop = CurrentY
            Stack(txtSocial)
            Section("Notes")
            Stack(txtNotes)

            ntcDuplicate.Width = FieldWidth
            lnkOpenDuplicate.Visible = False
            AddHandler lnkOpenDuplicate.Click, Sub(s, e) If _duplicate IsNot Nothing Then RaiseEvent OpenClientRequested(_duplicate.ClientId)
            AddHandler txtMobile.ValueChanged, Sub(s, e)
                                                   tmrDuplicate.Stop()
                                                   tmrDuplicate.Start()
                                               End Sub
            AddHandler tmrDuplicate.Tick, Sub(s, e)
                                              tmrDuplicate.Stop()
                                              CheckDuplicate()
                                          End Sub
        End Sub

        Public Sub FocusFirst()
            txtFullName.Focus()
        End Sub

        Private Sub CheckDuplicate()
            Dim found As Client = Nothing
            Try
                found = _svc.Clients.FindDuplicate(txtMobile.Text, _clientId)
            Catch ex As Exception
                AppLog.Error("Duplicate mobile check failed.", ex)
            End Try
            ShowDuplicate(found)
        End Sub

        Private Sub ShowDuplicate(found As Client)
            Dim wasShown = ntcDuplicate.Visible
            _duplicate = found
            If found Is Nothing Then
                If wasShown Then
                    Dim h = ntcDuplicate.Height + lnkOpenDuplicate.Height + Theme.Dpi(14)
                    Body.Controls.Remove(ntcDuplicate)
                    Body.Controls.Remove(lnkOpenDuplicate)
                    ntcDuplicate.Visible = False
                    lnkOpenDuplicate.Visible = False
                    ShiftBelow(_dupTop, -h)
                End If
                Return
            End If
            ntcDuplicate.ShowMessage(LsNoticeKind.Warning,
                                     $"{Validators.FormatMobile(found.MobileNo)} is already on file for {found.FullName}{If(found.IsArchived, " (archived)", "")}.",
                                     "If it's the same person, open their profile instead of adding them twice.")
            lnkOpenDuplicate.Text = $"Open {found.FullName.Split(" "c)(0)}'s profile"
            lnkOpenDuplicate.Visible = True
            If Not wasShown Then
                Dim h = ntcDuplicate.Height + lnkOpenDuplicate.Height + Theme.Dpi(14)
                ShiftBelow(_dupTop, h)
                ntcDuplicate.Location = New Point(FieldLeft, _dupTop)
                lnkOpenDuplicate.Location = New Point(FieldLeft, _dupTop + ntcDuplicate.Height + Theme.Dpi(4))
                Body.Controls.Add(ntcDuplicate)
                Body.Controls.Add(lnkOpenDuplicate)
            End If
        End Sub

        Protected Overrides Sub SaveClicked()
            If btnSave.IsBusy Then Return
            Dim input As New ClientInput With {
                .ClientId = _clientId, .FullName = txtFullName.Text, .Mobile = txtMobile.Text,
                .Email = txtEmail.Text, .SocialHandle = txtSocial.Text, .Notes = txtNotes.Text}
            Try
                btnSave.SetBusy(True, "Saving…")
                Dim r = _svc.Clients.Save(_user, input)
                If Not r.Ok AndAlso r.Field = ClientService.DuplicateField Then
                    btnSave.SetBusy(False)
                    If Not LsDialog.Confirm(FindForm(), "This mobile number is already on file.", r.Message & " Save this client anyway as a different person?", "Save anyway", "Go back") Then
                        txtMobile.Focus()
                        Return
                    End If
                    btnSave.SetBusy(True, "Saving…")
                    r = _svc.Clients.Save(_user, input, allowDuplicateMobile:=True)
                End If
                btnSave.SetBusy(False)
                If Not r.Ok Then
                    Select Case r.Field
                        Case "fullName" : ShowError(r.Message, txtFullName)
                        Case "mobile" : ShowError(r.Message, txtMobile)
                        Case "email" : ShowError(r.Message, txtEmail)
                        Case "social" : ShowError(r.Message, txtSocial)
                        Case "notes" : ShowError(r.Message, txtNotes)
                        Case Else : ShowError(r.Message, Nothing)
                    End Select
                    Return
                End If
                RaiseEvent Saved(r.Value)
                CloseDrawer()
            Catch ex As Exception
                btnSave.SetBusy(False)
                AppLog.Error("Saving a client failed.", ex)
                LsDialog.Error(FindForm(), "The client wasn't saved.", "LenSync couldn't reach the database. Nothing was changed.")
            End Try
        End Sub

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then tmrDuplicate.Dispose()
            MyBase.Dispose(disposing)
        End Sub

    End Class

End Namespace
