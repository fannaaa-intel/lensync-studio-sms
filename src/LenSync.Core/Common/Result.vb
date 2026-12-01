Option Strict On
Option Explicit On
Option Infer On

Namespace Common

    ''' <summary>
    ''' Outcome of a service call. Services return a Result instead of throwing for anything the user can fix,
    ''' so forms can show the message inline. <see cref="Field"/> names the input the message belongs to.
    ''' </summary>
    Public Class Result

        Public ReadOnly Property Ok As Boolean
        Public ReadOnly Property Message As String
        Public ReadOnly Property Field As String

        Protected Sub New(ok As Boolean, message As String, field As String)
            Me.Ok = ok
            Me.Message = If(message, String.Empty)
            Me.Field = If(field, String.Empty)
        End Sub

        Public Shared Function Success(Optional message As String = Nothing) As Result
            Return New Result(True, message, Nothing)
        End Function

        Public Shared Function Fail(message As String, Optional field As String = Nothing) As Result
            Return New Result(False, message, field)
        End Function

    End Class

    ''' <summary>A <see cref="Result"/> that carries a value when it succeeds.</summary>
    Public NotInheritable Class Result(Of T)
        Inherits Result

        Public ReadOnly Property Value As T

        Private Sub New(ok As Boolean, value As T, message As String, field As String)
            MyBase.New(ok, message, field)
            Me.Value = value
        End Sub

        Public Overloads Shared Function Success(value As T, Optional message As String = Nothing) As Result(Of T)
            Return New Result(Of T)(True, value, message, Nothing)
        End Function

        Public Overloads Shared Function Fail(message As String, Optional field As String = Nothing) As Result(Of T)
            Return New Result(Of T)(False, Nothing, message, field)
        End Function

    End Class

End Namespace
