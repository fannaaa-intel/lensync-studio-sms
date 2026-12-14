# LenSync (studio SMS) database files

Database name: `lensync_sms_db` (MariaDB 10.4 via XAMPP, also runs on MySQL 8).

## Latest: December 10, 2026, 8:53 PM (v1.7, migration 006)

| Newest first | Date and time | File |
|---|---|---|
| **006 (LATEST)** | **Dec 10, 2026, 8:53 PM** | `migrations/2026-12-10/006_v1.7_slip_terms.sql` |
| 005 | Dec 10, 2026, 8:53 PM | `migrations/2026-12-10/005_v1.7_package_cards.sql` |
| 004 | Dec 10, 2026, 8:53 PM | `migrations/2026-12-10/004_v1.7_four_statuses.sql` |
| 003 | Dec 10, 2026, 2:50 PM | `migrations/2026-12-10/003_v1.6_daily_limits.sql` |
| 002 | Dec 9, 2026, 2:42 PM | `migrations/2026-12-09/002_v1.5_remove_photographers.sql` |
| 001 | Dec 8, 2026, 5:55 PM | `migrations/2026-12-08/001_v1.4_email_and_password_resets.sql` |
| Full install | Dec 10, 2026, 8:53 PM (includes 001-006) | `full_install/2026-12-10/` |

The newest date folder is always the latest; on the same date, the highest number is the latest.

```
database/
├─ full_install/
│  └─ 2026-12-10/           for a NEW laptop: the whole database, includes migrations 001-006
│     ├─ schema.sql         import 1st (every table)
│     └─ seed.sql           import 2nd (starting price list: 7 packages, 7 add-ons)
└─ migrations/              for a laptop that ALREADY has lensync_sms_db
   ├─ 2026-12-08/
   │  └─ 001_v1.4_email_and_password_resets.sql
   ├─ 2026-12-09/
   │  └─ 002_v1.5_remove_photographers.sql
   └─ 2026-12-10/
      ├─ 003_v1.6_daily_limits.sql
      ├─ 004_v1.7_four_statuses.sql
      ├─ 005_v1.7_package_cards.sql     (was 004_v1.7_package_cards.sql)
      └─ 006_v1.7_slip_terms.sql        (was 004_v1.7_slip_terms.sql)
```

## Which files do I import?

| This laptop has | Import |
|---|---|
| No `lensync_sms_db` yet | Newest `full_install` folder: `schema.sql`, then `seed.sql`. **No migrations.** Or skip this: open LenSync and choose **Create tables** on the connection screen. |
| An older `lensync_sms_db` | The `migrations` files it doesn't have yet, in number order. Back up first. |

All of these files are safe to run again, and none deletes clients or appointments. `002` removes the unused photographers list,
so update LenSync to v1.5 or newer on every PC before you run it. LenSync applies the others by itself when it starts.

`schema.sql` does **not** upgrade an older database: it skips tables that already exist. Use the migrations for that.

## How to import

**phpMyAdmin:** start MySQL in XAMPP, open phpMyAdmin, click **Import**, choose the file, click **Import**. One file at a
time, in order.

**Command line** (PowerShell, from the project folder; change the path for other files):

```
C:\xampp\mysql\bin\mysql.exe -u root --default-character-set=utf8mb4 -e "source database/full_install/2026-12-10/schema.sql"
C:\xampp\mysql\bin\mysql.exe -u root --default-character-set=utf8mb4 -e "source database/full_install/2026-12-10/seed.sql"
```

Then open LenSync: on a new database the setup wizard creates the Owner account and the studio profile.

## Which migrations does this laptop have?

In phpMyAdmin, click **SQL** and run this. 1 = already there, 0 = missing.

```sql
SELECT
 (SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = 'lensync_sms_db'
   AND table_name = 'users' AND column_name = 'email')                         AS migration_001,
 (SELECT COUNT(*) = 0 FROM information_schema.tables WHERE table_schema = 'lensync_sms_db'
   AND table_name = 'photographers')                                           AS migration_002,
 (SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = 'lensync_sms_db'
   AND table_name = 'day_limits')                                              AS migration_003,
 (SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = 'lensync_sms_db'
   AND table_name = 'appointments' AND column_name = 'status'
   AND column_type NOT LIKE '%CONFIRMED%')                                     AS migration_004,
 (SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = 'lensync_sms_db'
   AND table_name = 'packages' AND column_name = 'photo')                      AS migration_005,
 (SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = 'lensync_sms_db'
   AND table_name = 'studio_profile' AND column_name = 'terms_text')           AS migration_006;
```

## Moving your real data to another laptop

The files here build empty tables; they don't hold your clients, appointments or users. Don't copy XAMPP's `data` folder by
hand either. Make a backup instead:

**From the app (Owner):** Settings → Backup → **Back up now**, and copy the `.sql` file to the new laptop. There, create the
tables, sign in, then Settings → Backup → **Restore from a file…** (with no backup selected in the list).

**Or in phpMyAdmin:** click `lensync_sms_db`, **Export**. On the new laptop create an empty `lensync_sms_db`, click it, then
**Import** that file. Afterwards import any migrations that are newer than the old laptop's version.

Keep backups private: they contain client details. Always click **Stop** for MySQL in XAMPP before shutting down the laptop; a
sudden power-off is what usually corrupts the database.

## When the database changes (for developers)

1. Add `migrations/<today, yyyy-mm-dd>/NNN_description.sql`. The number keeps counting up across folders. Add its date and time to the Latest table.
2. Make the same change in `schema.sql` / `seed.sql` and in `SqlScripts.UpgradeColumns`, and rename the `full_install` folder to
   the same date. Keep only **one** `full_install` folder; older versions are in git.
3. The app embeds those two files: update their paths in `src/LenSync.Core/LenSync.Core.vbproj`.
4. Update this file: the latest version, the folder list and the check above.
