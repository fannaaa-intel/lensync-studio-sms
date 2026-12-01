Option Strict On
Option Explicit On
Option Infer On

Namespace Models

    ''' <summary>
    ''' Appointment lifecycle (PLAN.md §6.4, v1.2). There is no "No-show": a client who never arrives is
    ''' Cancelled with a reason. Values match the <c>appointments.status</c> ENUM.
    ''' </summary>
    Public Enum AppointmentStatus
        Pending
        Confirmed
        CheckedIn
        Completed
        Cancelled
        Rescheduled
    End Enum

    Public NotInheritable Class StatusCodes

        Private Sub New()
        End Sub

        ''' <summary>Statuses that hold a time on the calendar (used by the conflict check).</summary>
        Public Shared ReadOnly Active As AppointmentStatus() = {AppointmentStatus.Pending, AppointmentStatus.Confirmed, AppointmentStatus.CheckedIn}

        Public Shared Function ToDb(s As AppointmentStatus) As String
            Select Case s
                Case AppointmentStatus.Pending : Return "PENDING"
                Case AppointmentStatus.Confirmed : Return "CONFIRMED"
                Case AppointmentStatus.CheckedIn : Return "CHECKED_IN"
                Case AppointmentStatus.Completed : Return "COMPLETED"
                Case AppointmentStatus.Cancelled : Return "CANCELLED"
                Case Else : Return "RESCHEDULED"
            End Select
        End Function

        Public Shared Function FromDb(code As String) As AppointmentStatus
            Select Case If(code, String.Empty).ToUpperInvariant()
                Case "PENDING" : Return AppointmentStatus.Pending
                Case "CONFIRMED" : Return AppointmentStatus.Confirmed
                Case "CHECKED_IN" : Return AppointmentStatus.CheckedIn
                Case "COMPLETED" : Return AppointmentStatus.Completed
                Case "CANCELLED" : Return AppointmentStatus.Cancelled
                Case "RESCHEDULED" : Return AppointmentStatus.Rescheduled
                Case Else : Throw New ArgumentOutOfRangeException(NameOf(code), code, "Unknown appointment status.")
            End Select
        End Function

        Public Shared Function Display(s As AppointmentStatus) As String
            Select Case s
                Case AppointmentStatus.CheckedIn : Return "Checked-in"
                Case Else : Return s.ToString()
            End Select
        End Function

    End Class

End Namespace
