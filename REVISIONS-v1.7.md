# LenSync v1.7 client revisions — checklist

This file is the working memory for v1.7. If a session restarts, read it first and continue
from the first unticked item. Each phase ends with: build, tests, update this file, short report, STOP until GO.

Database changes go to `database/schema.sql`, the automatic upgrade (`SqlScripts.UpgradeColumns` +
`SchemaRepository.Upgrade`) and a hand-run script `database/migrations/004_v1.7_*.sql`. Never delete data.
Each phase adds a PLAN.md §14 Decision log entry.

## Phase 1: statuses (core change)
- [x] 1. Only 4 statuses: Pending, Completed, Cancelled, Rescheduled (Confirmed and Checked-in removed everywhere; DB rows converted to Pending, ENUMs narrowed; old codes read as Pending)
  - Core: `Models/AppointmentStatus.vb` (enum, `Active` = Pending, `FromDb` maps CONFIRMED/CHECKED_IN → Pending),
    `Services/AppointmentService.vb` (`AppointmentActions` = Complete/Cancel/Reschedule/Edit; `StatusWorkflow`
    Pending → Completed/Cancelled/Rescheduled, Complete only from the session day; `Confirm`/`CheckIn` removed),
    `Models/AuditEntry.vb` (old CONFIRMED/CHECKED_IN constants removed; old log rows still described),
    `Services/FrontDeskService.vb` (`SessionStatuses` = Pending + Completed), `Services/ReportService.vb`
    ("N pending"), `Services/Permissions.vb`, `Services/ConnectionService.vb` (upgrade text, outdated columns),
    `Data/AppointmentRepository.vb`, `Data/ClientRepository.vb`, `Data/ReportRepository.vb` (SQL lists),
    `Models/Appointments.vb`, `Models/FrontDesk.vb`, `Models/MasterData.vb` (comments).
  - Upgrade: `Data/SqlScripts.vb` (`StatusEnum`, `RetiredStatuses`, `UpgradeEnums`, `RetireStatusStatements`),
    `Data/SchemaRepository.vb` (`OutdatedColumns`, `NarrowStatusEnums` in Install + Upgrade: UPDATE rows first,
    then MODIFY the 3 ENUMs; log rows keep "Confirmed (before v1.7)" / "Checked in (before v1.7)" in the remark).
  - Database: `database/schema.sql`, `database/migrations/004_v1.7_four_statuses.sql`, `database/README.md`.
  - App: `Kit/LsPill.vb`, `Kit/TimelineControl.vb`, `Views/AppointmentDesk.vb` (`MarkCompleted`, asks first: it's final),
    `Views/AppointmentInspector.vb` ("Mark completed"), `Views/AppointmentsView.vb` (filter "Pending (not finished)"),
    `Views/TodayView.vb` (KPI "Pending sessions"), `Views/SettingsLimitsPage.vb`, `Shell/ShellForm.vb`, `Shell/AppServices.vb`.
  - Tests: `SchedulingTests`, `SchedulingFakes`, `FrontDeskTests`, `AdminTests`, `ConfigAndSchemaTests` (+2 tests),
    `SlipReportTests`, `DbIntegrationTests` (+ `V17Upgrade_…` test on a real server; also fixed a stale v1.5 summary text).
  - `tools/seed-sample-data.ps1`: only Pending / Completed / Cancelled / Rescheduled, log rows Pending → X.
  - Docs: PLAN.md §4, §6.4, §6.5A, §8.2, §12, §14; CLAUDE.md status rule.
  - Item 4's "N pending" summary text was done here (it was wrong without Confirmed); the rest of item 4 is Phase 2.
  - Left for the final pass (item 18): `design/` diagrams (flow-status-lifecycle etc.) and README still show the old statuses.
  - Build OK; tests 252 passed, 1 skipped (MissingTools: needs a PC without XAMPP), DB tests run against local MariaDB.

## Phase 2: quick fixes
- [x] 2. "Turn off / Turn on" → "Deactivate / Activate" (staff, email, services)
  - `Views/SettingsAdminPages.vb` (staff toggle, email button + confirm), `Drawers/StaffDrawer.vb`, `Shell/LoginForm.vb`,
    `Views/ReportsView.vb` (user list), `Views/ServicesView.vb` ("Deactivated", "Show deactivated"), `Services/AuthService.vb`,
    `Services/EmailService.vb`, `Services/StaffService.vb` (list status "Deactivated"). Google's "Turn on 2-Step Verification" kept.
- [x] 3. Appointments Date column full date ("Sat, December 12, 2026"); year in Moment, drawer and summary texts
  - `Views/AppointmentsView.vb` (format `ddd, MMMM d, yyyy`, column weight 18 / min 196 px; also fixed the empty-list hint that
    still checked for 3 active statuses), `AppointmentService.Moment` + Complete message, `Drawers/AppointmentDrawer.vb`,
    `Views/AvailabilityView.vb`, `Kit/SlotChipBoard.vb`, `Services/ScheduleRules.vb`, `Services/SchedulingService.vb` (copy text),
    `Services/FrontDeskService.vb` (reminder message). Tests: FrontDeskTests, SchedulingTests.
- [x] 4. Reports: no percentages; drop Share column (AppointmentSummary, ServiceDemand); "N pending" in Daily Schedule
  - `Reports/AppointmentSummary.rdlc` (tblTotals), `Reports/ServiceDemand.rdlc` (4 tables), `Reports/Cancellations.rdlc` (unused
    ShareText field), `Models/Reports.vb` (`CountRow.ShareText` removed), `Services/ReportService.vb` (`Share` removed).
    New test `ReportLayoutTests.NoReport_ShowsAPercentage`. "N pending" was done in phase 1.
- [x] 5. Settings → Backup: remove XAMPP folder setting and Open folder; keep Back up now + Restore
  - `Views/SettingsAdminPages.vb` BackupPage: Back up now (then Show in folder via `SaveFeedback`), one Restore button
    (selected backup, or a file picker when none is selected). Also removed "Choose backup folder…" (only two actions).
  - `Services/BackupService.vb`: auto-detect in saved folder, C:\xampp, \xampp on every fixed drive, running mysqld/mariadbd.
  - `Reports/SaveFeedback.vb`: optional title and note.
- [x] 6. Sidebar: Clients before Appointments — `Shell/ShellForm.vb` (`BuildInfos` order; Ctrl+1…8 follow it).
- [x] 7. Appointment drawer: remove "Add a new client"; no-match text points to Clients
  - `Drawers/AppointmentDrawer.vb` (link, embedded ClientDrawer and its Dispose removed), `AppointmentService` validation text.
  - Docs: PLAN.md §6.4, §6.7, §14; database/README.md.
  - Build OK; tests 253 passed, 1 skipped (MissingTools: needs a PC without XAMPP), DB tests run against local MariaDB.

## Phase 3: Clients
- [x] 8. Client inspector: "Visits" list (Completed sessions, newest first) instead of Last visit
  - `Views/ClientInspector.vb`: tiles Sessions · Completed · Cancelled, "N upcoming sessions (pending)" line, VISITS list
    (date + year, time range, package) above HISTORY; both scroll with the mouse wheel (drawn thumb). `Shell/ShellForm.vb` text.
  - `Models/MasterData.vb` (`ClientProfile.Completed`, `.Visits`, `LastVisit` removed; `ClientHistoryItem.EndAt`).
- [x] 9. Fix session count (Pending + Completed), completed and cancelled shown separately, test
  - Cause: `ClientRepository.Search` and `GetProfile` counted `status = 'COMPLETED'` only; a Pending booking was 0 sessions.
    Refresh was fine (ClientsView reloads on `ScheduleChanged`).
  - `Data/ClientRepository.vb`: sessions = `status IN ('PENDING','COMPLETED')` in both queries, `completed` column,
    visits query (Completed, newest first, cap 500), shared `ReadHistory`.
  - Test: `DbIntegrationTests.ClientProfile_CountsABookingAsASession_AndListsVisits` (book one → 1 session; cancel/complete others).
  - Docs: PLAN.md §6.2, §14.
  - Build OK; tests 254 passed, 1 skipped (MissingTools: needs a PC without XAMPP), DB tests run against local MariaDB.

## Phase 4: Dashboard with calendar
- [x] 10. "Today" → "Dashboard": KPIs, month calendar left, package/extra time + appointments list / day's free times right
  - New `Views/DashboardView.vb` (KPIs, `AvailabilityMonthControl`, Package + Extra time, upcoming Pending list with
    two-line cells → `AppointmentInspector` + `AppointmentDesk` slide-in; day mode: `SlotChipBoard`, picked card,
    Copy free times, Book this time, "← Back to appointments"). `Shell/ShellForm.vb` (key "dashboard", Home glyph, start page).
  - Checked by rendering both modes offscreen (scratch script against a throwaway `lensync_preview_*` database, dropped after).
- [x] 11. Booked times disappear; reload after save/cancel/reschedule and every 60 s with no drawer open
  - Dashboard `AfterChange` → `LoadAll` (KPIs, month, day, list); `RefreshOnScheduleChange`; `tmrReload` 60 s (skips while a
    drawer is open or the view is hidden). `Drawers/AppointmentDrawer.vb` subscribes to `ScheduleChanged` (reloads its month).
    AppointmentsView / ClientsView already refresh on `NotifyScheduleChanged` (desk calls it after every change).
- [x] 12. Remove Calendar and Availability modules; fix Ctrl+1…8 and Ctrl+N notes
  - Deleted `Views/TodayView.vb`, `Views/AvailabilityView.vb`, `Views/CalendarView.vb`, `Kit/TimelineControl.vb`,
    `Kit/MonthGridControl.vb` (only those views used them); `LenSync.App.vbproj` updated.
  - Ctrl+1…6 in sidebar order (range checked against the module count); Ctrl+N comment/notes updated.
  - Docs: PLAN.md §5, §6.5A, §14; README module list and shortcuts.
  - Build OK; tests 254 passed, 1 skipped (MissingTools: needs a PC without XAMPP), DB tests run against local MariaDB.

## Phase 5: Packages as marketing cards
- [x] 13. Package inclusions (enhanced_photos, raw_softcopy) + drawer fields + Self-Love seed
  - `database/schema.sql`, `database/seed.sql` (Self-Love: 1 print, 10 enhanced, raw soft copy), `database/migrations/004_v1.7_package_cards.sql`,
    `database/README.md`; `Data/SqlScripts.vb` (`UpgradeColumns` + `UpgradeFollowUps` for the untouched Self-Love seed row),
    `Data/SchemaRepository.vb` (follow-ups; `Install` adds columns before the seed), `Models/MasterData.vb` (`Package.EnhancedPhotos`,
    `RawSoftcopy`, `HasPhoto`, `Photo`, `PhotoChanged`; `PackageInclusions` wording), `Data/CatalogRepository.vb`, `Data/Repositories.vb`,
    `Services/CatalogService.vb` (enhanced 0–200), `Drawers/PackageDrawer.vb` (Printed 4R copies, Enhanced photos, Soft copy check).
- [x] 14. Package photo (MEDIUMBLOB), Choose/Remove photo
  - `packages.photo`; lists carry `has_photo` only; `GetPackagePhoto` / `ListPackagePhotos`; photo written only when changed;
    service accepts PNG/JPEG ≤ 1 MB. `Kit/ImageTools.vb` (EXIF upright, ≤ 1200 px, white ground, JPEG ≤ 1 MB).
    Drawer `PhotoPicker` (preview cropped like the poster, Choose photo…, Remove photo, size info, free-license hint).
- [x] 15. Services → Packages as poster cards (toggle to table)
  - `Kit/PackagePoster.vb` (1080 design space, scaled: same picture on screen and in the PNG), `Kit/Glyphs.vb` (Picture, Tiles),
    `Views/PackageCards.vb` (`PackageCardBoard`, `PackageCard`: wrapping grid, kit scrollbar, hover viewfinder, greyed "Deactivated"),
    `Views/ServicesView.vb` (cards default, Table view / Card view, Enhanced column, inspector rows, staff click = details).
  - Checked by rendering the posters and the Services screen offscreen (scratch scripts; throwaway `lensync_preview_*` DB dropped after).
- [x] 16. Save as image (1080×1080 PNG) per card + Export all
  - `ServicesView.SavePoster` / `ExportAll` (Pictures\LenSync Posters, "Package n - Name.png"), `Reports/SaveFeedback.vb` (Show in folder).
  - Tests: new `PackagePosterTests` (wording, plurals, file names, validation, photo save/keep/remove, schema/seed/upgrade,
    1080 PNG pixels, photo shrinking) and `DbIntegrationTests.PackageCards_OnRealServer_SeedPhotoRoundTrip_AndUpgradeFromV16`.
  - Docs: PLAN.md §6.3, §12, §14; README; database/README.
  - Build OK; tests 263 passed, 1 skipped (MissingTools: needs a PC without XAMPP), DB tests run against local MariaDB.

## Phase 6: Terms on the slip, final check
- [x] 17. studio_profile.terms_text, Settings box, TERMS AND CONDITIONS on the slip (A5)
  - Database: `studio_profile.terms_text` TEXT NULL (NULL = standard text) in `database/schema.sql` (+ header note),
    `Data/SqlScripts.vb` (`UpgradeColumns`), `database/migrations/004_v1.7_slip_terms.sql`, `database/README.md`.
  - Core: `Models/Studio.vb` (`StudioProfile.TermsText`; `StudioTerms`: `Standard`, `MaxLength` 1,500, `MaxLines` 12,
    `Normalize`, `IsStandard`, `Effective`, `LineCount`), `Services/StudioService.vb` (`ValidateTerms`, field "terms";
    saved with the profile, Owner only, audit "standard terms" / "own terms (N characters)"), `Data/StudioRepository.vb`
    (SELECT + upsert; setup leaves it NULL), `Services/FrontDeskService.vb` (`SlipReminders` removed, `TermsText`),
    `Models/FrontDesk.vb` (`AppointmentSlip.TermsText` replaces `RemindersText`).
  - App: `Views/SettingsPages.vb` (multi-line box, count hint, **Use the standard text**), `Reports/AppointmentSlip.rdlc`
    (Reminders → TERMS AND CONDITIONS, 7 pt; rows 0.55 cm; "Keep this slip…" and "Printed…" moved into the ticket),
    `Reports/SlipReport.vb` (`PageCount`).
  - Decision: Reminders merged into the terms (the standard text holds all three reminders), so nothing prints twice.
  - Tests: new `SlipTermsTests` (standard text, normalize, Owner only + audit, limits, setup leaves NULL, BuildSlip,
    longest terms = one A5 page for print and PDF, schema/upgrade), `DbIntegrationTests.SlipTerms_OnRealServer_…`,
    `FrontDeskTests` (slip prints the standard terms).
  - Checked by rendering the slip (standard, 1,500 characters in 12 and 11 lines, one paragraph) and Settings → Studio
    profile offscreen (throwaway `lensync_preview_*` database, dropped after).
  - Docs: PLAN.md §6.4, §6.7, §12, §14.
  - Build OK; tests 273: 272 passed, 1 skipped (MissingTools: needs a PC without XAMPP), DB tests run against local MariaDB.
- [x] 18. Final pass: build, tests, docs, changed-file list, manual test script for 1–17
  - Build OK; tests 273: 272 passed, 1 skipped (MissingTools: needs a PC without XAMPP), DB tests run against local MariaDB.
  - README.md: status line (Sprints 1–5 + revisions to v1.7), slip terms, four statuses, Settings list, backup tools found
    automatically, `Ctrl+1`…`Ctrl+6` (two places), design row.
  - PLAN.md: §3 (Dashboard), §4 roles table (Dashboard, daily limits, posters, slip terms, Email), §5 (sidebar layout,
    Services/Reports/Settings lines, shortcuts), §6.4 (create from the Dashboard, KPI name), §6.5 rewritten as the
    Dashboard, §6.6 (counts only), §14 final-pass row.
  - design/README.md (what changed since the pack; superseded assumptions 6, 7, 12), design/changes-from-prototype.md
    (rows A, C, D, J, K, N, O and the v1.4–v1.7 additions).
  - design/diagrams: all nine `.md` sources updated (status lifecycle = four statuses; use cases; booking flow without
    sets, photographers and the Today timeline; setup/login opens the Dashboard; architecture views, services and DB
    name; context and DFDs; ERD and data dictionary rebuilt from `schema.sql`: 14 tables, no sets or photographers).
    `design/tools/render-diagrams.ps1` ran: all nine SVGs regenerated. The diagrams keep the Phase 1 pack's warm
    colors (only the content was updated).
  - VERIFY.md: status note at the top (historical record), C8 and question 12 marked answered.
  - `tools/seed-sample-data.ps1`: no change needed (reads packages and the profile by named columns, writes only
    clients, appointments and their logs).
  - Manual test script: [TEST-SCRIPT-v1.7.md](TEST-SCRIPT-v1.7.md) (items 1–17 and the v1.6 upgrade check).

## Notes

## Changed files

From `git status` / `git diff --stat` (95 tracked files changed, 1,789 insertions and 2,585 deletions, plus 10
untracked files) at the end of phase 6. Nothing is committed. Paths under `src/` and `tests/` are shortened to the
project. A file touched in several phases is listed under each. (new) = untracked, (deleted) = removed.

### Phase 1: four statuses
- Docs: `CLAUDE.md`, `PLAN.md`
- Database: `database/schema.sql`, `database/README.md`, `database/migrations/004_v1.7_four_statuses.sql` (new)
- Core: `Models/AppointmentStatus.vb`, `Models/Appointments.vb`, `Models/AuditEntry.vb`, `Models/FrontDesk.vb`,
  `Models/MasterData.vb`, `Services/AppointmentService.vb`, `Services/ConnectionService.vb`,
  `Services/FrontDeskService.vb`, `Services/Permissions.vb`, `Services/ReportService.vb`,
  `Data/AppointmentRepository.vb`, `Data/ClientRepository.vb`, `Data/ReportRepository.vb`, `Data/SchemaRepository.vb`,
  `Data/SqlScripts.vb`
- App: `Kit/LsPill.vb`, `Kit/TimelineControl.vb` (deleted in phase 4), `Views/AppointmentDesk.vb`,
  `Views/AppointmentInspector.vb`, `Views/AppointmentsView.vb`, `Views/TodayView.vb` (deleted in phase 4),
  `Views/SettingsLimitsPage.vb`, `Shell/ShellForm.vb`, `Shell/AppServices.vb`
- Tests: `SchedulingTests.vb`, `SchedulingFakes.vb`, `FrontDeskTests.vb`, `AdminTests.vb`, `ConfigAndSchemaTests.vb`,
  `SlipReportTests.vb`, `DbIntegrationTests.vb`
- Tools: `tools/seed-sample-data.ps1`

### Phase 2: quick fixes (items 2–7)
- Docs: `PLAN.md`, `database/README.md`
- Core: `Services/AuthService.vb`, `Services/EmailService.vb`, `Services/StaffService.vb`,
  `Services/AppointmentService.vb`, `Services/ScheduleRules.vb`, `Services/SchedulingService.vb`,
  `Services/FrontDeskService.vb`, `Services/ReportService.vb`, `Services/BackupService.vb`, `Models/Reports.vb`
- App: `Views/SettingsAdminPages.vb`, `Drawers/StaffDrawer.vb`, `Shell/LoginForm.vb`, `Views/ReportsView.vb`,
  `Views/ServicesView.vb`, `Views/AppointmentsView.vb`, `Drawers/AppointmentDrawer.vb`, `Views/AvailabilityView.vb`
  (deleted in phase 4), `Kit/SlotChipBoard.vb`, `Reports/AppointmentSummary.rdlc`, `Reports/ServiceDemand.rdlc`,
  `Reports/Cancellations.rdlc`, `Reports/SaveFeedback.vb`, `Shell/ShellForm.vb`
- Tests: `FrontDeskTests.vb`, `SchedulingTests.vb`, `ReportLayoutTests.vb`

### Phase 3: Clients (items 8–9)
- Docs: `PLAN.md`
- Core: `Models/MasterData.vb`, `Data/ClientRepository.vb`
- App: `Views/ClientInspector.vb`, `Shell/ShellForm.vb`
- Tests: `DbIntegrationTests.vb`

### Phase 4: Dashboard (items 10–12)
- Docs: `PLAN.md`, `README.md`
- App: `Views/DashboardView.vb` (new), `Shell/ShellForm.vb`, `Drawers/AppointmentDrawer.vb`, `LenSync.App.vbproj`;
  deleted: `Views/TodayView.vb`, `Views/AvailabilityView.vb`, `Views/CalendarView.vb`, `Kit/TimelineControl.vb`,
  `Kit/MonthGridControl.vb`

### Phase 5: packages as marketing cards (items 13–16)
- Docs: `PLAN.md`, `README.md`, `database/README.md`
- Database: `database/schema.sql`, `database/seed.sql`, `database/migrations/004_v1.7_package_cards.sql` (new)
- Core: `Models/MasterData.vb`, `Data/CatalogRepository.vb`, `Data/Repositories.vb`, `Data/SqlScripts.vb`,
  `Data/SchemaRepository.vb`, `Services/CatalogService.vb`
- App: `Kit/ImageTools.vb` (new), `Kit/PackagePoster.vb` (new), `Views/PackageCards.vb` (new), `Kit/Glyphs.vb`,
  `Drawers/PackageDrawer.vb`, `Views/ServicesView.vb`, `Reports/SaveFeedback.vb`, `LenSync.App.vbproj`
- Tests: `PackagePosterTests.vb` (new), `MasterDataFakes.vb`, `DbIntegrationTests.vb`

### Phase 6: terms on the slip and the final pass (items 17–18)
- Checklist and test script: `REVISIONS-v1.7.md` (new, the whole v1.7), `TEST-SCRIPT-v1.7.md` (new)
- Database: `database/schema.sql`, `database/README.md`, `database/migrations/004_v1.7_slip_terms.sql` (new)
- Core: `Models/Studio.vb`, `Models/FrontDesk.vb`, `Services/StudioService.vb`, `Services/FrontDeskService.vb`,
  `Data/StudioRepository.vb`, `Data/SqlScripts.vb`
- App: `Views/SettingsPages.vb`, `Reports/AppointmentSlip.rdlc`, `Reports/SlipReport.vb`
- Tests: `SlipTermsTests.vb` (new), `DbIntegrationTests.vb`, `FrontDeskTests.vb`
- Docs: `PLAN.md`, `README.md`, `VERIFY.md`, `design/README.md`, `design/changes-from-prototype.md`,
  `design/diagrams/*.md` and `*.svg` (all nine diagrams: architecture, context-diagram, dfd-level-0, dfd-level-1, erd,
  flow-booking, flow-setup-login, flow-status-lifecycle, use-case)
## Manual test script

See [TEST-SCRIPT-v1.7.md](TEST-SCRIPT-v1.7.md): what to click and what to see for items 1–17, and the upgrade check
(restore a v1.6 backup into a spare database, connect, check the statuses, the new columns and the Self-Love seed row).

## User manual: what is now outdated

`docs/LenSync User Manual.docx` (Version 1.0, dated December 2, 2026) was not edited. These parts no longer match the app:

- **§1 What LenSync does / Who uses it:** "Pending to Confirmed, Checked-in and Completed" (v1.7: four statuses);
  "lists bookings that still need confirming" (removed in v1.5); the role table's "Today, Availability, Calendar …
  confirm, check in, complete", "photographers", "turn off".
- **§1 What LenSync does not do:** "does not send … email by itself": since v1.4 it emails password reset codes to staff.
- **§3 Step 2 (Done):** "add photographers if wanted" (no photographers since v1.5).
- **§4 Forgot your password:** "LenSync does not send reset emails": since v1.4, a 6-digit code by email once the
  Owner sets up Settings → Email. **Change password / Lock / Sign out:** "your name at the top right": it is at the
  foot of the left sidebar (v1.5).
- **§5 The Main Screen:** "Top strip … eight modules: Today, Availability, Calendar, …" and the always-on
  "Inspector": now a collapsible left sidebar with six modules (Dashboard, Clients, Appointments, Services, Reports,
  Settings) and details that slide in on pick; the custom title bar (v1.6). Shortcuts: `Ctrl+1`…`Ctrl+6`
  (1 = Dashboard … 6 = Settings), not 1–8.
- **§6 Today:** the whole section. Replace with the Dashboard (KPIs; the cards are Today's sessions, **Pending
  sessions**, This week's sessions, **Cancelled (last 30 days, a count)**, not "Pending confirmations" or a
  "Cancellation rate"); no timeline with block styles; no Needs confirmation list or Confirm button.
- **§7 Availability:** now part of the Dashboard (left month, right free times, ← Back to appointments). Day cells
  read "12 open times" / "Full (limit)" (v1.6), not "12 times left"; the right side lists the upcoming appointments,
  not "what is already booked on the chosen day".
- **§8 Booking:** "New appointment on Today, Calendar …", "Book this time on the Availability screen", "Click an empty
  space on the Today or week timeline", "**Add a new client**" (v1.7: add them in Clients first), "Photographer
  (optional)". Times can also be refused by the daily session limit (v1.6).
- **§9 Managing Appointments:** filter "Active (not finished)" is now **Pending (not finished)**; the status table
  (Confirmed, Checked-in rows) and "The normal flow of a session" (Confirm → Check in → Complete): v1.7 is Pending →
  **Mark completed** (from the session day on, asks first), Cancel or Reschedule. Edit is for Pending only; no
  photographer. **Print the appointment slip:** lists "photographer, notes and reminders": now notes and the studio's
  **terms and conditions**. "Copy the confirmation message" → the button is **Copy message** (Pending only).
- **§10 Calendar and Clients:** the Calendar part (Month/Week) is gone. Clients: details show Sessions · Completed ·
  Cancelled, upcoming pending, a Visits list and History; not "last visit".
- **§11 Services:** packages show as poster cards (Table view / Card view), with Printed 4R copies, Enhanced photos,
  Soft copy of all raw photos and a poster photo (Choose photo… / Remove photo); **Save as image** and **Export all
  posters**. "Show inactive" is **Show deactivated**; "turned off" → deactivated. The Self-Love / Solo seed row now has
  1 print and 10 enhanced photos.
- **§12 Reports:** Cancellations shows reasons and a count, not "the cancellation rate"; no Share column or percentages
  anywhere; Daily Schedule's summary says "N pending".
- **§13 Settings:** Studio profile gains **Terms and conditions (printed on the slip)** and **Use the standard
  text**; new **Daily limits** tab (v1.6) and **Email** tab (v1.4); **Photographers** section is gone; Staff uses
  **Deactivate / Activate**, not "Turn off"; Backup has only **Back up now** and **Restore** (no Choose backup
  folder…, Open folder, Choose XAMPP folder…; XAMPP is found automatically; a finished backup shows Show in folder).
- **§14 Daily routine:** "On Today, work through Needs confirmation", "Answer inquiries with Availability", "Confirm
  bookings", "Check in each client", "Send tomorrow's confirmation messages" (still possible with Copy message, but
  there is no confirm step): rewrite for Dashboard → Copy message → Mark completed.
- **§15 Troubleshooting:** "A button such as Confirm or Edit is missing" (no Confirm); "If XAMPP is not in C:\xampp,
  use Choose XAMPP folder…" (removed; found automatically); "Forgot password" (emailed code first); a new case: a day
  shows **Full (limit)** because of the daily limit.
- **§16 Glossary:** "Inspector: the panel on the right" (now slide-in details); add Dashboard, Daily limit, Terms and
  conditions, Package poster.
