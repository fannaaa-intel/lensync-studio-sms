# LenSync v1.7: manual test script

A by-hand check of every v1.7 item (1–17). Each step says what to click and what you should see.
Tick the box when it matches; write down anything that doesn't.

## 0. Before you start

- [ ] Build Debug and run `src\LenSync.App\bin\Debug\LenSync.exe`.
- [ ] Use a **test database**, not the studio's real one. The simplest way:
  1. Set a separate config folder for this window only (PowerShell):
     `$env:LENSYNC_CONFIG_DIR = "$env:TEMP\lensync-v17-test"; .\src\LenSync.App\bin\Debug\LenSync.exe`
  2. On **Database connection**, enter database `lensync_v17_test`, press **Test connection**, then **Create tables**.
  3. Finish the setup wizard (Owner account), then in Settings → Staff add one **Staff** account.
- [ ] Optional, for screens with content: `powershell -ExecutionPolicy Bypass -File tools\seed-sample-data.ps1 -Database lensync_v17_test` (runs only while the database has no clients or appointments, so do it right after the setup wizard).
- [ ] Add 2–3 clients in **Clients** and book a few sessions (today, tomorrow, next week) so every screen has data.

Screen size: check at least once with the window at 1280 × 720 (restore the window and size it, or use a 1280 × 720 display).

---

## Phase 1: statuses

**1. Only four statuses: Pending, Completed, Cancelled, Rescheduled**
- [ ] Appointments → the status filter offers **Pending (not finished)**, Any status, Pending, Completed, Cancelled, Rescheduled. No Confirmed, Checked-in or No-show anywhere.
- [ ] Book a session for **tomorrow**, open it: the details have **no Mark completed** button yet (it appears from the session's day on), but do show Edit, Reschedule, Cancel appointment…, Print slip, Copy message.
- [ ] Open a session for **today** → **Mark completed** → a box asks first ("final") → confirm. The pill reads **Completed** (grey); the buttons for changes disappear.
- [ ] Open another Pending session → **Cancel appointment…** → choose a reason → the status is **Cancelled** with the reason in its history.
- [ ] Reschedule a Pending session: a new booking with a new reference code appears as **Pending**; the old one reads **Rescheduled** and links to it.
- [ ] Reports → Appointment Summary for this month: only the four statuses appear in the totals.
- [ ] The Dashboard KPI reads **Pending sessions** (today and tomorrow).

## Phase 2: quick fixes

**2. "Deactivate / Activate" wording**
- [ ] Settings → Staff: select the Staff account → **Deactivate** → confirm. The list says **Deactivated**. Sign out and try to sign in as that user: the message says the account is deactivated. Sign back in as Owner and **Activate** it.
- [ ] Services → Edit an add-on or package → turn on **Deactivate** → enter the Owner password (a wrong one changes nothing); tick **Show deactivated** to see it greyed with "Deactivated"; turn the switch off to offer it again (v1.9).
- [ ] Settings → Email (once set up): the button reads **Deactivate** / **Activate**, not "Turn off / Turn on".

**3. Full dates with the year**
- [ ] Appointments: the Date column reads like **Sat, December 12, 2026** and is not cut off at 1280 × 720.
- [ ] Booking drawer: the picked-time line, the time board's heading and "Next free day" include the year.
- [ ] Copy message on a booking and paste it into Notepad: the date includes the year.

**4. Reports: no percentages**
- [ ] Appointment Summary: no **Share** column, no `%` anywhere.
- [ ] Service Demand: none of the four tables has a Share column or a `%`.
- [ ] Daily Schedule for a day with Pending sessions: the summary reads **N pending**.

**5. Backup page: two actions**
- [ ] Settings → Backup shows only **Back up now** and **Restore** (no XAMPP folder, backup folder or Open folder buttons).
- [ ] **Back up now** → a box names the file and folder, with **Show in folder** (opens Explorer with the file selected) and **Done**.
- [ ] With no backup selected, **Restore** offers a file picker ("Restore from a file…"); with one selected it restores that one (only test restore on the test database).

**6. Sidebar order**
- [ ] The sidebar reads **Dashboard, Clients, Appointments, Services, Reports, Settings**.
- [ ] `Ctrl+1` … `Ctrl+6` open them in that order; `Ctrl+7` to `Ctrl+9` do nothing.

**7. No "Add a new client" in the booking drawer**
- [ ] New appointment → the client box has no "Add a new client" link.
- [ ] Type a name that doesn't exist: it says **No client matches … Add them first in Clients.**
- [ ] Try to save without a client: "Choose a client. New clients are added in Clients first."

## Phase 3: Clients

**8. Visits list**
- [ ] Clients → select a client with completed sessions: the details show tiles **Sessions · Completed · Cancelled**, a line "N upcoming sessions (pending)", a **VISITS** list (date with year, time range, package; newest first) above **HISTORY**. No "Last visit" tile.
- [ ] With many visits, both lists scroll with the mouse wheel.

**9. Session count**
- [ ] Add a brand-new client, then book one session for them. Back in Clients the client shows **1 session** straight away (list and details).
- [ ] Cancel that session: Sessions goes back to 0, Cancelled shows 1.

## Phase 4: Dashboard

**10. Dashboard layout**
- [ ] After sign-in the **Dashboard** opens: four KPI cards; the month calendar on the left; on the right **Appointments · upcoming pending** (date with year / time, client / package, status).
- [ ] Click an appointment in the list: its details slide in (Mark completed, Edit, Reschedule, Cancel, slip, Copy message). Close or Esc hides them.
- [ ] Pick a day: the list is replaced by that day's free times, the picked-time card, **Copy free times**, **Book this time**, and **← Back to appointments**.
- [ ] Settings → Daily slots: set 5 slots for a date. Only that date shows "5 slots"; each booking lowers it, and at 0 it shows "Full" (v1.9).

**11. Booked times disappear and the screen reloads**
- [ ] On the Dashboard pick a day and a time → **Book this time** → choose a client → save. Back on the Dashboard that time is **gone** from the free times and the booking is in the upcoming list.
- [ ] Cancel that booking from the list: its time comes back.
- [ ] On a second PC (or a second LenSync window on the same database) book a time on the day you have open. Within about 60 seconds (no drawer open) the first Dashboard drops that time. F5 reloads at once.

**12. Calendar and Availability modules removed**
- [ ] The sidebar has no Today, Calendar or Availability.
- [ ] `Ctrl+N` on the Dashboard books the picked day/time in place; on Clients it switches to Appointments and opens a new booking.

## Phase 5: Packages as marketing cards

**13. Package inclusions**
- [ ] Services → Packages → **Edit** Self-Love / Solo: **Printed 4R copies** = 1, **Enhanced photos** = 10, **Soft copy of all raw photos** ticked.
- [ ] Set Enhanced photos to 250 → save: refused (0–200). Set 12 → saved.

**14. Package photo**
- [ ] In the package drawer press **Choose photo…** and pick a large JPG (e.g. a 4000 px phone photo): the preview shows it cropped like the poster, upright; the size info says it was shrunk (≤ 1200 px, ≤ 1 MB). Save.
- [ ] Edit again and save without touching the photo: the photo stays.
- [ ] **Remove photo** → save: the card says "No photo yet" again.

**15. Poster cards**
- [ ] Services → Packages shows white cards (category, name, price, check list, Edit and Save image, with the photo large on the left). Lines for things not included are left out.
- [ ] Hover a card: its shadow deepens. Click: Owner gets the edit drawer; signed in as Staff you get the details only.
- [ ] **Table view** shows the old table (with an Enhanced column); **Card view** goes back.
- [ ] Tick **Show deactivated**: deactivated packages are greyed with a "Deactivated" tag and no Save button.
- [ ] Open any side panel (package, client, booking, staff, My account): it covers the window from top to bottom and the rest is dimmed.

**16. Save image / Export all**
- [ ] **Save image** on a card → saves `Package n - Name.png` (default folder Pictures\LenSync Posters) → the saved-file box with **Show in folder**. Open the PNG: 1080 × 1080 poster with the same package details as the card.
- [ ] **Export all posters** → choose a folder → one PNG per active package.
- [ ] Signed in as Staff, both still work.

## Phase 6: Terms on the slip

**17. Terms and conditions**
- [ ] Settings → Studio profile shows **Terms and conditions (printed on the slip)**, filled with the standard six points; the hint reads "The standard text · 372 of 1,500 characters…" and **Use the standard text** is greyed.
- [ ] Open any Pending booking → **Print slip**: the preview has a **TERMS AND CONDITIONS** section with the six points; there is no separate "Reminders" box, and no point is printed twice. "Keep this slip and show it at the front desk." is on the APPOINTMENT SLIP line and "Printed …" under the status box.
- [ ] Edit the terms (e.g. add "7. A 50% downpayment confirms the booking.") → **Save profile** → toast "Studio profile saved." The hint now says "Your own text". Print the slip again: your line is there.
- [ ] Paste a very long text (over 1,500 characters): the box stops at 1,500. Make 13 short lines → **Save profile**: the box shows "Use at most 12 lines…".
- [ ] Fill the box with 1,500 characters in 12 lines → save → **Print slip** and **Save as PDF**: still **one** A5 page.
- [ ] **Use the standard text** → **Save profile**: the hint is back to "The standard text"; the slip prints the six points.
- [ ] Reports → Activity Log: each save shows "STUDIO_UPDATED … standard terms" or "own terms (N characters)", never the text itself.
- [ ] Signed in as Staff: the terms box is read-only, no Use the standard text / Save buttons.

---

## Upgrade check (an old v1.6 database)

Do this on a **spare database name**. Never on `lensync_sms_db`: LenSync upgrades whatever database it connects to.

1. [ ] Take a v1.6 backup file (`lensync_sms_db_YYYY-MM-DD_HHmm.sql`, made by v1.6's Back up now). LenSync's backups name no database inside, so they can be loaded into any name. Check anyway: `findstr /B /C:"USE " backup.sql` must print nothing.
2. [ ] Load it into a spare database:
   ```
   C:\xampp\mysql\bin\mysql.exe -u root -e "CREATE DATABASE lensync_v16_check CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci"
   C:\xampp\mysql\bin\mysql.exe -u root lensync_v16_check < "C:\path\to\backup.sql"
   ```
3. [ ] Before upgrading, note the counts: `mysql.exe -u root lensync_v16_check -e "SELECT status, COUNT(*) FROM appointments GROUP BY status"`.
4. [ ] Start LenSync with its own config folder (`$env:LENSYNC_CONFIG_DIR = "$env:TEMP\lensync-v16-check"`), enter database `lensync_v16_check` on **Database connection**, press **Test connection** and continue. Sign in with an account from that backup.
5. [ ] Check in phpMyAdmin or with `mysql.exe` on `lensync_v16_check`:
   - `SELECT status, COUNT(*) FROM appointments GROUP BY status;` → only PENDING, COMPLETED, CANCELLED, RESCHEDULED. The old Confirmed + Checked-in count is now inside PENDING; the total number of rows is unchanged.
   - `SHOW COLUMNS FROM appointments LIKE 'status';` → `enum('PENDING','COMPLETED','CANCELLED','RESCHEDULED')`. Same for `appointment_status_log.from_status` / `to_status`.
   - `SELECT remark FROM appointment_status_log WHERE remark LIKE '%before v1.7%' LIMIT 5;` → "Confirmed (before v1.7)" / "Checked in (before v1.7)" rows (if the backup had any).
   - `SHOW COLUMNS FROM packages;` → `enhanced_photos`, `raw_softcopy`, `photo` exist.
   - `SHOW COLUMNS FROM studio_profile LIKE 'terms_text';` → exists; `SELECT terms_text FROM studio_profile;` → NULL.
   - `SELECT name, prints_included, enhanced_photos, raw_softcopy FROM packages WHERE name = 'Self-Love / Solo';` → 1, 10, 1 if the Owner had never edited that package (still ₱300, 15 min, 1 pax, 0 prints); otherwise the Owner's values are kept.
6. [ ] In the app: Appointments, Clients (session counts), Dashboard, Services cards and the slip (standard terms) all open without errors.
7. [ ] Drop the spare database when done: `mysql.exe -u root -e "DROP DATABASE lensync_v16_check"`, and delete the `lensync-v16-check` config folder.
