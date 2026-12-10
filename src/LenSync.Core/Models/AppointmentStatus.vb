Option Strict On
Option Explicit On
Option Infer On

Namespace Models

    ''' <summary>
    ''' Appointment lifecycle (PLAN.md §6.4, v1.7): Pending, Completed, Cancelled, Rescheduled. There is no
    ''' "No-show" (a client who never arrives is Cancelled with a reason) and, since v1.7, no Confirmed or
    ''' Checked-in step. Values match the <c>appointments.status</c> ENUM.
    ''' </summary>
    Public Enum AppointmentStatus
        Pending
        Completed
        Cancelled
        Rescheduled
    End Enum

    Public NotInheritable Class StatusCodes

        Private Sub New()
        End Sub

        ''' <summary>Statuses that hold a time on the calendar (used by the conflict check): Pending only.</summary>
        Public Shared ReadOnly Active As AppointmentStatus() = {AppointmentStatus.Pending}

        Public Shared Function ToDb(s As AppointmentStatus) As String
            Select Case s
                Case AppointmentStatus.Pending : Return "PENDING"
                Case AppointmentStatus.Completed : Return "COMPLETED"
                Case AppointmentStatus.Cancelled : Return "CANCELLED"
                Case Else : Return "RESCHEDULED"
            End Select
        End Function

        ''' <summary>
        ''' Reads a stored status. The pre-v1.7 codes CONFIRMED and CHECKED_IN (an unmigrated database or an
        ''' older backup) read as Pending, which is what the v1.7 upgrade turns them into.
        ''' </summary>
        Public Shared Function FromDb(code As String) As AppointmentStatus
            Select Case If(code, String.Empty).ToUpperInvariant()
                Case "PENDING", "CONFIRMED", "CHECKED_IN" : Return AppointmentStatus.Pending
                Case "COMPLETED" : Return AppointmentStatus.Completed
                Case "CANCELLED" : Return AppointmentStatus.Cancelled
                Case "RESCHEDULED" : Return AppointmentStatus.Rescheduled
                Case Else : Throw New ArgumentOutOfRangeException(NameOf(code), code, "Unknown appointment status.")
            End Select
        End Function

        Public Shared Function Display(s As AppointmentStatus) As String
            Return s.ToString()
        End Function

    End Class

End Namespace
