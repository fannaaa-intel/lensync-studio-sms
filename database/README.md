# LenSync database

Database name: `lensync_sms_db` (MariaDB 10.4 via XAMPP, also runs on MySQL 8).

| File | What it does |
|---|---|
| `schema.sql` | Creates the database and every table. Safe to run again (`IF NOT EXISTS`). |
| `seed.sql` | Starting price list: 7 packages, 7 add-ons. Safe to run again (`INSERT IGNORE`). |
| `migrations/001_v1.4_email_and_password_resets.sql` | Upgrades a pre-v1.4 database (adds `users.email`, `password_resets`). |
| `migrations/002_v1.5_remove_photographers.sql` | v1.5: drops `appointments.photographer_id` (foreign key and index first) and the `photographers` table. Run by hand after every PC has v1.5; the app works with or without it. Appointments are kept. |
| `migrations/003_v1.6_daily_limits.sql` | v1.6: adds `studio_profile.max_sessions_per_day` and the `day_limits` table. |
| `migrations/004_v1.7_four_statuses.sql` | v1.7: turns Confirmed and Checked-in appointments (and their status-log rows) into Pending, then narrows the three status ENUMs to Pending, Completed, Cancelled, Rescheduled. Nothing is deleted. The app does this itself at start-up. |
| `migrations/004_v1.7_package_cards.sql` | v1.7: adds `packages.enhanced_photos`, `raw_softcopy` and `photo` (poster photo). When `enhanced_photos` is first added, the untouched seed row "Self-Love / Solo" gets 1 printed copy and 10 enhanced photos. The app does this itself at start-up. |
| `migrations/004_v1.7_slip_terms.sql` | v1.7: adds `studio_profile.terms_text` (the slip's terms and conditions; NULL = the standard text). The app does this itself at start-up. |

The app embeds `schema.sql` and `seed.sql` (from this folder) and can run them itself:
**Database connection → Create tables**. No users or studio profile are seeded; the setup wizard creates those.

## New, empty database on another laptop

1. Install XAMPP and start **MySQL** in the XAMPP Control Panel.
2. Run the scripts, either in phpMyAdmin (**Import** `schema.sql`, then `seed.sql`) or:
   ```
   C:\xampp\mysql\bin\mysql.exe -u root -p < database\schema.sql
   C:\xampp\mysql\bin\mysql.exe -u root -p < database\seed.sql
   ```
   (Press Enter at the password prompt if root has no password, the XAMPP default.)
3. Open LenSync; the setup wizard creates the Owner account.

Or skip step 2: open LenSync and choose **Create tables** on the connection screen.

## Moving your existing data to another laptop

These scripts only build empty tables. Your real data (clients, appointments, users) lives in XAMPP's
data folder (`C:\xampp\mysql\data\lensync_sms_db`); don't copy that folder by hand. Make a backup instead:

**From the app (Owner):** Settings → Backup → **Back up now**, copy the `.sql` file to the new laptop,
then on the new laptop (after creating the tables and signing in): Settings → Backup → **Restore from a file…** (with no backup selected in the list).

**Or by command line:**
```
:: old laptop
C:\xampp\mysql\bin\mysqldump.exe -u root -p --single-transaction --databases lensync_sms_db > lensync_backup.sql

:: new laptop (XAMPP MySQL running)
C:\xampp\mysql\bin\mysql.exe -u root -p < lensync_backup.sql
```
Then run any files in `migrations/` that are newer than the old laptop's version (safe to run if unsure).
