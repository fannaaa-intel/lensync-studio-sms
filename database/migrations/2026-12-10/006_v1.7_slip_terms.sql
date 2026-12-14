-- =====================================================================================
-- LenSync · migration 006 · v1.6 → v1.7 (phase 6: terms and conditions on the slip)
-- Adds:
--   studio_profile.terms_text  TEXT, NULL   (the Owner's own terms; NULL = the standard text)
-- Existing studios keep NULL, so their slips print the standard terms until the Owner edits them in
-- Settings → Studio profile. Nothing is deleted. The app also does this by itself
-- (SchemaRepository.Upgrade) the first time it connects to an older database.
-- Safe to run again: the column is added only if missing.
-- Runs on MariaDB 10.4 (XAMPP) and MySQL 8.
--   C:\xampp\mysql\bin\mysql.exe -u root -p < database\migrations\2026-12-10\006_v1.7_slip_terms.sql
-- =====================================================================================

USE lensync_sms_db;

SET @has_col := (SELECT COUNT(*) FROM information_schema.COLUMNS
                 WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'studio_profile' AND COLUMN_NAME = 'terms_text');
SET @sql := IF(@has_col = 0,
               'ALTER TABLE studio_profile ADD COLUMN terms_text TEXT NULL COMMENT ''v1.7: slip terms and conditions, NULL = the standard text'' AFTER max_sessions_per_day',
               'SELECT ''studio_profile.terms_text already exists''');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
