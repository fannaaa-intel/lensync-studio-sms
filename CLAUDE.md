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
- Statuses: Pending, Confirmed, Checked-in, Completed, Cancelled, Rescheduled. **No "No-show".**
- Role checks happen in services, not only by hiding buttons.
- No hard deletes for clients/appointments/services: archive or deactivate.
- Passwords: BCrypt.Net-Next. Never log passwords or connection strings.
- **Every main window opens full window (maximized)**: connection, setup wizard, login, shell. Content stays centered and readable from 1280×720 up. Only small modal dialogs are not maximized.
- Never use `MessageBox.Show`; use `LsDialog` / `LsToast`.
- **Out of scope:** billing/payments, accounting, inventory, SMS/email gateways, web/client self-booking.

## Look and feel (PLAN.md §8.2, v1.2)
- **Monochrome**, shared with the same studio's LenSync billing app: Ink `#111111`, Charcoal `#2B2B2B`, Slate `#6B6B6B`, Silver `#A3A3A3`, Mist `#E5E5E5`, Snow `#F5F5F5`, White. No color accents.
- Meaning never depends on color: use text, Segoe MDL2 glyphs, weight, outline vs fill, and hatching.
- Fonts: Segoe UI / Segoe UI Semibold only. Viewfinder corner brackets mark the active item.
- All colors, fonts and sizes live in `Kit/Theme.vb`; glyph code points in `Kit/Glyphs.vb`. Scale code-set pixel sizes with `Theme.Dpi()`.
- Top-strip nav + right inspector, list + slide-in drawer CRUD, own owner-drawn kit (no Guna/Bunifu/MaterialSkin).

## Uniqueness
- Write everything fresh. **Don't read, copy, or reference files outside this folder**, with one exception: the studio's LenSync billing repo (`..\LenSync`) may be read **for its theme and its sign-in screen's look only** (same company, so the look must match; the sign-in screen mirrors it so both apps share one front door, PLAN.md §14). Never copy its code or assets: rebuild with this app's kit.
- Naming: views `*View`, drawers `*Drawer`, kit controls `Ls*`, control prefixes `txt/cbo/dgv/btn/chk/dtp/lbl`. `dtp` means the kit's `LsDatePicker`, used only for settings dates (closed dates) and report ranges, never for appointment times.
- Views inherit `ModuleView` (header, body, inspector, F5/Ctrl+F hooks); add/edit drawers inherit `FormDrawer`.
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
