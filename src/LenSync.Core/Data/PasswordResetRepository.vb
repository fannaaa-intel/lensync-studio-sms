Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models
Imports MySqlConnector

Namespace Data

    ''' <summary><c>password_resets</c>: one-time, emailed reset codes (v1.4). Only BCrypt hashes are stored.</summary>
    Public NotInheritable Class PasswordResetRepository
        Implements IPasswordResetRepository

        Private ReadOnly _db As Db

        Public Sub New(db As Db)
            _db = db
        End Sub

        Public Function RequestTimes(userId As Integer, since As DateTime) As List(Of DateTime) Implements IPasswordResetRepository.RequestTimes
            Dim list As New List(Of DateTime)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "SELECT created_at FROM password_resets WHERE user_id = @u AND created_at >= @s ORDER BY created_at DESC")
                    Db.Param(cmd, "@u", userId)
                    Db.Param(cmd, "@s", since)
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            list.Add(r.GetDateTime(0))
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

        Public Function Insert(userId As Integer, codeHash As String, createdAt As DateTime, expiresAt As DateTime) As Integer Implements IPasswordResetRepository.Insert
            Return _db.InTransaction(
                Function(conn, tx)
                    RetireUnused(conn, tx, userId, createdAt)
                    Using cmd = Db.Command(conn, "INSERT INTO password_resets (user_id, code_hash, expires_at, created_at) VALUES (@u, @h, @x, @c)", tx)
                        Db.Param(cmd, "@u", userId)
                        Db.Param(cmd, "@h", codeHash)
                        Db.Param(cmd, "@x", expiresAt)
                        Db.Param(cmd, "@c", createdAt)
                        cmd.ExecuteNonQuery()
                        Return CInt(cmd.LastInsertedId)
                    End Using
                End Function)
        End Function

        Public Sub Discard(resetId As Integer) Implements IPasswordResetRepository.Discard
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "DELETE FROM password_resets WHERE code_id = @id AND used_at IS NULL")
                    Db.Param(cmd, "@id", resetId)
                    cmd.ExecuteNonQuery()
                End Using
            End Using
        End Sub

        Public Function FindActive(userId As Integer, now As DateTime) As PasswordResetCode Implements IPasswordResetRepository.FindActive
            Const sql As String =
                "SELECT code_id, user_id, code_hash, expires_at, attempts, used_at, created_at FROM password_resets " &
                "WHERE user_id = @u AND used_at IS NULL AND expires_at > @n ORDER BY created_at DESC, code_id DESC LIMIT 1"
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, sql)
                    Db.Param(cmd, "@u", userId)
                    Db.Param(cmd, "@n", now)
                    Using r = cmd.ExecuteReader()
                        If Not r.Read() Then Return Nothing
                        Return New PasswordResetCode With {
                            .ResetId = Db.GetInt(r, "code_id"),
                            .UserId = Db.GetInt(r, "user_id"),
                            .CodeHash = Db.GetString(r, "code_hash"),
                            .ExpiresAt = Db.GetDateTime(r, "expires_at").GetValueOrDefault(),
                            .Attempts = Db.GetInt(r, "attempts"),
                            .UsedAt = Db.GetDateTime(r, "used_at"),
                            .CreatedAt = Db.GetDateTime(r, "created_at").GetValueOrDefault()}
                    End Using
                End Using
            End Using
        End Function

        Public Sub AddAttempt(resetId As Integer) Implements IPasswordResetRepository.AddAttempt
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "UPDATE password_resets SET attempts = LEAST(attempts + 1, 255) WHERE code_id = @id")
                    Db.Param(cmd, "@id", resetId)
                    cmd.ExecuteNonQuery()
                End Using
            End Using
        End Sub

        Public Sub CompleteReset(userId As Integer, passwordHash As String, at As DateTime, audit As AuditEntry) Implements IPasswordResetRepository.CompleteReset
            _db.WriteWithAudit(
                Sub(conn, tx)
                    RetireUnused(conn, tx, userId, at)
                    Using cmd = Db.Command(conn, "UPDATE users SET password_hash = @h, must_change_pw = 0, failed_attempts = 0, locked_until = NULL WHERE user_id = @id", tx)
                        Db.Param(cmd, "@h", passwordHash)
                        Db.Param(cmd, "@id", userId)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        Private Shared Sub RetireUnused(conn As MySqlConnection, tx As MySqlTransaction, userId As Integer, at As DateTime)
            Using cmd = Db.Command(conn, "UPDATE password_resets SET used_at = @at WHERE user_id = @u AND used_at IS NULL", tx)
                Db.Param(cmd, "@at", at)
                Db.Param(cmd, "@u", userId)
                cmd.ExecuteNonQuery()
            End Using
        End Sub

    End Class

End Namespace
