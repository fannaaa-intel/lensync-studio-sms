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
    ''' Cancels an appointment with a reason (PLAN.md §6.4). There is no "No-show" status: a client who never
    ''' arrives is cancelled as "Did not arrive". The time becomes free again; the record and its history stay.
    ''' </summary>
    Public NotInheritable Class CancelDrawer
        Inherits FormDrawer

        Private ReadOnly _svc As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _appt As AppointmentDetail
        Private ReadOnly cboReason As New LsSelect With {.LabelText = "Reason", .Placeholder = "Choose a reason"}
        Private ReadOnly txtReason As New LsInput With {.LabelText = "In your words", .Required = True, .MaxLength = AppointmentService.MaxReason,
                                                       .HintText = "Shown in the appointment's history and the Cancellations report."}

        Public Event Saved(message As String)

        Public Sub New(svc As AppServices, user As SessionUser, appt As AppointmentDetail)
            MyBase.New(440)
            _svc = svc
            _user = user
            _appt = appt
            Title = "Cancel " & appt.RefCode
            Subtitle = $"{appt.ClientName} · {AppointmentService.Moment(appt.StartAt)}"
            btnSave.Text = "Cancel appointment"
            btnSave.Glyph = Glyphs.Cancel
            btnCancel.Text = "Keep it"
            FooterHint = "Nothing is deleted."

            Dim intro = LsText.Para("The appointment keeps its reference code and history. Its time becomes free for other bookings right away.", Theme.Small)
            Stack(intro, 14)
            intro.Height = intro.NeededHeight()
            For Each r In AppointmentService.CancelReasons
                cboReason.Items.Add(New LsSelectItem(r, r))
            Next
            cboReason.Items.Add(New LsSelectItem("Another reason…", String.Empty))
            Stack(cboReason, 12)
            Stack(txtReason)
            AddHandler cboReason.SelectionChanged, Sub(s, e)
                                                       Dim v = CStr(cboReason.SelectedValue)
                                                       txtReason.Text = If(v, String.Empty)
                                                       If String.IsNullOrEmpty(v) Then txtReason.Focus()
                                                   End Sub
        End Sub

        Public Sub FocusFirst()
            cboReason.Focus()
        End Sub

        Protected Overrides Sub SaveClicked()
            If btnSave.IsBusy Then Return
            Try
                btnSave.SetBusy(True, "Cancelling…")
                Dim r = _svc.Appointments.Cancel(_user, _appt.AppointmentId, txtReason.Text)
                btnSave.SetBusy(False)
                If Not r.Ok Then
                    ShowError(r.Message, If(r.Field = "reason", txtReason, Nothing))
                    Return
                End If
                RaiseEvent Saved(r.Message)
                CloseDrawer()
            Catch ex As Exception
                btnSave.SetBusy(False)
                AppLog.Error("Cancelling an appointment failed.", ex)
                LsDialog.Error(FindForm(), "The appointment wasn't cancelled.", "LenSync couldn't reach the database. Nothing was changed.")
            End Try
        End Sub

    End Class

End Namespace
