-- =====================================================================================
-- LenSync · migration 001 · v1.3 → v1.4
-- Adds users.email and the password_resets table (emailed reset codes).
-- Only needed for a database created before v1.4. The app also does this by itself
-- (SchemaRepository.Upgrade) the first time it connects to an older database.
-- Safe to run again: the column is added only if missing, the table uses IF NOT EXISTS.
-- Runs on MariaDB 10.4 (XAMPP) and MySQL 8.
--   C:\xampp\mysql\bin\mysql.exe -u root -p < database\migrations\2026-12-08\001_v1.4_email_and_password_resets.sql
-- =====================================================================================

USE lensync_sms_db;

-- users.email (MySQL 8 has no ADD COLUMN IF NOT EXISTS, so check information_schema first)
SET @has_email := (SELECT COUNT(*) FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'users' AND COLUMN_NAME = 'email');
SET @sql := IF(@has_email = 0,
               'ALTER TABLE users ADD COLUMN email VARCHAR(120) NULL COMMENT ''v1.4: where password reset codes go'' AFTER full_name',
               'SELECT ''users.email already exists''');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

CREATE TABLE IF NOT EXISTS password_resets (
  code_id     INT UNSIGNED     NOT NULL AUTO_INCREMENT,
  user_id     INT UNSIGNED     NOT NULL,
  code_hash   CHAR(60)         NOT NULL,
  expires_at  DATETIME         NOT NULL,
  attempts    TINYINT UNSIGNED NOT NULL DEFAULT 0,
  used_at     DATETIME         NULL COMMENT 'Set when used, or when a newer code replaces it',
  created_at  DATETIME         NOT NULL,
  PRIMARY KEY (code_id),
  KEY ix_password_resets_user (user_id, created_at),
  CONSTRAINT fk_password_resets_user FOREIGN KEY (user_id) REFERENCES users (user_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
