-- =====================================================================================
-- LenSync · migration 004 · v1.6 → v1.7 (phase 1: statuses)
-- Appointments keep only four statuses: Pending, Completed, Cancelled, Rescheduled.
-- Confirmed and Checked-in rows (appointments and appointment_status_log) become Pending,
-- then the three status ENUM columns are narrowed. No row is deleted. A log entry that
-- recorded a Confirm or Check-in keeps it in its remark ("Confirmed (before v1.7)").
-- Only needed for a database created before v1.7. The app also does this by itself
-- (SchemaRepository.Upgrade) the first time it connects to an older database.
-- Safe to run again: the UPDATEs then change nothing and MODIFY sets the same definition.
-- Runs on MariaDB 10.4 (XAMPP) and MySQL 8.
--   C:\xampp\mysql\bin\mysql.exe -u root -p < database\migrations\2026-12-10\004_v1.7_four_statuses.sql
-- =====================================================================================

USE lensync_sms_db;

-- 1. Data first, so the ALTERs below never meet a value they no longer allow.
UPDATE appointments SET status = 'PENDING' WHERE status IN ('CONFIRMED','CHECKED_IN');

UPDATE appointment_status_log
   SET remark    = COALESCE(remark, CASE to_status WHEN 'CONFIRMED' THEN 'Confirmed (before v1.7)' ELSE 'Checked in (before v1.7)' END),
       to_status = 'PENDING'
 WHERE to_status IN ('CONFIRMED','CHECKED_IN');

UPDATE appointment_status_log SET from_status = 'PENDING' WHERE from_status IN ('CONFIRMED','CHECKED_IN');

-- 2. Narrow the ENUMs to the four statuses.
ALTER TABLE appointments
  MODIFY COLUMN status ENUM('PENDING','COMPLETED','CANCELLED','RESCHEDULED') NOT NULL DEFAULT 'PENDING';

ALTER TABLE appointment_status_log
  MODIFY COLUMN from_status ENUM('PENDING','COMPLETED','CANCELLED','RESCHEDULED') NULL COMMENT 'NULL on create',
  MODIFY COLUMN to_status   ENUM('PENDING','COMPLETED','CANCELLED','RESCHEDULED') NOT NULL;
