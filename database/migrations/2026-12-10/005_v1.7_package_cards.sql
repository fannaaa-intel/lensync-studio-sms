-- =====================================================================================
-- LenSync · migration 005 · v1.6 → v1.7 (phase 5: packages as marketing cards)
-- Adds what a package poster shows:
--   packages.enhanced_photos  TINYINT UNSIGNED, default 0   (edited photos included)
--   packages.raw_softcopy     TINYINT(1), default 1         (soft copy of all raw photos)
--   packages.photo            MEDIUMBLOB, NULL              (poster photo, at most 1200 px and 1 MB)
-- When enhanced_photos is first added, the seeded "Self-Love / Solo" package gets 1 printed copy and
-- 10 enhanced photos, but only if the row still has its original seed values (Owner edits are kept).
-- Nothing is deleted. The app also does this by itself (SchemaRepository.Upgrade) the first time it
-- connects to an older database. Safe to run again: each column is added only if missing.
-- Runs on MariaDB 10.4 (XAMPP) and MySQL 8.
--   C:\xampp\mysql\bin\mysql.exe -u root -p < database\migrations\2026-12-10\005_v1.7_package_cards.sql
-- =====================================================================================

USE lensync_sms_db;

-- packages.enhanced_photos (+ the one-time Self-Love update)
SET @has_col := (SELECT COUNT(*) FROM information_schema.COLUMNS
                 WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'packages' AND COLUMN_NAME = 'enhanced_photos');
SET @sql := IF(@has_col = 0,
               'ALTER TABLE packages ADD COLUMN enhanced_photos TINYINT UNSIGNED NOT NULL DEFAULT 0 COMMENT ''v1.7: edited photos included'' AFTER prints_included',
               'SELECT ''packages.enhanced_photos already exists''');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

SET @sql := IF(@has_col = 0,
               'UPDATE packages SET enhanced_photos = 10, prints_included = 1 WHERE name = ''Self-Love / Solo'' AND base_price = 300.00 AND duration_min = 15 AND pax_included = 1 AND prints_included = 0 AND enhanced_photos = 0',
               'SELECT ''Self-Love / Solo left as it is''');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- packages.raw_softcopy
SET @has_col := (SELECT COUNT(*) FROM information_schema.COLUMNS
                 WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'packages' AND COLUMN_NAME = 'raw_softcopy');
SET @sql := IF(@has_col = 0,
               'ALTER TABLE packages ADD COLUMN raw_softcopy TINYINT(1) NOT NULL DEFAULT 1 COMMENT ''v1.7: 1 = soft copy of all raw photos'' AFTER enhanced_photos',
               'SELECT ''packages.raw_softcopy already exists''');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;

-- packages.photo
SET @has_col := (SELECT COUNT(*) FROM information_schema.COLUMNS
                 WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'packages' AND COLUMN_NAME = 'photo');
SET @sql := IF(@has_col = 0,
               'ALTER TABLE packages ADD COLUMN photo MEDIUMBLOB NULL COMMENT ''v1.7: poster photo, JPEG or PNG, at most 1200 px and 1 MB'' AFTER description',
               'SELECT ''packages.photo already exists''');
PREPARE stmt FROM @sql;
EXECUTE stmt;
DEALLOCATE PREPARE stmt;
