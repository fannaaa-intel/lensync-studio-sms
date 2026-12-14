-- =====================================================================================
-- LenSync · schema.sql · Sprint 1 · PLAN.md §12 (v1.2)
-- VERSION 2026-12-10 (v1.7, includes migrations 001-006). Which file to import: see database/README.md
-- Runs on MariaDB 10.4 (XAMPP) and MySQL 8. Safe to run again: every table uses IF NOT EXISTS.
--
-- By hand (phpMyAdmin → Import, or the mysql client):   mysql -u root -p < schema.sql
-- From the app: Database connection → "Create tables" runs the part after the @@TABLES marker
-- against the database named in lensync.config.
--
-- v1.2: one studio space (no Set A / Set B table or column), and no "No-show" status.
-- v1.4: users.email and password_resets (emailed reset codes). An older database gets them automatically
-- (SchemaRepository.Upgrade), or run by hand:  ALTER TABLE users ADD COLUMN email VARCHAR(120) NULL AFTER full_name;
-- v1.5: no photographers (the studio has none): no photographers table, no appointments.photographer_id.
-- An older database keeps them, unused, until migrations/2026-12-09/002_v1.5_remove_photographers.sql is run.
-- v1.6: daily session limits: studio_profile.max_sessions_per_day and day_limits. An older database gets them
-- automatically (SchemaRepository.Upgrade), or run migrations/2026-12-10/003_v1.6_daily_limits.sql.
-- v1.7: four statuses (Pending, Completed, Cancelled, Rescheduled), package poster columns and
-- studio_profile.terms_text (slip terms). An older database gets them automatically, or run the
-- migrations/2026-12-10/ scripts 004 to 006.
-- Collation utf8mb4_unicode_ci everywhere (exists on both engines; VERIFY S1).
-- =====================================================================================

CREATE DATABASE IF NOT EXISTS lensync_sms_db CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE lensync_sms_db;

-- @@TABLES

CREATE TABLE IF NOT EXISTS studio_profile (
  profile_id      TINYINT UNSIGNED  NOT NULL DEFAULT 1,
  studio_name     VARCHAR(120)      NOT NULL,
  address         VARCHAR(200)      NULL,
  contact_no      VARCHAR(20)       NULL,
  email           VARCHAR(120)      NULL,
  logo            MEDIUMBLOB        NULL,
  ref_prefix      VARCHAR(4)        NOT NULL DEFAULT 'LS',
  slot_step_min   TINYINT UNSIGNED  NOT NULL DEFAULT 5,
  buffer_min      TINYINT UNSIGNED  NOT NULL DEFAULT 5,
  idle_lock_min   SMALLINT UNSIGNED NOT NULL DEFAULT 15,
  max_sessions_per_day TINYINT UNSIGNED NULL COMMENT 'v1.6: most sessions a day, NULL = no limit',
  terms_text      TEXT              NULL COMMENT 'v1.7: slip terms and conditions, NULL = the standard text',
  last_backup_at  DATETIME          NULL,
  updated_at      DATETIME          NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (profile_id),
  CONSTRAINT ck_profile_single CHECK (profile_id = 1),
  CONSTRAINT ck_profile_step   CHECK (slot_step_min BETWEEN 1 AND 60)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS business_hours (
  weekday    TINYINT UNSIGNED NOT NULL COMMENT 'ISO: 1 = Monday ... 7 = Sunday',
  opens_at   TIME             NULL,
  closes_at  TIME             NULL,
  is_closed  TINYINT(1)       NOT NULL DEFAULT 0,
  PRIMARY KEY (weekday),
  CONSTRAINT ck_hours_weekday CHECK (weekday BETWEEN 1 AND 7),
  CONSTRAINT ck_hours_range   CHECK (is_closed = 1 OR (opens_at IS NOT NULL AND closes_at IS NOT NULL AND opens_at < closes_at))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS closed_dates (
  closed_date DATE         NOT NULL,
  reason      VARCHAR(120) NULL,
  PRIMARY KEY (closed_date)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- v1.6: the most sessions the studio takes on one date; overrides studio_profile.max_sessions_per_day.
CREATE TABLE IF NOT EXISTS day_limits (
  limit_date    DATE             NOT NULL,
  max_sessions  TINYINT UNSIGNED NOT NULL,
  note          VARCHAR(120)     NULL,
  PRIMARY KEY (limit_date),
  CONSTRAINT ck_day_limits_max CHECK (max_sessions BETWEEN 1 AND 50)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS users (
  user_id          INT UNSIGNED     NOT NULL AUTO_INCREMENT,
  full_name        VARCHAR(120)     NOT NULL,
  email            VARCHAR(120)     NULL COMMENT 'v1.4: where password reset codes go',
  username         VARCHAR(40)      NOT NULL,
  password_hash    CHAR(60)         NOT NULL,
  role             ENUM('OWNER','STAFF') NOT NULL DEFAULT 'STAFF',
  is_active        TINYINT(1)       NOT NULL DEFAULT 1,
  must_change_pw   TINYINT(1)       NOT NULL DEFAULT 0,
  failed_attempts  TINYINT UNSIGNED NOT NULL DEFAULT 0,
  locked_until     DATETIME         NULL,
  last_login_at    DATETIME         NULL,
  created_at       DATETIME         NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at       DATETIME         NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (user_id),
  UNIQUE KEY uq_users_username (username)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS clients (
  client_id      INT UNSIGNED NOT NULL AUTO_INCREMENT,
  full_name      VARCHAR(120) NOT NULL,
  mobile_no      CHAR(11)     NOT NULL COMMENT 'Normalized 09XXXXXXXXX',
  email          VARCHAR(120) NULL,
  social_handle  VARCHAR(120) NULL COMMENT 'Facebook / Messenger name',
  notes          TEXT         NULL,
  is_archived    TINYINT(1)   NOT NULL DEFAULT 0,
  created_by     INT UNSIGNED NOT NULL,
  created_at     DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at     DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (client_id),
  KEY ix_clients_mobile (mobile_no),
  KEY ix_clients_name (full_name),
  CONSTRAINT fk_clients_created_by FOREIGN KEY (created_by) REFERENCES users (user_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS packages (
  package_id          INT UNSIGNED      NOT NULL AUTO_INCREMENT,
  name                VARCHAR(80)       NOT NULL,
  category            VARCHAR(20)       NOT NULL COMMENT 'Solo, Group, Family, Kids, Promo, Event',
  base_price          DECIMAL(10,2)     NOT NULL DEFAULT 0.00,
  duration_min        SMALLINT UNSIGNED NOT NULL,
  pax_included        TINYINT UNSIGNED  NOT NULL DEFAULT 1,
  pax_max             TINYINT UNSIGNED  NULL COMMENT 'NULL = same as pax_included',
  backdrops_included  TINYINT UNSIGNED  NOT NULL DEFAULT 0,
  prints_included     TINYINT UNSIGNED  NOT NULL DEFAULT 0,
  enhanced_photos     TINYINT UNSIGNED  NOT NULL DEFAULT 0 COMMENT 'v1.7: edited photos included',
  raw_softcopy        TINYINT(1)        NOT NULL DEFAULT 1 COMMENT 'v1.7: 1 = soft copy of all raw photos',
  description         TEXT              NULL,
  photo               MEDIUMBLOB        NULL COMMENT 'v1.7: poster photo, JPEG or PNG, at most 1200 px and 1 MB',
  is_active           TINYINT(1)        NOT NULL DEFAULT 1,
  PRIMARY KEY (package_id),
  UNIQUE KEY uq_packages_name (name),
  CONSTRAINT ck_packages_duration CHECK (duration_min > 0),
  CONSTRAINT ck_packages_price    CHECK (base_price >= 0),
  CONSTRAINT ck_packages_pax      CHECK (pax_max IS NULL OR pax_max >= pax_included)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS addons (
  addon_id    INT UNSIGNED      NOT NULL AUTO_INCREMENT,
  name        VARCHAR(80)       NOT NULL,
  unit_label  VARCHAR(20)       NOT NULL DEFAULT 'each',
  price       DECIMAL(10,2)     NOT NULL DEFAULT 0.00,
  extra_min   SMALLINT UNSIGNED NOT NULL DEFAULT 0,
  is_active   TINYINT(1)        NOT NULL DEFAULT 1,
  PRIMARY KEY (addon_id),
  UNIQUE KEY uq_addons_name (name),
  CONSTRAINT ck_addons_price CHECK (price >= 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS appointments (
  appointment_id       INT UNSIGNED     NOT NULL AUTO_INCREMENT,
  ref_code             VARCHAR(16)      NOT NULL COMMENT 'e.g. LS-2612-0042',
  client_id            INT UNSIGNED     NOT NULL,
  package_id           INT UNSIGNED     NOT NULL,
  pax_count            TINYINT UNSIGNED NOT NULL DEFAULT 1,
  start_at             DATETIME         NOT NULL,
  end_at               DATETIME         NOT NULL,
  status               ENUM('PENDING','COMPLETED','CANCELLED','RESCHEDULED') NOT NULL DEFAULT 'PENDING',
  quoted_total         DECIMAL(10,2)    NOT NULL DEFAULT 0.00 COMMENT 'Snapshot at booking; quoted, not collected',
  notes                TEXT             NULL,
  cancel_reason        VARCHAR(200)     NULL,
  rescheduled_from_id  INT UNSIGNED     NULL,
  created_by           INT UNSIGNED     NOT NULL,
  created_at           DATETIME         NOT NULL DEFAULT CURRENT_TIMESTAMP,
  updated_at           DATETIME         NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
  PRIMARY KEY (appointment_id),
  UNIQUE KEY uq_appointments_ref (ref_code),
  KEY ix_appointments_start (start_at),
  KEY ix_appointments_status_start (status, start_at),
  KEY ix_appointments_client (client_id),
  KEY ix_appointments_rescheduled_from (rescheduled_from_id),
  CONSTRAINT fk_appointments_client       FOREIGN KEY (client_id)           REFERENCES clients (client_id),
  CONSTRAINT fk_appointments_package      FOREIGN KEY (package_id)          REFERENCES packages (package_id),
  CONSTRAINT fk_appointments_rescheduled  FOREIGN KEY (rescheduled_from_id) REFERENCES appointments (appointment_id),
  CONSTRAINT fk_appointments_created_by   FOREIGN KEY (created_by)          REFERENCES users (user_id),
  CONSTRAINT ck_appointments_range CHECK (end_at > start_at),
  CONSTRAINT ck_appointments_pax   CHECK (pax_count >= 1)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS appointment_addons (
  appointment_id INT UNSIGNED      NOT NULL,
  addon_id       INT UNSIGNED      NOT NULL,
  qty            TINYINT UNSIGNED  NOT NULL DEFAULT 1,
  unit_price     DECIMAL(10,2)     NOT NULL COMMENT 'Snapshot',
  extra_min      SMALLINT UNSIGNED NOT NULL DEFAULT 0 COMMENT 'Snapshot, per unit',
  PRIMARY KEY (appointment_id, addon_id),
  KEY ix_appointment_addons_addon (addon_id),
  CONSTRAINT fk_appt_addons_appointment FOREIGN KEY (appointment_id) REFERENCES appointments (appointment_id),
  CONSTRAINT fk_appt_addons_addon       FOREIGN KEY (addon_id)       REFERENCES addons (addon_id),
  CONSTRAINT ck_appt_addons_qty CHECK (qty >= 1)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS appointment_status_log (
  log_id          INT UNSIGNED NOT NULL AUTO_INCREMENT,
  appointment_id  INT UNSIGNED NOT NULL,
  from_status     ENUM('PENDING','COMPLETED','CANCELLED','RESCHEDULED') NULL COMMENT 'NULL on create',
  to_status       ENUM('PENDING','COMPLETED','CANCELLED','RESCHEDULED') NOT NULL,
  remark          VARCHAR(200) NULL,
  changed_by      INT UNSIGNED NOT NULL,
  changed_at      DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (log_id),
  KEY ix_status_log_appointment (appointment_id, changed_at),
  CONSTRAINT fk_status_log_appointment FOREIGN KEY (appointment_id) REFERENCES appointments (appointment_id),
  CONSTRAINT fk_status_log_user        FOREIGN KEY (changed_by)     REFERENCES users (user_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS audit_log (
  audit_id    INT UNSIGNED NOT NULL AUTO_INCREMENT,
  user_id     INT UNSIGNED NULL COMMENT 'NULL for failed or unknown logins',
  action      VARCHAR(40)  NOT NULL,
  entity      VARCHAR(40)  NOT NULL,
  entity_id   INT UNSIGNED NULL,
  details     TEXT         NULL COMMENT 'Never contains passwords',
  created_at  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (audit_id),
  KEY ix_audit_created (created_at),
  KEY ix_audit_user (user_id, created_at),
  CONSTRAINT fk_audit_user FOREIGN KEY (user_id) REFERENCES users (user_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS ref_counters (
  yymm     CHAR(4)      NOT NULL COMMENT 'e.g. 2612',
  last_no  INT UNSIGNED NOT NULL DEFAULT 0,
  PRIMARY KEY (yymm)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- v1.4: one-time codes for "Forgot password?" (emailed). Only a BCrypt hash of each code is kept.
CREATE TABLE IF NOT EXISTS password_resets (
  code_id    INT UNSIGNED     NOT NULL AUTO_INCREMENT,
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

-- -------------------------------------------------------------------------------------
-- Optional, run once as root on the server PC (not run by the app). Use your own password.
--   CREATE USER 'lensync_app'@'%' IDENTIFIED BY 'choose-a-strong-password';
--   GRANT SELECT, INSERT, UPDATE, DELETE ON lensync_sms_db.* TO 'lensync_app'@'%';
-- -------------------------------------------------------------------------------------
