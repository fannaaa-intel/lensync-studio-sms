-- =====================================================================================
-- LenSync · migration 002 · v1.4 → v1.5
-- Removes photographers: the studio has none (client revision v1.5).
--   1. drops the foreign key appointments → photographers
--   2. drops the index on (photographer_id, start_at)
--   3. drops the column appointments.photographer_id
--   4. drops the photographers table
-- Appointments themselves are untouched: every booking, status and history row stays.
-- Only the photographer names that were put on bookings are lost, so make a backup first
-- (Settings → Backup → Back up now) if you want to keep them.
--
-- The app does NOT run this by itself; LenSync v1.5 works with or without it.
-- Update LenSync on every PC first: an older LenSync still reads the photographers table.
-- Safe to run again: each step checks information_schema first.
-- Runs on MariaDB 10.4 (XAMPP) and MySQL 8.
--   C:\xampp\mysql\bin\mysql.exe -u root -p < database\migrations\2026-12-09\002_v1.5_remove_photographers.sql
-- =====================================================================================

USE lensync_sms_db;

-- 1. Foreign key first (the column and table can't go while it exists).
SET @has_fk := (SELECT COUNT(*) FROM information_schema.TABLE_CONSTRAINTS
                WHERE CONSTRAINT_SCHEMA = DATABASE() AND TABLE_NAME = 'appointments'
                  AND CONSTRAINT_NAME = 'fk_appointments_photographer' AND CONSTRAINT_TYPE = 'FOREIGN KEY');
SET @sql := IF(@has_fk > 0,
               'ALTER TABLE appointments DROP FOREIGN KEY fk_appointments_photographer',
               'SELECT ''fk_appointments_photographer already dropped''');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- 2. The index on (photographer_id, start_at).
SET @has_ix := (SELECT COUNT(*) FROM information_schema.STATISTICS
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'appointments'
                  AND INDEX_NAME = 'ix_appointments_photographer_start');
SET @sql := IF(@has_ix > 0,
               'ALTER TABLE appointments DROP INDEX ix_appointments_photographer_start',
               'SELECT ''ix_appointments_photographer_start already dropped''');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- 3. The column.
SET @has_col := (SELECT COUNT(*) FROM information_schema.COLUMNS
                 WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'appointments' AND COLUMN_NAME = 'photographer_id');
SET @sql := IF(@has_col > 0,
               'ALTER TABLE appointments DROP COLUMN photographer_id',
               'SELECT ''appointments.photographer_id already dropped''');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- 4. The table (nothing references it any more).
DROP TABLE IF EXISTS photographers;
