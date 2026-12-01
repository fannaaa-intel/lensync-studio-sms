Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models
Imports MySqlConnector

Namespace Data

    Public NotInheritable Class AuditRepository
        Implements IAuditRepository

        Private ReadOnly _db As Db

        Public Sub New(db As Db)
            _db = db
        End Sub

        Public Sub Insert(entry As AuditEntry) Implements IAuditRepository.Insert
            Using conn = _db.Open()
                Insert(conn, Nothing, entry)
            End Using
        End Sub

        ''' <summary>Writes an audit row inside the caller's transaction, so it commits or rolls back with the change.</summary>
        Friend Shared Sub Insert(conn As MySqlConnection, tx As MySqlTransaction, entry As AuditEntry)
            Const sql As String =
                "INSERT INTO audit_log (user_id, action, entity, entity_id, details) VALUES (@u, @a, @e, @id, @d)"
            Using cmd = Db.Command(conn, sql, tx)
                Db.Param(cmd, "@u", If(entry.UserId.HasValue, CObj(entry.UserId.Value), Nothing))
                Db.Param(cmd, "@a", Truncate(entry.Action, 40))
                Db.Param(cmd, "@e", Truncate(entry.Entity, 40))
                Db.Param(cmd, "@id", If(entry.EntityId.HasValue, CObj(entry.EntityId.Value), Nothing))
                Db.Param(cmd, "@d", entry.Details)
                cmd.ExecuteNonQuery()
            End Using
        End Sub

        Public Function Recent(limit As Integer) As List(Of AuditEntry) Implements IAuditRepository.Recent
            Dim list As New List(Of AuditEntry)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "SELECT audit_id, user_id, action, entity, entity_id, details, created_at FROM audit_log ORDER BY audit_id DESC LIMIT @n")
                    Db.Param(cmd, "@n", Math.Max(1, limit))
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            Dim uid = r.GetOrdinal("user_id")
                            Dim eid = r.GetOrdinal("entity_id")
                            list.Add(New AuditEntry With {
                                .AuditId = Db.GetInt(r, "audit_id"),
                                .UserId = If(r.IsDBNull(uid), CType(Nothing, Integer?), Convert.ToInt32(r.GetValue(uid))),
                                .Action = Db.GetString(r, "action"),
                                .Entity = Db.GetString(r, "entity"),
                                .EntityId = If(r.IsDBNull(eid), CType(Nothing, Integer?), Convert.ToInt32(r.GetValue(eid))),
                                .Details = Db.GetString(r, "details"),
                                .CreatedAt = Db.GetDateTime(r, "created_at").GetValueOrDefault()
                            })
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

        Private Shared Function Truncate(s As String, max As Integer) As String
            If s Is Nothing Then Return String.Empty
            Return If(s.Length <= max, s, s.Substring(0, max))
        End Function

    End Class

End Namespace
