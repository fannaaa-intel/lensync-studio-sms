Option Strict On
Option Explicit On
Option Infer On

Namespace Services

    ''' <summary>BCrypt.Net-Next with cost 11 (PLAN.md §1.3).</summary>
    Public NotInheritable Class PasswordHasher

        Private Sub New()
        End Sub

        Public Const WorkFactor As Integer = 11

        Public Shared Function Hash(password As String) As String
            Return BCrypt.Net.BCrypt.HashPassword(password, WorkFactor)
        End Function

        ''' <summary>False for a wrong password or a malformed hash; never throws.</summary>
        Public Shared Function Verify(password As String, hash As String) As Boolean
            If String.IsNullOrEmpty(password) OrElse String.IsNullOrEmpty(hash) Then Return False
            Try
                Return BCrypt.Net.BCrypt.Verify(password, hash)
            Catch
                Return False
            End Try
        End Function

    End Class

End Namespace
