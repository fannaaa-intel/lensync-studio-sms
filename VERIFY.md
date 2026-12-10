# VERIFY — LenSync pre-build check
30 Nov 2026 · Investigate-and-verify only. No code was written, nothing was installed, and PLAN.md and CLAUDE.md were not changed.
Sources: PLAN.md, CLAUDE.md, read-only system commands, and the public NuGet API (anonymous; only package IDs were sent).
No SQL was run against either local server. §4 is a review of the schema on paper.

> **Status (December 10, 2026):** this is the historical pre-build record. Every item below was answered in PLAN.md §14 (Decision log). In particular, v1.7 has four appointment statuses (Pending, Completed, Cancelled, Rescheduled; no Confirmed, Checked-in or No-show), one studio space, and a Dashboard instead of the Today, Calendar and Availability screens. Statuses and screens named below are as they were planned on November 30.

---

## 1. Plan consistency

### 1.1 Contradictions
| # | Where | Contradiction | Suggested resolution |
|---|---|---|---|
| C1 | CLAUDE.md naming vs §11 Kit | The rule says kit controls are `Ls*`, but §11 lists `TimelineControl`, `MonthGridControl`, `AvailabilityMonthControl`, `SlotChipBoard`. CLAUDE.md §14 also names `AvailabilityMonthControl`. | Either rename them to `LsTimeline`, `LsMonthGrid`, `LsAvailabilityMonth`, `LsSlotChipBoard`, or exempt "composite" controls from the rule. |
| C2 | §5 vs §11 Views | §5 has an **Availability** tab. §11 `Views/` has no `AvailabilityView`. | Add `AvailabilityView` to §11. |
| C3 | §5 vs §6.6/§7 | §5 says the report viewer offers "print / PDF / Excel". §6.6 and §7 add **Word**. | Pick one list. RDLC LocalReport can export all three. |
| C4 | §6.5A acceptance test 3 vs §6.4 rule | "Only 15-min gaps remain → **Filling up** for Birthday Treat (15 min)." Under the rule `existing.start < new.end + buffer AND existing.end + buffer > new.start` with a 5-min buffer, a raw 15-min gap fits **no** 15-min session: it needs 25 raw minutes (5 + 15 + 5). | Define "gap" as time *after* buffers, or change the test numbers. |
| C5 | §6.5A availability query vs its features | The query returns only `set_id, start_at, end_at`. The calendar also filters by **photographer**, and booked chips show the **ref code and client** on hover. | The query must also return `photographer_id, appointment_id, ref_code` and the client name. |
| C6 | §6.5A "Booked (hover…, staff only)" vs §4/§6 | Every user is Owner or Staff, and there are no client logins, so "staff only" restricts nothing. | Clarify the intent. It probably means "never included in *Copy free times* text". |
| C7 | §6.5A slot chips | "Default 5 min, shown as a 15-min grid" is unclear. A 9 AM–7 PM day at 5-min steps is 120 chips. | Pick one: chips every 5 min, or chips every 15 min with 5-min precision only in timeline mode. |
| C8 | §6.4 status diagram vs workflow text | Reschedule is drawn only from **Confirmed**. Cancel is drawn from Pending and Confirmed. There's no path for Pending → No-show, Checked-in → Cancel, or Pending → Reschedule. | Write a full transition table (from × to × role), and use it as the unit-test source. *Resolved (v1.7): Pending → Completed / Cancelled / Rescheduled, the rest final; see `design/diagrams/flow-status-lifecycle.md`.* |
| C9 | §6.3 seed vs §12 | Family/Barkada has pax **4–6**, but `pax_included` is a single number. | Add `pax_max` (or keep `pax_included=4` and use the "Additional pax" add-on). |
| C10 | §8.2 control prefixes include `dtp` vs §6.4/§14 | §14 removes free-typed date/time fields. | Allow `dtp` only for report date-range filters. Say so explicitly. |
| C11 | §6.1 vs §10 | Forced first-login password change and Owner-created staff are S5 ("staff management"), but login and `must_change_pw` arrive in S1. | Put the forced-change dialog in S1. It also applies after an Owner resets a password. |
| C12 | §8.1 rule 2 "its own Git repo" vs this machine | The project folder is **inside a Git repo rooted at `C:\Users\DELL`** (the home folder). There's no `.git` in the project, and no local `user.name`/`user.email` is set. | Run `git init` inside `lensync-studio-sms/` and set `git config --local` (the user does this or approves it; see Q-list). |

### 1.2 Gaps and missing details
| Area | Gap |
|---|---|
| §5 screens | Not listed: forced **Change password** dialog, **idle-lock** screen, **DB connection / Test connection** screen (it must work before login), **report viewer** and **slip preview**, **Restore confirm**. The Design Pack (§9) needs to cover all of them. |
| §6.1 | Is the lockout per account only, or per PC too? What does an Owner do when the only Owner account is locked? There's no recovery path for a lost Owner password. |
| §6.4 | **Editing** a saved appointment: which fields can change? A change to package/add-ons/date changes `end_at`, so it must go through `SchedulingService` and **exclude its own row** from the conflict check. |
| §6.4 | **Reschedule:** does the new row get a new `ref_code`? Does the old one's code stay valid on printed slips? |
| §6.4 | **Ref code `LS-YYMM-####`:** there's no counter table. `MAX()+1` races across PCs on a LAN. It also conflicts with the configurable `ref_prefix` (§6.7) when the prefix isn't "LS". |
| §6.4 | "In the past": is the boundary *now*, or *now rounded to the slot step*? This matters for walk-ins. |
| §6.4 | Lock scope: only the **studio-set row** is locked. A photographer-based conflict across two sets isn't covered. |
| §6.4 | The **pax rule** isn't enforced: is "Additional pax" required when `pax_count > pax_included`? |
| §6.5A | The "≥ 50% of open hours still bookable" metric is undefined. Is it free minutes ÷ open minutes, or fitting start slots ÷ all start slots? |
| §6.5A | Buffer at **opening/closing**: can a session end exactly at `closes_at`? |
| §6.5A | The **Morning / Afternoon / Evening** cut-off times aren't defined. |
| §6.5A | "Any set" + photographer: which set is auto-picked when several are free (lowest id, least busy)? |
| §6.6/§6.7 | **Audit log:** the list of audited actions isn't defined. Failed logins have no `user_id`, so `audit_log.user_id` must be NULLable. |
| §6.7 | **Backup on LAN clients:** `C:\xampp\mysql\bin` exists only on the server PC, so backup/restore from a client PC can't find `mysqldump.exe`. |
| §6.7 | "No backup in 7 days" needs `last_backup_at` stored somewhere. It isn't in `studio_profile`. |
| §6.7 | DPAPI scope (CurrentUser vs LocalMachine) isn't stated. CurrentUser breaks when another Windows user opens the app. |
| §6.7 | Business hours allow one open/close range per weekday, with **no lunch break**. Closed dates have no **recurring yearly** option. |
| §10 S1 | Who creates the schema on a fresh install? §11 says "run `schema.sql`" by hand, but the S1 demo says "Fresh install → setup". |
| §11 | Kit is missing the drawer and toast (`LsDrawer`, `LsToast`), which S1 needs. |
| Time | Each LAN PC uses its own clock for "now". Clock drift between PCs can pass the "past" and "no-show after start" checks wrongly. |
| Q1 | If Q1 = "no money", say whether `quoted_total`/`unit_price` stay in the schema and are hidden, or are dropped. |

---

## 2. This machine (read-only checks)

| Item | Result | Status |
|---|---|---|
| Windows | Windows 11 Pro 64-bit, 10.0.26200 | ✅ |
| Visual Studio 2022 | **Community 17.10.35013.160** (`C:\Program Files\Microsoft Visual Studio\2022\Community`). That's an older servicing release. | ✅ (⚠ old) |
| .NET desktop workload | `Workload.ManagedDesktop` installed. VB compiler (`vbc.exe`), VB WinForms / Class Library / Unit Test templates present. | ✅ |
| .NET Framework 4.8 | Targeting pack + 4.8 SDK installed. Runtime release 533320 (4.8.1). | ✅ |
| RDLC Report Designer extension | **Not installed.** No VSIX in user or machine extensions, and no `*ReportDesign*.dll`. | ❌ |
| XAMPP | `C:\xampp` present. `mysqld`/`mysql`/`mysqldump` **MariaDB 10.4.32** (matches §1.3). | ✅ |
| XAMPP `my.ini` | port 3306 · `sql_mode=NO_ZERO_IN_DATE,NO_ZERO_DATE,NO_ENGINE_SUBSTITUTION` (**not strict**) · `utf8mb4_general_ci` · server `max_allowed_packet=1M` | ⚠ |
| Port 3306 | **In use by `MySQL80` service** (Oracle MySQL **8.0.44**, Automatic, Running) on `:::3306` and `33060`. XAMPP MariaDB can't start on 3306. | ❌ clash |
| caching_sha2 plugin for XAMPP client | Not found in `C:\xampp\mysql\lib\plugin` | ⚠ (see R4) |
| Fonts | `bahnschrift.ttf` ✅ · `segmdl2.ttf` (Segoe MDL2 Assets) ✅ · Segoe UI ✅ (Segoe Fluent Icons also present) | ✅ |
| Git | 2.53.0.windows.1 at `E:\Download\Git\Git\cmd\git.exe` | ✅ |
| Disk | C: 20 GB free (84% used) · E: 367 GB free | ⚠ C: is tight |

---

## 3. NuGet packages (.NET Framework 4.8)

| Package | Latest stable | net48 support | Notes | Recommend |
|---|---|---|---|---|
| MySqlConnector | **3.0.0** (12 Nov 2026) | ✅ `net48` group | New major release, 18 days old. It pulls Microsoft.Extensions.* 10.0.x + Microsoft.Bcl.Memory, so expect binding redirects. | **2.6.2** (Aug 2026, net48 ✅) for stability, or 3.0.0 after reading its breaking changes |
| BCrypt.Net-Next | **4.2.0** (May 2026) | ✅ `net48` group | 4.2.1 is **unlisted** (pulled). Depends on System.Memory 4.6.3. | **4.2.0** |
| Microsoft.ReportingServices.ReportViewerControl.Winforms | **150.1652.0** (Jun 2024) | ✅ `lib/net40` (runs on 4.8) | Needs **Microsoft.SqlServer.Types ≥ 14.0** (latest listed 14.0.1016.290), which brings native x86/x64 DLLs | **150.1652.0** |
| MSTest.TestFramework / TestAdapter | **4.5.3** (11 Nov 2026) | ✅ `net462` group | v4 is built on Microsoft.Testing.Platform (MSBuild hooks). It's unverified with VS 17.10 and classic `packages.config` projects. | **3.11.1** (net462 ✅) unless VS is updated, or prove v4 in S1 |

---

## 4. Schema §12 on MariaDB 10.4 and MySQL 8

### 4.1 Works on both as written
`ENUM` · `DECIMAL(10,2)` · `DATETIME`/`TIME`/`DATE` · `INT UNSIGNED AUTO_INCREMENT` · composite PK `(appointment_id, addon_id)` · self-FK `rescheduled_from_id` · secondary indexes · InnoDB · utf8mb4 indexes on `VARCHAR(≤255)` (DYNAMIC row format is the default on both) · `CHECK` constraints (enforced on MariaDB ≥10.2.1 and MySQL ≥8.0.16) · `DATETIME DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP` · `SELECT … FOR UPDATE` · CTEs and window functions, if reports need them. Column names `role`, `action`, `status`, `name`, `weekday` aren't reserved on either engine.

### 4.2 Must specify or change
| # | Issue | Fix |
|---|---|---|
| S1 | **Collation:** MySQL 8 defaults to `utf8mb4_0900_ai_ci`, which **doesn't exist in MariaDB 10.4**. A dump taken on MySQL 8 won't restore on MariaDB. | Set `DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci` on the DB **and every table**. That collation exists on both. |
| S2 | **sql_mode differs:** XAMPP is non-strict and silently truncates. MySQL 8 is strict + `ONLY_FULL_GROUP_BY`. | `Db.vb` sets the session `sql_mode` on every connection to `STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY,NO_ZERO_IN_DATE,NO_ZERO_DATE,ERROR_FOR_DIVISION_BY_ZERO,NO_ENGINE_SUBSTITUTION`. Write report SQL to be GROUP BY-safe. |
| S3 | Many column types are unspecified (names, `notes`, `category`, `unit_label`, `color_hex`, `from_status`/`to_status`, `qty`, flags). | Data dictionary: `VARCHAR(n)` for names, `TEXT` for notes, `TINYINT(1)` flags, `CHAR(7)` color, status log uses the **same ENUM** + `from_status` NULL on create. |
| S4 | FK column types must match PK types **exactly** (`INT UNSIGNED`). | Apply this to every `*_id` FK, `created_by` and `changed_by`. |
| S5 | `TEXT`/`BLOB` literal defaults: MariaDB allows them, MySQL 8 only allows expression defaults. | No defaults on TEXT/BLOB columns. Avoid `DEFAULT (expr)` (only CURRENT_TIMESTAMP). |
| S6 | `logo BLOB` holds at most 64 KB, and XAMPP's server `max_allowed_packet=1M`. | `MEDIUMBLOB` + app-side limit (for example ≤ 512 KB, resized on upload). |
| S7 | `business_hours.weekday 1–7`: whether 1 is Monday or Sunday is undefined. MySQL `DAYOFWEEK()` uses 1=Sun, .NET `DayOfWeek` uses 0=Sun. | Fix the convention (suggest ISO 1=Mon…7=Sun) + `CHECK (weekday BETWEEN 1 AND 7)`. |
| S8 | Missing integrity checks. | `CHECK (end_at > start_at)`, `CHECK (profile_id = 1)`, `CHECK (qty >= 1)`, `CHECK (duration_min > 0)`, `CHECK (opens_at < closes_at OR is_closed = 1)`. All are deterministic, so both engines accept them. |
| S9 | Photographer conflict query has no index. | `IDX (photographer_id, start_at)`. |
| S10 | No ref-code counter. | `ref_counters(yymm CHAR(4) PK, last_no INT UNSIGNED)`, updated with `FOR UPDATE` inside the booking transaction. |
| S11 | `audit_log.user_id` FK must allow NULL (failed or unknown logins). Settings need `last_backup_at`. | Make it nullable. Add a column or a key/value `app_settings` table. |
| S12 | App user creation: `GRANT … IDENTIFIED BY` was removed in MySQL 8. | Separate `CREATE USER 'lensync_app'@'%' IDENTIFIED BY …;` + `GRANT SELECT,INSERT,UPDATE,DELETE ON lensync_db.* …` (works on both). |
| S13 | Use `DATETIME` without fractional seconds for `start_at`/`end_at`, never `TIMESTAMP` (MariaDB 10.4's `explicit_defaults_for_timestamp=OFF` auto-updates the first TIMESTAMP column). | Use `DATETIME` everywhere (already the plan's intent). |

**Not executed.** Running `schema.sql` on both servers would change them. After GO, I can test on a throwaway DB on each engine if you approve.

---

## 5. Risks and blockers

| # | Risk / blocker | Severity | Proposed fix |
|---|---|---|---|
| R1 | **Port 3306 is taken by MySQL80**, so XAMPP MariaDB won't start. | **Blocker** | Keep MySQL80 on 3306 as the MySQL 8 test target, and run XAMPP MariaDB on **3307** (edit `my.ini` `[client]` + `[mysqld]`). Both engines are then live for compatibility tests. Alternative: set MySQL80 to Manual while you develop. |
| R2 | **RDLC Report Designer not installed.** It's needed by S4 (slip) and S5. | **Blocker (S4)** | Install the "Microsoft RDLC Report Designer" VSIX in S1 (a download; needs your OK). |
| R3 | **Project sits inside the home-folder Git repo** (`C:\Users\DELL`). A commit could sweep in personal files, which breaks §8.1. | **High** | `git init` inside the project, add a `.gitignore`, set a `--local` identity. Optionally remove the stray home-level repo (your call). |
| R4 | XAMPP's `mysql.exe`/`mysqldump.exe` (MariaDB 10.4 client) likely **can't log in to MySQL 8** users that use `caching_sha2_password`. Backup and restore would then fail on MySQL 8. MySqlConnector also needs `AllowPublicKeyRetrieval=True` or TLS for that plugin. | Medium | BackupService uses the dump tool that matches the server engine (path configurable). Document it. Use TLS, or create `lensync_app` with `mysql_native_password` on MySQL 8.0 only. Add a connection-string option. |
| R5 | **MySQL 8.0 reached end of life in Apr 2026.** **MariaDB 10.4 reached end of life in Jun 2024** (XAMPP still ships it). | Medium | Keep the targets as planned, but also test **MySQL 8.4 LTS** if the panel asks. 8.4 disables `mysql_native_password` by default, so R4's TLS route is the safer one. |
| R6 | XAMPP `sql_mode` is non-strict, so bugs that MariaDB hides break on MySQL 8. | Medium | Session `sql_mode` (S2). Run the test suite on both engines. |
| R7 | Dumps and collation not portable between engines. | Medium | S1 (`utf8mb4_unicode_ci` everywhere) + `mysqldump --skip-column-statistics` when dumping MySQL 8. |
| R8 | MSTest 4.x / MySqlConnector 3.0 are fresh major releases on an old VS (17.10). | Low–Med | Pin MSTest 3.11.1 + MySqlConnector 2.6.2, or update VS to the current 17.x first (download; needs OK). |
| R9 | ReportViewer pulls `Microsoft.SqlServer.Types` (native DLLs). The installer can miss them. | Low | Include the x86/x64 `SqlServerTypes` folders in the installer (S6). Build AnyCPU with *Prefer 32-bit* off. |
| R10 | VB WinForms designer + **SDK-style** net48 projects is still rough. | Low | Use classic (non-SDK) `.vbproj` + `packages.config` for App and Core, unless you prefer SDK-style. |
| R11 | Ref-code race and photographer cross-set race on a LAN. | Medium | S10 counter row + lock **both** the studio-set and photographer rows in fixed order (set → photographer) to avoid deadlocks. |
| R12 | PC clock drift on a LAN. | Low | `Clock` takes an offset from the DB server's `NOW()` at login and every 30 min. |
| R13 | Backup from a client PC: no `mysqldump.exe` there. | Medium | Backup and restore are allowed only on the server PC, or ship the dump tool with the installer. |
| R14 | C: has 20 GB free. VS update, RDLC VSIX and NuGet cache add up. | Low | Put the NuGet global packages folder and backups on E: if needed. |
| R15 | DPAPI CurrentUser breaks on shared Windows accounts. | Low | Use `DataProtectionScope.LocalMachine` + entropy. |

---

## 6. §8.2 "Other commission" column
Pending. No path has been given. When you send it, I'll read that folder **only** to fill this column, and I'll copy nothing from it.

---

## 7. Questions for me
1. **Q1–Q7 (PLAN §2):** have any been answered by the client yet? Q1 (money) and Q7 (defense date) change the schema and the sprint plan.
2. **Port clash (R1):** move XAMPP MariaDB to 3307, stop MySQL80 while developing, or something else?
3. **Git (R3/C12):** may I `git init` inside `lensync-studio-sms/`? What local `user.name`/`user.email` did you agree with the client? Should anything be done about the home-folder repo at `C:\Users\DELL`?
4. **Installs (R2/R8):** may I install the RDLC Report Designer VSIX? Should VS 17.10 be updated? Both are downloads.
5. **Package versions:** stable pins (MySqlConnector 2.6.2, MSTest 3.11.1, BCrypt 4.2.0, ReportViewer 150.1652.0) or latest (MySqlConnector 3.0.0, MSTest 4.5.3)?
6. **Project format:** classic `.vbproj` + `packages.config`, or SDK-style?
7. **MySQL target:** is "MySQL 8" 8.0 (end of life) or 8.4 LTS?
8. **Kit naming (C1):** rename the four custom controls to `Ls*`, or exempt them?
9. **Slot grid (C7):** 5-min chips, or 15-min chips?
10. **Availability metric:** how should "≥ 50% bookable" be measured (free minutes or fitting slots)? Where do Morning/Afternoon/Evening start and end?
11. **Buffer:** does it apply against opening/closing time? Is the test-3 "15-min gap" measured before or after buffers (C4)?
12. **Status transitions (C8):** can Pending be rescheduled or marked No-show? Can Checked-in be cancelled? Does a rescheduled appointment get a new ref code? *(Answered: v1.7 four statuses; a reschedule gets a new code.)*
13. **Editing:** after booking, which fields can staff edit? Is changing date/time always a reschedule?
14. **Pax:** is the "Additional pax" add-on forced when pax exceeds what the package includes? Family 4–6: store a max?
15. **Business hours:** is a lunch break needed? Are recurring yearly holidays needed?
16. **Backup:** server PC only, or from any PC?
17. **Schema setup:** does the app create the DB on first run (needs root once), or is `schema.sql` always run by hand?
18. **Owner recovery:** what happens if the only Owner forgets their password or gets locked out?
19. **Design Pack (§9):** where should the HTML prototype live? Inside this repo (for example `/design`) or separately?
20. **Schema test:** after GO, may I create throwaway databases on MySQL80 and XAMPP MariaDB to run the schema for real?
