Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.App.Drawers
Imports LenSync.App.Kit
Imports LenSync.App.Reports
Imports LenSync.App.Shell
Imports LenSync.Core.Common
Imports LenSync.Core.Models
Imports LenSync.Core.Services

Namespace Views

    ''' <summary>
    ''' The appointment actions every front-desk view offers (Appointments, Today, Calendar, Availability), in one
    ''' place: the booking / edit / reschedule drawer, cancel with a reason, Confirm → Check in → Complete, the
    ''' printed slip and the confirmation message. Drawers slide over the host view. After any change it raises
    ''' <see cref="Changed"/> (the host reloads) and tells the other views through
    ''' <see cref="AppServices.NotifyScheduleChanged"/>.
    ''' </summary>
    Public NotInheritable Class AppointmentDesk
        Implements IDisposable

        Private ReadOnly _svc As AppServices
        Private ReadOnly _user As SessionUser
        Private ReadOnly _host As ModuleView
        Private _drawer As LsDrawer

        ''' <summary>An appointment was saved or changed. The id is the one to select (the new one after a reschedule).</summary>
        Public Event Changed(appointmentId As Integer)
        ''' <summary>A drawer closed (the host can put focus back where it was).</summary>
        Public Event DrawerClosed As EventHandler

        Public Sub New(svc As AppServices, user As SessionUser, host As ModuleView)
            _svc = svc
            _user = user
            _host = host
        End Sub

        Public ReadOnly Property IsDrawerOpen As Boolean
            Get
                Return _drawer IsNot Nothing AndAlso _drawer.IsOpen
            End Get
        End Property

        ' ---------------------------------------------------------------- drawers
        ''' <summary>Opens the booking drawer; a day/time, package and add-ons chosen elsewhere are pre-filled.</summary>
        Public Sub NewAppointment(Optional prefillStart As DateTime? = Nothing, Optional packageId As Integer? = Nothing,
                                  Optional addons As IEnumerable(Of AddonChoice) = Nothing)
            Dim d As New AppointmentDrawer(_svc, _user, AppointmentDrawerMode.Book, Nothing, prefillStart, packageId, addons)
            ShowDrawer(d)
            AddHandler d.Saved, Sub(outcome, message) AfterChange(outcome.AppointmentId, message)
            d.OpenOver(_host)
        End Sub

        ''' <summary>Runs an inspector button for <paramref name="d"/>.</summary>
        Public Sub Run(action As AppointmentActions, d As AppointmentDetail)
            If d Is Nothing OrElse action = AppointmentActions.None Then Return
            Select Case action
                Case AppointmentActions.Confirm, AppointmentActions.CheckIn, AppointmentActions.Complete
                    MoveStatus(action, d.AppointmentId)
                Case AppointmentActions.Edit, AppointmentActions.Reschedule
                    Dim mode = If(action = AppointmentActions.Edit, AppointmentDrawerMode.Edit, AppointmentDrawerMode.Reschedule)
                    Dim drawer As New AppointmentDrawer(_svc, _user, mode, d)
                    ShowDrawer(drawer)
                    AddHandler drawer.Saved, Sub(outcome, message) AfterChange(outcome.AppointmentId, message)
                    drawer.OpenOver(_host)
                Case AppointmentActions.Cancel
                    Dim drawer As New CancelDrawer(_svc, _user, d)
                    ShowDrawer(drawer)
                    AddHandler drawer.Saved, Sub(message) AfterChange(d.AppointmentId, message)
                    drawer.OpenIn(_host)
                    drawer.FocusFirst()
            End Select
        End Sub

        ''' <summary>Confirm, Check in or Complete without a drawer.</summary>
        Public Sub MoveStatus(action As AppointmentActions, appointmentId As Integer)
            Dim r As Result = Nothing
            If Not Attempt(Sub()
                               Select Case action
                                   Case AppointmentActions.Confirm : r = _svc.Appointments.Confirm(_user, appointmentId)
                                   Case AppointmentActions.CheckIn : r = _svc.Appointments.CheckIn(_user, appointmentId)
                                   Case Else : r = _svc.Appointments.Complete(_user, appointmentId)
                               End Select
                           End Sub, "The appointment wasn't changed.") Then Return
            If Not r.Ok Then
                LsDialog.Warning(_host.FindForm(), "Not changed", r.Message)
                RaiseEvent Changed(appointmentId)   ' it changed elsewhere: show the current state
                Return
            End If
            AfterChange(appointmentId, r.Message)
        End Sub

        Private Sub ShowDrawer(d As LsDrawer)
            CloseDrawer()
            _drawer = d
            AddHandler d.DrawerClosed, Sub(s, e)
                                           RaiseEvent DrawerClosed(Me, EventArgs.Empty)
                                           ' Dispose after the close animation has removed it from the host.
                                           If _drawer IsNot d Then d.Dispose()
                                       End Sub
        End Sub

        ''' <summary>Closes the open drawer, if any (a new one replaces it).</summary>
        Public Sub CloseDrawer()
            If _drawer Is Nothing Then Return
            Dim old = _drawer
            _drawer = Nothing
            If old.IsOpen Then old.CloseDrawer() Else old.Dispose()
        End Sub

        Private Sub AfterChange(appointmentId As Integer, message As String)
            Toast(If(String.IsNullOrEmpty(message), "Saved.", message), LsToastKind.Success)
            RaiseEvent Changed(appointmentId)
            _svc.NotifyScheduleChanged(_host)
        End Sub

        ' ---------------------------------------------------------------- slip and message
        ''' <summary>Shows the A5 slip preview with Print and Save as PDF.</summary>
        Public Sub PrintSlip(appointmentId As Integer)
            Dim slip As AppointmentSlip = Nothing
            If Not Attempt(Sub() slip = _svc.FrontDesk.GetSlip(appointmentId), "The slip couldn't load.") Then Return
            If slip Is Nothing Then
                LsDialog.Warning(_host.FindForm(), "That appointment no longer exists.", "Press F5 to refresh.")
                Return
            End If
            SlipPreviewDialog.ShowSlip(_host.FindForm(), slip)
        End Sub

        ''' <summary>Puts the ready-made confirmation message on the clipboard (PLAN.md §6.4).</summary>
        Public Sub CopyConfirmation(appointmentId As Integer)
            Dim text As String = Nothing
            If Not Attempt(Sub() text = _svc.FrontDesk.ConfirmationText(appointmentId), "The message couldn't be prepared.") Then Return
            If text Is Nothing Then Return
            If CopyToClipboard(text) Then Toast("Confirmation message copied. Paste it into Messenger or SMS.", LsToastKind.Success)
        End Sub

        ''' <summary>Clipboard with a retry: another program can hold it for a moment.</summary>
        Public Shared Function CopyToClipboard(text As String) As Boolean
            For tries = 1 To 3
                Try
                    Clipboard.SetText(text)
                    Return True
                Catch ex As Runtime.InteropServices.ExternalException
                    Threading.Thread.Sleep(60)
                End Try
            Next
            LsDialog.Warning(Form.ActiveForm, "The clipboard is busy.", "Another program is using the clipboard. Try Copy again in a moment.")
            Return False
        End Function

        ' ---------------------------------------------------------------- helpers
        Private Function Attempt(work As Action, failureTitle As String) As Boolean
            Try
                Cursor.Current = Cursors.WaitCursor
                work()
                Return True
            Catch ex As Exception
                AppLog.Error(failureTitle, ex)
                LsDialog.Error(_host.FindForm(), failureTitle, "LenSync couldn't reach the database. Check that MySQL is running in XAMPP, then press F5.")
                Return False
            Finally
                Cursor.Current = Cursors.Default
            End Try
        End Function

        Private Sub Toast(message As String, kind As LsToastKind)
            Dim f = _host.FindForm()
            If f IsNot Nothing Then LsToast.Pop(f, message, kind)
        End Sub

        Public Sub Dispose() Implements IDisposable.Dispose
            If _drawer IsNot Nothing Then
                _drawer.Dispose()
                _drawer = Nothing
            End If
        End Sub

    End Class

End Namespace
