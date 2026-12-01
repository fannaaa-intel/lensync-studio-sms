Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Common
Imports LenSync.Core.Data
Imports LenSync.Core.Models

Namespace Services

    Public Interface IAuditService
        Sub Record(userId As Integer?, action As String, entity As String, Optional entityId As Integer? = Nothing, Optional details As String = Nothing)
    End Interface

    ''' <summary>
    ''' Writes the audit trail (PLAN.md §6.6 Activity Log). Auditing must never block the user's work:
    ''' if the write fails, the error goes to the log file and the action carries on.
    ''' </summary>
    Public NotInheritable Class AuditService
        Implements IAuditService

        Private ReadOnly _repo As IAuditRepository

        Public Sub New(repo As IAuditRepository)
            _repo = repo
        End Sub

        Public Sub Record(userId As Integer?, action As String, entity As String, Optional entityId As Integer? = Nothing, Optional details As String = Nothing) Implements IAuditService.Record
            Try
                _repo.Insert(New AuditEntry With {
                    .UserId = userId,
                    .Action = action,
                    .Entity = entity,
                    .EntityId = entityId,
                    .Details = details
                })
            Catch ex As Exception
                AppLog.Error("Audit write failed for action " & action & ".", ex)
            End Try
        End Sub

        ''' <summary>The latest entries, newest first. Owner only (PLAN.md §4).</summary>
        Public Function Recent(session As SessionUser, Optional limit As Integer = 50) As Result(Of List(Of AuditEntry))
            If session Is Nothing OrElse Not session.IsOwner Then
                Return Result(Of List(Of AuditEntry)).Fail("Only the Owner can view the activity log.")
            End If
            Return Result(Of List(Of AuditEntry)).Success(_repo.Recent(limit))
        End Function

    End Class

End Namespace
