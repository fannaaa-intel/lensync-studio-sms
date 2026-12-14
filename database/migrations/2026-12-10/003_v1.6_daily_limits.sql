-- =====================================================================================
-- LenSync · migration 003 · v1.5 → v1.6
-- Adds the daily session limit: studio_profile.max_sessions_per_day (every day, NULL = no limit)
-- and the day_limits table (a limit for one date, which overrides the every-day limit).
-- Only needed for a database created before v1.6. The app also does this by itself
-- (SchemaRepository.Upgrade) the first time it connects to an older database.
-- Safe to run again: the column is added only if missing, the table uses IF NOT EXISTS.
-- Runs on MariaDB 10.4 (XAMPP) and MySQL 8.
--   C:\xampp\mysql\bin\mysql.exe -u root -p < database\migrations\2026-12-10\003_v1.6_daily_limits.sql
-- =====================================================================================

USE lensync_sms_db;

SET @has_max := (SELECT COUNT(*) FROM information_schema.COLUMNS
                 WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'studio_profile' AND COLUMN_NAME = 'max_sessions_per_day');
SET @sql := IF(@has_max = 0,
               'ALTER TABLE studio_profile ADD COLUMN max_sessions_per_day TINYINT UNSIGNED NULL COMMENT ''v1.6: most sessions a day, NULL = no limit'' AFTER idle_lock_min',
               'SELECT ''studio_profile.max_sessions_per_day already exists''');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

CREATE TABLE IF NOT EXISTS day_limits (
  limit_date    DATE             NOT NULL,
  max_sessions  TINYINT UNSIGNED NOT NULL,
  note          VARCHAR(120)     NULL,
  PRIMARY KEY (limit_date),
  CONSTRAINT ck_day_limits_max CHECK (max_sessions BETWEEN 1 AND 50)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
