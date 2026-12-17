# CLAUDE.md — LenSync (lensync-studio-sms)

Read `PLAN.md` first. It is the source of truth for scope, screens, schema and sprint order (§14 Decision log wins over older text).

## Project
- Staff-operated desktop app: **VB.NET, WinForms, .NET Framework 4.8, Visual Studio 2022**.
- Database: **MariaDB 10.4 via XAMPP** (SQL must also run on MySQL 8). DB name `lensync_sms_db`.
- Projects: `LenSync.App` (UI), `LenSync.Core` (models, data, services), `LenSync.Tests` (MSTest).
- Build: `msbuild LenSync.sln /restore /p:Configuration=Debug`. Tests: `vstest.console.exe tests\LenSync.Tests\bin\Debug\net48\LenSync.Tests.dll`.

## Hard rules
- Layering: Forms/Views → `Core/Services` → `Core/Data` repositories → DB. **No SQL in forms.**
- **Parameterized SQL only** (MySqlConnector). Multi-table writes in a transaction.
- **One studio space**: no studio sets (no "Set A / Set B") anywhere.
- Appointment create/reschedule must go through `SchedulingService` (conflict check + `SELECT … FOR UPDATE` on the single `studio_profile` row).
- Date/time are chosen only through the availability calendar (`AvailabilityMonthControl` + `SlotChipBoard`, PLAN.md §6.5A: pick a day → pick a time). `AvailabilityService` and `SchedulingService` must share one overlap/buffer rule, so a time shown as free is always bookable.
- Statuses (v1.7): Pending, Completed, Cancelled, Rescheduled. **No "No-show", no Confirmed, no Checked-in.** Pending → Completed (from the session day on) / Cancelled / Rescheduled.
- Role checks happen in services, not only by hiding buttons.
- No hard deletes for clients/appointments/services: archive or deactivate.
- Passwords: BCrypt.Net-Next. Never log passwords or connection strings.
- **Every main window opens full window (maximized)**: connection, setup wizard, login, shell. Connection, login and shell use the custom title bar (`BorderlessWindow` + `LsWindowButtons`); all Win32 code lives in `Kit/NativeMethods.vb`. Content stays centered and readable from 1280×720 up. Only small modal dialogs are not maximized.
- Never use `MessageBox.Show`; use `LsDialog` / `LsToast`.
- **Out of scope:** billing/payments, accounting, inventory, SMS/email gateways, web/client self-booking. *One exception (v1.4):* emailed password reset codes to staff via the studio's Gmail (`PasswordResetService`, Settings → Email). Never email clients.
- Reset codes and app passwords are secrets: store hashes (codes) or DPAPI (app password), never log or audit them.

## Look and feel (PLAN.md §8.2, v1.3 palette + v1.4 finish)
- **Navy and white, minimalist** (client revision v1.3): Ink/Navy `#102A4C`, Charcoal/Navy 700 `#243B5E`, Slate `#5A6B85`, Silver `#97A6BB`, Mist `#E1E7EF`, Snow `#F4F7FB`, White. Plus **one accent: gold** (`Gold #E0B455` on navy or behind navy text, `GoldDeep #A97A1C` for lines/rings on white). Balance about **50 % white · 35 % navy · 15 % gold**: navy = sidebar, page/drawer title bands, table headers, KPI cards, status bar; gold = **focus**: primary buttons (gold, navy text), active sidebar item, the gold rule under title bands, chosen day/time, KPI icons, today/now. Gold is never a status and never body text on white. No other hues (one exception, v1.6: the custom title bar's close button turns Windows red `#E81123` on hover). White work areas, thin borders, one primary action per area.
- Meaning never depends on color: use text, Segoe MDL2 glyphs, weight, outline vs fill, and hatching.
- **Modern finish (v1.4):** navy gradients (`Gfx.FillInk`), soft glows, glass chips on navy, rounded corners (radii 10/14/18), soft-filled inputs with a gold focus halo, light motion (timings in `Theme`). Borderless pop-ups round their corners with `Gfx.RoundWindow` and draw their edge with `Gfx.PopupFrame`. Cache heavy backgrounds (`Gfx.Backdrop`) in a bitmap.
- **Logo:** the studio's aperture logo (`Assets\logo.png`, embedded as `LenSync.App.logo.png`; app icon `Assets\lensync.ico`). Draw it with `Gfx.LogoBadge` on navy (white disc) or `Gfx.LogoPlain` on white. The logo is navy and gold (replaced 2026-12-17); no other hues anywhere else.
- Fonts: Segoe UI / Segoe UI Semibold only. **No viewfinder corner brackets anywhere** (v1.8, client): the active or picked item gets a fill or a plain rounded outline.
- All colors, fonts and sizes live in `Kit/Theme.vb`; glyph code points in `Kit/Glyphs.vb`. Scale code-set pixel sizes with `Theme.Dpi()`.
- Left sidebar nav (`LsSideNav`, collapsible), full-width bodies (no always-on right panel: details slide in on pick via `UseDetailPanel`/`OpenDetail`, Close/Esc hides them), list + slide-in drawer CRUD (v1.8: every drawer covers the full window height over a dimmed window, `LsDrawer` + `LsScrim`), own owner-drawn kit (no Guna/Bunifu/MaterialSkin).

## Uniqueness
- Write everything fresh. **Don't read, copy, or reference files outside this folder**, with one exception: the studio's LenSync billing repos (`..\LenSync`, and `..\LenSyncAccounting` whose `Forms\Auth\frmLogin.vb` the sign-in mirrors since v1.4) may be read **for their theme and sign-in screen's look only** (same company, so the look must match; the sign-in screen mirrors it so both apps share one front door, PLAN.md §14). Never copy its code or assets: rebuild with this app's kit.
- Naming: views `*View`, drawers `*Drawer`, kit controls `Ls*`, control prefixes `txt/cbo/dgv/btn/chk/dtp/lbl`. `dtp` means the kit's `LsDatePicker`, used only for settings dates (closed dates) and report ranges, never for appointment times.
- Views inherit `ModuleView` (header, body, detail panel, F5/Ctrl+F hooks); add/edit drawers inherit `FormDrawer`.
- AssemblyInfo: client names only. Release builds without PDB paths.

## Conventions
- VB: `Option Strict On`, `Option Explicit On`, `Option Infer On` in every project.
- Money `Decimal`, DB `DECIMAL(10,2)`; times as studio-local `DATETIME`; use `Clock` for "now".
- UI text in English; date display `MMM d, yyyy` and `h:mm tt`.
- Mobile numbers normalized to `09XXXXXXXXX`.
- Weekdays are ISO (1 = Monday … 7 = Sunday).

## Workflow
- Work one sprint at a time (PLAN.md §10). Finish with a building solution and passing tests, report, then STOP until the user says GO.
- Update `PLAN.md` when a decision changes; note it under §14 "Decision log".
