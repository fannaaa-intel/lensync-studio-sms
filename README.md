# LenSync

Appointment scheduling for a photography studio's front desk. VB.NET WinForms on .NET Framework 4.8, with MariaDB (XAMPP) or MySQL 8.

**Status:** Sprint 5, Reports & admin (PLAN.md §10). Working now:
- database setup, first-run setup, and a sign-in screen that matches the studio's LenSync billing app
- **Today**: KPI cards, the day's timeline with a "now" line, Needs confirmation with a ready-to-paste message
- **Availability**: pick a day → pick a time for a package; copy free times; next available day; book this time
- **Calendar**: month view with sessions and busy level per day, week view on the same timeline
- **Appointments**: book with the availability calendar (only free times are offered), edit, confirm → check in → complete, cancel with a reason, reschedule (new linked booking with its own `LS-YYMM-####` code), A5 appointment slip (print or PDF). Overlaps are refused again inside the save, so two PCs can't book the same time.
- **Clients**: live search, add and edit, duplicate-mobile warning, archive and restore (Owner), appointment history
- **Services**: packages and add-ons (Owner edits, Staff view)
- **Reports**: Daily Schedule, Appointment Summary, Service Demand, Cancellations, Client Directory & History, Activity Log (Owner); print, PDF, Excel, Word
- **Settings**: studio profile and logo, business hours, closed dates, Staff accounts (Owner), Backup and restore (Owner), My account
- idle lock (and `Ctrl+L`), backup reminder after 7 days

Shortcuts: `Ctrl+N` new appointment, `Ctrl+F` search, `F5` refresh, `Ctrl+L` lock, `Esc` close the drawer.

---

## 1. What you need

| Item | Notes |
|---|---|
| Windows 10 or 11, 64-bit | The Segoe UI and Segoe MDL2 Assets fonts are built in. |
| Visual Studio 2022 with **.NET desktop development** | Includes the .NET Framework 4.8 targeting pack. |
| XAMPP | Only its **MySQL** (MariaDB 10.4) module is used. Apache isn't needed. |

NuGet restores the packages (MySqlConnector 2.6.2, BCrypt.Net-Next 4.2.0, ReportViewer WinForms 150.1652.0, MSTest 3.11.1) on the first build.

Backup and restore use XAMPP's `mysqldump.exe` and `mysql.exe` (`C:\xampp\mysql\bin`), so run them on the PC that hosts XAMPP.

## 2. Start the database (XAMPP)

1. Open the **XAMPP Control Panel** and press **Start** next to **MySQL**.
2. If MySQL won't start because **port 3306 is in use** (on this PC, the `MySQL80` Windows service already uses it), do one of these:
   - Stop MySQL80 while you work: `services.msc` → *MySQL80* → Stop (and set it to Manual), **or**
   - Run XAMPP's MariaDB on **3307**: XAMPP → MySQL → *Config* → `my.ini`. Change `port=3306` to `port=3307` in both the `[client]` and `[mysqld]` sections, start MySQL again, and enter port 3307 in LenSync's connection screen.

## 3. Create the tables

Pick **one** of these:

- **From LenSync (easiest).** On first run, the *Database connection* screen tests the server. If `lensync_sms_db` is missing or empty, press **Create tables**. This runs the scripts below. It needs a user that may create databases (XAMPP's `root` with no password).
- **By hand.** Open phpMyAdmin (`http://localhost/phpmyadmin`, which needs Apache running) → *Import*, then import in this order:
  1. `database/schema.sql`
  2. `database/seed.sql` (the starting price list: 7 packages, 7 add-ons)

  Or with the command line: `C:\xampp\mysql\bin\mysql.exe -u root < database\schema.sql`, then the same for `seed.sql`.

  Upgrading an older database or moving data to another laptop: see [`database/README.md`](database/README.md).

Both scripts are safe to run again: they never drop or overwrite data.

**Optional, recommended for LAN use:** create a separate app user instead of using `root`. The statements are at the bottom of `schema.sql`.

## 4. Build and run

```powershell
# from the repo folder
& "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" LenSync.sln /restore /p:Configuration=Debug
.\src\LenSync.App\bin\Debug\LenSync.exe
```

Or open `LenSync.sln` in Visual Studio, set **LenSync.App** as the startup project and press F5.

## 5. First run

Every main window opens full window (maximized).

1. **Database connection.** Enter the server (`localhost`), port (`3306`, or `3307` if you moved it), database (`lensync_sms_db`), user (`root`) and password (blank on XAMPP). Press **Test connection**.
   - *Doesn't exist yet / empty* → **Create tables**.
   - *Ready* → **Save and continue**. The settings go to `%ProgramData%\LenSync\lensync.config`. The password is encrypted with Windows DPAPI for this PC.
2. **First-run setup** (only while there is no Owner): studio profile → business hours → Owner account → done. You're signed in as the Owner straight away.
3. **Sign in** on later runs. Five wrong passwords lock the account for five minutes. Accounts flagged *must change password* are asked for a new one right after signing in.
4. **Shell.** The sidebar on the left has the modules (**Collapse menu** at its foot shrinks it to icons). Your name at the foot of the sidebar opens *My account* (change password, lock screen, sign out). Shortcuts: `Ctrl+1`…`Ctrl+8` switch modules, `Ctrl+N` new appointment, `Ctrl+F` search, `F5` refreshes, `Ctrl+L` locks, `Esc` closes the drawer.

To point a PC at another server later, use **Connection settings** on the sign-in screen.

## 6. Tests

```powershell
& "C:\Program Files\Microsoft Visual Studio\2022\Community\Common7\IDE\Extensions\TestPlatform\vstest.console.exe" tests\LenSync.Tests\bin\Debug\net48\LenSync.Tests.dll
```

The database tests are skipped unless `LENSYNC_TEST_SERVER` is set. Each run creates a throwaway database `lensync_it_xxxxxxxx` and drops it afterwards. It never touches `lensync_sms_db`.

```powershell
$env:LENSYNC_TEST_SERVER = "Server=127.0.0.1;Port=3306;User ID=root;Password="
```

### Sample data for screen reviews

To see the screens with content, load invented clients and appointments (around today's date) into an **empty** `lensync_sms_db`. The script refuses to run if the database already has clients or appointments.

```powershell
powershell -ExecutionPolicy Bypass -File tools\seed-sample-data.ps1
# options: -User / -Password (default XAMPP root, blank), -Port 3307, -DaysBack 35, -DaysAhead 28
```

## 7. Where things are

| Path | What |
|---|---|
| `PLAN.md` | Scope, screens, schema, sprints and the decision log (§14). Read first. |
| `CLAUDE.md` | Rules for working on the code. |
| `design/` | Phase 1 design pack (HTML prototype, style guide, diagrams). The prototype still shows the v1.1 look; the app follows PLAN.md v1.3 (navy and white, one studio space). |
| `src/LenSync.Core` | Models, data access (MySqlConnector, parameterized SQL), services, `schema.sql`, `seed.sql`. |
| `src/LenSync.App` | WinForms UI: `Kit/` (owner-drawn controls, `Theme.vb`, `Glyphs.vb`), `Shell/` (connection, setup, sign-in, shell), `Views/`. |
| `tests/LenSync.Tests` | MSTest unit and database tests. |
| `tools/seed-sample-data.ps1` | Loads sample clients and appointments for screen reviews (demo only). |
| `%LocalAppData%\LenSync\logs` | Error log (never contains passwords or connection strings). |

Set `LENSYNC_CONFIG_DIR` to a folder to use a different `lensync.config`, for demos or tests.
