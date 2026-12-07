Option Strict On
Option Explicit On
Option Infer On

Imports LenSync.Core.Models
Imports MySqlConnector

Namespace Data

    Public NotInheritable Class UserRepository
        Implements IUserRepository

        Private Const SelectColumns As String =
            "SELECT user_id, full_name, email, username, password_hash, role, is_active, must_change_pw, " &
            "failed_attempts, locked_until, last_login_at, created_at FROM users "

        Private ReadOnly _db As Db

        Public Sub New(db As Db)
            _db = db
        End Sub

        Public Function FindByUsername(username As String) As AppUser Implements IUserRepository.FindByUsername
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, SelectColumns & "WHERE username = @u LIMIT 1")
                    Db.Param(cmd, "@u", username)
                    Return ReadOne(cmd)
                End Using
            End Using
        End Function

        Public Function FindById(userId As Integer) As AppUser Implements IUserRepository.FindById
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, SelectColumns & "WHERE user_id = @id")
                    Db.Param(cmd, "@id", userId)
                    Return ReadOne(cmd)
                End Using
            End Using
        End Function

        Public Function CountActiveOwners() As Integer Implements IUserRepository.CountActiveOwners
            Using conn = _db.Open()
                Return CountActiveOwners(conn, Nothing)
            End Using
        End Function

        Friend Shared Function CountActiveOwners(conn As MySqlConnection, tx As MySqlTransaction) As Integer
            Using cmd = Db.Command(conn, "SELECT COUNT(*) FROM users WHERE role = 'OWNER' AND is_active = 1", tx)
                Return Convert.ToInt32(cmd.ExecuteScalar())
            End Using
        End Function

        Public Sub SaveLoginFailure(userId As Integer, failedAttempts As Integer, lockedUntil As DateTime?) Implements IUserRepository.SaveLoginFailure
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "UPDATE users SET failed_attempts = @f, locked_until = @l WHERE user_id = @id")
                    Db.Param(cmd, "@f", Math.Min(failedAttempts, 255))
                    Db.Param(cmd, "@l", If(lockedUntil.HasValue, CObj(lockedUntil.Value), Nothing))
                    Db.Param(cmd, "@id", userId)
                    cmd.ExecuteNonQuery()
                End Using
            End Using
        End Sub

        Public Sub SaveLoginSuccess(userId As Integer, at As DateTime) Implements IUserRepository.SaveLoginSuccess
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "UPDATE users SET failed_attempts = 0, locked_until = NULL, last_login_at = @at WHERE user_id = @id")
                    Db.Param(cmd, "@at", at)
                    Db.Param(cmd, "@id", userId)
                    cmd.ExecuteNonQuery()
                End Using
            End Using
        End Sub

        Public Sub UpdatePassword(userId As Integer, passwordHash As String, mustChange As Boolean) Implements IUserRepository.UpdatePassword
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "UPDATE users SET password_hash = @h, must_change_pw = @m, failed_attempts = 0, locked_until = NULL WHERE user_id = @id")
                    Db.Param(cmd, "@h", passwordHash)
                    Db.Param(cmd, "@m", mustChange)
                    Db.Param(cmd, "@id", userId)
                    cmd.ExecuteNonQuery()
                End Using
            End Using
        End Sub

        ' ---------------------------------------------------------------- staff accounts (Sprint 5)
        Public Function ListAll() As List(Of AppUser) Implements IUserRepository.ListAll
            Dim list As New List(Of AppUser)
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, SelectColumns & "ORDER BY is_active DESC, role DESC, full_name")
                    Using r = cmd.ExecuteReader()
                        While r.Read()
                            list.Add(Map(r))
                        End While
                    End Using
                End Using
            End Using
            Return list
        End Function

        Public Function UsernameTaken(username As String, excludeId As Integer?) As Boolean Implements IUserRepository.UsernameTaken
            Using conn = _db.Open()
                Using cmd = Db.Command(conn, "SELECT COUNT(*) FROM users WHERE username = @u AND (@x IS NULL OR user_id <> @x)")
                    Db.Param(cmd, "@u", username)
                    Db.Param(cmd, "@x", If(excludeId.HasValue, CObj(excludeId.Value), Nothing))
                    Return Convert.ToInt32(cmd.ExecuteScalar()) > 0
                End Using
            End Using
        End Function

        Public Function InsertUser(u As AppUser, audit As AuditEntry) As Integer Implements IUserRepository.InsertUser
            Return _db.InTransaction(
                Function(conn, tx)
                    Dim id = Insert(conn, tx, u)
                    If audit IsNot Nothing Then
                        audit.EntityId = id
                        AuditRepository.Insert(conn, tx, audit)
                    End If
                    Return id
                End Function)
        End Function

        Public Sub UpdateAccount(userId As Integer, fullName As String, role As UserRole, email As String, audit As AuditEntry) Implements IUserRepository.UpdateAccount
            _db.WriteWithAudit(
                Sub(conn, tx)
                    Using cmd = Db.Command(conn, "UPDATE users SET full_name = @n, role = @r, email = @e WHERE user_id = @id", tx)
                        Db.Param(cmd, "@n", fullName)
                        Db.Param(cmd, "@r", RoleCodes.ToDb(role))
                        Db.Param(cmd, "@e", If(String.IsNullOrEmpty(email), Nothing, email))
                        Db.Param(cmd, "@id", userId)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        Public Sub SetActive(userId As Integer, active As Boolean, audit As AuditEntry) Implements IUserRepository.SetActive
            _db.WriteWithAudit(
                Sub(conn, tx)
                    Using cmd = Db.Command(conn, "UPDATE users SET is_active = @a, failed_attempts = 0, locked_until = NULL WHERE user_id = @id", tx)
                        Db.Param(cmd, "@a", active)
                        Db.Param(cmd, "@id", userId)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        Public Sub ResetPassword(userId As Integer, passwordHash As String, audit As AuditEntry) Implements IUserRepository.ResetPassword
            _db.WriteWithAudit(
                Sub(conn, tx)
                    Using cmd = Db.Command(conn, "UPDATE users SET password_hash = @h, must_change_pw = 1, failed_attempts = 0, locked_until = NULL WHERE user_id = @id", tx)
                        Db.Param(cmd, "@h", passwordHash)
                        Db.Param(cmd, "@id", userId)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        Public Sub UpdateEmail(userId As Integer, email As String, audit As AuditEntry) Implements IUserRepository.UpdateEmail
            _db.WriteWithAudit(
                Sub(conn, tx)
                    Using cmd = Db.Command(conn, "UPDATE users SET email = @e WHERE user_id = @id", tx)
                        Db.Param(cmd, "@e", If(String.IsNullOrEmpty(email), Nothing, email))
                        Db.Param(cmd, "@id", userId)
                        cmd.ExecuteNonQuery()
                    End Using
                End Sub, audit)
        End Sub

        ''' <summary>Inserts a user inside the caller's transaction and returns its id.</summary>
        Friend Shared Function Insert(conn As MySqlConnection, tx As MySqlTransaction, u As AppUser) As Integer
            Const sql As String =
                "INSERT INTO users (full_name, email, username, password_hash, role, is_active, must_change_pw) " &
                "VALUES (@n, @e, @u, @h, @r, @a, @m)"
            Using cmd = Db.Command(conn, sql, tx)
                Db.Param(cmd, "@n", u.FullName)
                Db.Param(cmd, "@e", If(String.IsNullOrEmpty(u.Email), Nothing, u.Email))
                Db.Param(cmd, "@u", u.Username)
                Db.Param(cmd, "@h", u.PasswordHash)
                Db.Param(cmd, "@r", RoleCodes.ToDb(u.Role))
                Db.Param(cmd, "@a", u.IsActive)
                Db.Param(cmd, "@m", u.MustChangePassword)
                cmd.ExecuteNonQuery()
                Return CInt(cmd.LastInsertedId)
            End Using
        End Function

        Private Shared Function ReadOne(cmd As MySqlCommand) As AppUser
            Using r = cmd.ExecuteReader()
                If Not r.Read() Then Return Nothing
                Return Map(r)
            End Using
        End Function

        Private Shared Function Map(r As MySqlDataReader) As AppUser
                Return New AppUser With {
                    .UserId = Db.GetInt(r, "user_id"),
                    .FullName = Db.GetString(r, "full_name"),
                    .Email = Db.GetString(r, "email"),
                    .Username = Db.GetString(r, "username"),
                    .PasswordHash = Db.GetString(r, "password_hash"),
                    .Role = RoleCodes.FromDb(Db.GetString(r, "role")),
                    .IsActive = Db.GetBool(r, "is_active"),
                    .MustChangePassword = Db.GetBool(r, "must_change_pw"),
                    .FailedAttempts = Db.GetInt(r, "failed_attempts"),
                    .LockedUntil = Db.GetDateTime(r, "locked_until"),
                    .LastLoginAt = Db.GetDateTime(r, "last_login_at"),
                    .CreatedAt = Db.GetDateTime(r, "created_at").GetValueOrDefault()
                }
        End Function

    End Class

End Namespace
