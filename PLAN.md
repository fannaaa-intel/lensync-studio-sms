# LenSync — Build Plan
**Service Management System for a Photography Studio in Aparri**
VB.NET (WinForms) + XAMPP (MariaDB/MySQL) · Plan v1 · 30 Nov 2026

> **Project folder name (for Claude Code):** `lensync-studio-sms`
> **Plan v1.1:** adds the adviser's recommendation, a visual date and time availability calendar (§6.5A).
> **Plan v1.2 (1 Dec 2026, client revisions):** one studio space (no Set A / Set B), a simpler availability picker, no "No-show" status, a black-and-white monochrome theme shared with the studio's LenSync billing app, and every main window opens full window (maximized). See §14.
> **Plan v1.3 (2 Dec 2026, client revision):** the theme becomes **navy and white, minimalist**. Same layout, controls and rules; only the palette changes (navy replaces black, cool navy-greys replace the neutral greys). See §8.2 and §14.
>
> **Plan v1.4 (7 Dec 2026, client revision):** modern finish (gradients, rounded corners, light motion), the studio's aperture logo, and a sign-in screen that mirrors the billing app's new login. Palette and rules unchanged. See §14.
> **Plan v1.9 (14 Dec 2026, client revision):** no Package or Extra time on the Dashboard, slots set per date only, package inclusions in the appointment details. See §14.
> Solution `LenSync.sln` · Database `lensync_sms_db` · Root namespace `LenSync`

---

## 0. How to use this plan

1. Read **§1 Verification findings** and answer the **§2 Client decisions**. These change what gets built.
2. **Phase 1 (Design Pack)** goes to the client for approval **before any code is written** (§9).
3. After approval, build sprint by sprint (§10). Each sprint ends with a demo build.
4. Put this file and `CLAUDE.md` in the root of `lensync-studio-sms/` so Claude Code follows them.

---

## 1. Verification findings

I read the full thesis (Ch. I–III + references), all 8 prototype screens, the use-case diagram, the flowchart, and the metadata of both files. I checked the external facts (ISO 25010:2023, UTAUT2, XAMPP, .NET libraries, citations) against current sources.

### 1.1 Conflicts between the thesis and the prototype (these affect the system)

| # | Finding | Where | Impact / Fix |
|---|---|---|---|
| A | **The thesis's core problem (overlapping appointments) isn't solved by the prototype.** Booking has no duration and no conflict check, so two clients can take the same time. | Ch. I intro, SOP 1; Prototype Fig. 5 | **The main feature to build:** a conflict engine based on duration and studio set, plus a slot finder (§6.4). |
| B | **Web vs desktop.** *Definition of Terms* calls the system a "web based platform" where **clients** schedule themselves. The tech stack is VB.NET desktop, and *Users* is defined as studio personnel only. | §1.8 | Build a **staff-operated desktop system**. The client should change that definition (§2, Q2). |
| C | **Billing is out of scope, but the prototype has "Daily Sales" reports.** | §1.7 vs Prototype Fig. 7 | Replace with service reports. Store only a *quoted amount* as a snapshot (§2, Q1). |
| D | **Package durations live inside description text** ("15 MINS PHOTO SESSION…"). | Prototype Fig. 6 | Store `duration_min`, `pax_included`, `backdrops_included` and `prints_included` as **structured fields**. Conflict checking needs them. |
| E | **Add-ons are mixed in with packages** ("ADDITIONAL 10 MINUTES", "ADDITIONAL PET"…), and a booking allows only one package. | Prototype Fig. 5–6 | Separate `addons` table. One appointment = 1 package + many add-ons. Add-on minutes extend the session. |
| F | **Public sign-up with a Role dropdown.** Anyone at the login screen can make themselves Admin. | Prototype Fig. 2 | **Security flaw.** Remove public sign-up. A **first-run setup wizard** creates the Owner, and only the Owner creates Staff accounts. |
| G | **The "Users" module is only "change my password".** There's no staff management, even though the thesis names Owner and Staff. | Prototype Fig. 8; §3.3 | Add a Staff module (Owner only) with Owner/Staff roles. |
| H | **The use case diagram has a single "Actor"**, a typo ("UTHENTICATE"), and no confirmation, cancellation or reschedule. | Use-case image | Redraw with 2 actors (Owner, Staff) and the full appointment lifecycle. |
| I | **The flowchart forces "Change Password" after every module action.** That's a logic error, and it has a typo ("YO SURE"). | Flowchart image | Redraw. Change password should be a separate branch. |
| J | **Dashboard "Recent Bookings" shows IDs (Client 6, Package 7)** instead of names. The calendar is a plain 8-month MonthCalendar with no bookings on it. | Prototype Fig. 3 | Use joined names. Replace the calendar with a day timeline and a month view showing counts per day. |
| K | **Statuses are only Pending/Confirmed.** The thesis mentions confirmation, rescheduling, cancellation and missed appointments. | Ch. I, §3.1 | Full status workflow (§6.4). |
| L | **Time picker stores seconds (13:30:04).** | Prototype Fig. 5 | Start times only from the free-slot list, in 5-minute steps (packages are 10–30 min). |
| M | **Hard delete** on clients, bookings and packages. | All CRUD screens | Archive/deactivate instead. Never delete a client who has history. |
| N | **The 5 owners + 5 staff + 5 IT experts** evaluate the system, but the study area is "a photography studio" (singular). The map shows about 6 studios. | §3.3, Fig. 2 map | Make the system **studio-configurable** (name, logo, hours, sets, price list) so any of the evaluating studios can run it. Nothing is hard-coded. |

### 1.2 Manuscript issues (for the client to fix; the panel will notice these)

- **Leftover template text in Ch. III intro:** *"While the subsections below provide a suggested framework, students should adapt the methodology…"* Remove it.
- **Leftover from another study:** the ISO 25010 definition mentions *"Patient Information and Appointment System."*
- **ISO/IEC 25010:2023 uses different characteristic names** from the ones listed in SOP 3. The 2023 edition replaced *Usability* with **Interaction Capability** and *Portability* with **Flexibility**, and added **Safety** (9 characteristics in total). Either update SOP 3, §3.5 and §3.7 to the 2023 names or cite ISO 25010:2011 instead. Don't mix them.
- **UTAUT2 wording.** SOP 4 lists "User Acceptance" and "Perceived Ease of Use and Usefulness", which are **TAM** terms, not UTAUT2. UTAUT2's constructs are performance expectancy, effort expectancy, social influence, facilitating conditions, hedonic motivation, price value and habit. §3.7 already lists the right ones (without price value, which is fine because the system is free to the user). Make SOP 4 match §3.7. Also, the name is "Acceptance and Use", not "Acceptability and Use/Usability" (SOP 4, Table 3).
- **Grammar:** "an Service" should be "a Service" (title, everywhere). "Studio" and "Studios" are used inconsistently in the title.
- **Authors:** 4 researchers are listed, but the Approval Sheet names only 3 (Gretel Katrina S. Miranda is missing).
- **Numbering:** 1.5 and 3.4 are missing, 3.1 appears twice, and there are two "Figure 2". Figure 1 (IPO paradigm) has no image. The Abstract, Keywords, Dedication and Approval Sheet names are still placeholders.
- **Sampling:** "Cluster sampling" doesn't fit picking knowledgeable owners and IT experts. That's **purposive** sampling.
- **Citations:**
  - ✅ Verified: Kuiper & Lee (2022) *Management Science* 68(10); Mohathir & Arbaiy (2025) AITCS 6(2); Venkatesh, Thong & Xu (2012); ISO/IEC 25010:2023.
  - ⚠️ Ampuan & Delena (2022) is real (*Journal of Information Systems and Informatics*, Mindanao State University) but **missing from the reference list**.
  - ❌ **Could not find:** Kumar & Sharma (2021), Reyes & Santos (2022), Alalwan, Dwivedi & Rana (2020) with that title, and Osei-Bryson & Barclay (2019) with that title. Replace them with sources the authors can open and cite.

### 1.3 Tech-stack facts confirmed

| Item | Finding | Decision |
|---|---|---|
| XAMPP DB engine | The current XAMPP (8.2.12) ships **MariaDB 10.4.32**, not Oracle MySQL. | Target MariaDB 10.4. Write SQL that also runs on MySQL 8. |
| .NET connector | Oracle's `MySql.Data` has known version-detection failures against MariaDB. MariaDB recommends **MySqlConnector** (MIT, supports .NET Framework 4.6.2+). | Use **MySqlConnector** (NuGet). |
| Framework | The RDLC ReportViewer WinForms control works on .NET Framework but **not on .NET 8**. | **.NET Framework 4.8**, Visual Studio 2022. |
| UI kit | Guna UI2 needs license activation. Krypton Toolkit is BSD-3 and supports .NET Framework 4.8. | Build our **own small control kit** (owner-drawn). No license risk, and it avoids the stock "Guna look" that most capstone apps share (see §8). |
| Icons | — | Font icons from **Segoe MDL2 Assets** (built into Windows 10/11). No PNG icon packs. |
| Passwords | — | `BCrypt.Net-Next` (cost 11). |

### 1.4 File metadata (relevant to keeping commissions separate)

- `PROTOTYPE-2.docx` lists author **"Marc Kevin"**, last modified by **"Sohara Marquez"**. The use-case image's alt-text contains a local path: `C:\Users\Andrea Jara Ramos\AppData\…`
- `thesis.docx` was last modified by **"Jean Miramonte"**.
- **Takeaway:** the diagrams went through another person's machine. **Redraw every diagram from scratch** in our own style and reuse no image files. Also see the metadata hygiene rules in §8.3.

---

## 2. Client decisions (ask before Phase 1)

| Q | Question | My recommendation |
|---|---|---|
| Q1 | Billing is out of scope. Should the system record **any** money at all? | Record only a **quoted amount** (package + add-ons at booking time) for reference. No payments, receipts or sales reports. This keeps the system inside §1.7. |
| Q2 | Who uses the system? The definition says clients book themselves (web). | **Staff only (desktop).** The client updates the Definition of Terms. Clients still benefit through faster confirmation and a printed appointment slip. |
| Q3 | Roles: Owner and Staff only? Are photographers tracked? | Owner + Staff as users. Photographers are optional assignable resources (not logins). |
| Q4 | How many **shooting areas/sets** does the partner studio have? | Configurable, default 1. |
| Q5 | Which studio is the partner? Is the prototype price list theirs? | Use the 14 prototype items as seed data. Confirm the truncated package descriptions. |
| Q6 | One PC, or several PCs on a LAN? | Support both. The server host goes in a config file, with a "Test connection" screen. |
| Q7 | Defense/demo date? | Needed to fix the sprint calendar (§10). |

---

## 3. Product summary

**LenSync** is a desktop system that a studio's front desk uses to record clients, schedule photo sessions without overlaps, confirm and track each appointment to completion, and produce service reports.

The thesis objectives map to modules as follows:

| Thesis objective / scope item | Module |
|---|---|
| Client information management | Clients |
| Appointment scheduling | Appointments + Slot finder + Dashboard (v1.7) |
| Appointment confirmation | Status workflow + Confirmation list + Appointment slip |
| Service tracking | Services (packages/add-ons) + status log + reports |
| Prevent scheduling conflicts | Conflict engine (one studio space, with buffer time) |
| Multi-server scheduling (RRL Theme 4, Kuiper & Lee) | Single-server queue (one studio space, v1.2); the engine keeps the overlap rule in one place so a second space could be added later |
| ISO 25010 evaluation | Built-in quality features (§7) |

**Out of scope** (thesis §1.7): billing and payments, accounting, inventory, online payment, SMS/email gateways, client self-service web booking. *(v1.4 exception: LenSync emails password reset codes to staff through the studio's own Gmail account; nothing is ever emailed to clients.)*

---

## 4. Users and roles

| Capability | Owner | Staff |
|---|:-:|:-:|
| Dashboard (KPIs, availability calendar, upcoming appointments), appointments (create/edit/mark completed/cancel/reschedule, slip) | ✅ | ✅ |
| Clients (add/edit/archive) | ✅ | ✅ (archive: ❌) |
| Services, business hours, closed dates, daily slots | ✅ | 👁 view |
| Package posters (Save as image, Export all posters) | ✅ | ✅ |
| Reports (view/print/export) | ✅ | ✅ (except Activity Log) |
| Staff accounts (create, deactivate/activate, reset password) | ✅ | ❌ |
| Studio profile (incl. the slip's terms and conditions) | ✅ | 👁 view |
| Backup and restore, Email for reset codes | ✅ | ❌ |
| My account (change password) | ✅ | ✅ |

---

## 5. Screen map (navigation)

The layout is a **collapsible left sidebar** (`LsSideNav`, v1.5) with full-width bodies; details slide in from the right when a row is picked (Close or Esc hides them), and add/edit forms open as slide-in drawers. It deliberately isn't the prototype's "form above, grid below" pattern (see §8). *(Before v1.5: a top navigation strip with an always-on inspector panel.)*

```
First-run Setup Wizard (only when DB has no Owner)
  └─ 1 Studio profile → 2 Business hours → 3 Owner account → 4 Done
Login
Shell (single main window; views swap inside)        (v1.7 order and modules)
  ├─ Dashboard     KPIs + availability month (pick a day);
  │                upcoming Pending list → details, or the day's free times →
  │                Book this time · Copy free times · Back to appointments
  ├─ Clients       list + profile inspector (sessions, visits, history, notes)
  ├─ Appointments  searchable list + filters; New/Edit drawer with embedded
  │                mini availability calendar + time list
  ├─ Services      Packages (poster cards or table; Save as image, Export all) · Add-ons
  ├─ Reports       report picker → RDLC viewer (print / PDF / Excel / Word)
  └─ Settings      Studio profile (+ slip terms) · Hours & closed dates · Daily slots ·
                   Staff (Owner) · Backup (Owner) · Email (Owner) · My account
```

**Window rule (client, v1.2):** every main window (Database connection, Setup wizard, Login, Shell) opens **full window, maximized**, and its content stays centered and readable at any size from 1280×720 up. Only small modal dialogs (confirm, change password, toasts) are not maximized.

Global: `Ctrl+1`…`Ctrl+6` modules in sidebar order, `Ctrl+N` new appointment (books in place on the Dashboard and Appointments), `Ctrl+F` search, `F5` refresh, `Ctrl+L` lock, `Esc` close drawer. Live search (filters as you type, no Search button).

---

## 6. Functional specification

### 6.1 Setup and authentication
- **First-run wizard** appears when the `users` table has no Owner. It creates the studio profile, business hours and the Owner account.
- **Login:** username + password, show/hide toggle. 5 failed attempts locks the account for 5 minutes. Passwords are bcrypt-hashed.
- **Staff accounts are created by the Owner** with a temporary password, and the staff member must change it on first login.
- **Forgot password (v1.4):** when the Owner has set up Settings → Email on that PC, the sign-in screen emails a 6-digit code to the account's email address; the person enters it with a new password. Otherwise the Owner resets it in Settings → Staff.
- **Session:** the user's name and role show in the header. Logout asks for confirmation. The app auto-locks after 15 idle minutes (configurable).

### 6.2 Clients
- **Fields:** full name\*, mobile\* (PH format `09XXXXXXXXX` or `+639XXXXXXXXX`, normalized on save), email (optional), Facebook/Messenger name (optional, since many PH clients book through chat), notes.
- **Duplicate guard:** warns if the mobile number already exists and offers to open that client.
- **Profile inspector:** sessions (Pending + Completed), completed, cancelled, upcoming, a **Visits** list (every Completed session, newest first; v1.7 replaces "last visit") and the appointment history.
- **Archive** instead of delete (Owner only). Archived clients are hidden from pickers but keep their history.

### 6.3 Services
- **Package:** name\*, category (Solo / Group / Family / Kids / Promo / Event), base price, **duration (min)\***, pax included, backdrops included, prints (4R) included, enhanced photos (v1.7), soft copy of all raw photos (v1.7), description, poster photo (v1.7), active flag. Services → Packages shows each package as its marketing poster card (v1.7, §14).
- **Add-on:** name\*, unit label, price, **extra minutes** (0 if none), active flag.
- **Seed data** (from the prototype; confirm with the studio):

| Packages | ₱ | Min | Pax | | Add-ons | ₱ | +Min |
|---|--:|--:|--:|---|---|--:|--:|
| Student Promo | 200 | 10 | 1 | | Additional 5 minutes | 50 | 5 |
| Birthday Treat | 250 | 15 | 1 | | Additional 10 minutes | 100 | 10 |
| Self-Love / Solo | 300 | 15 | 1 | | Additional pax | 100 | 0 |
| Soulmate / BFF | 450 | 20 | 2 | | Additional pet | 50 | 0 |
| Kiddie Shoot | 450 | 20 | 3 | | Additional backdrop | 100 | 0 |
| Besties / Trio | 550 | 25 | 3 | | Additional photo print | 30 | 0 |
| Family / Barkada | 800 | 30 | 4–6 | | Polaroid/Instax print (10 pcs) | 75 | 0 |

### 6.4 Appointments (core)
- **Create** from the New button, `Ctrl+N`, or from the Dashboard: pick a day and a free time, then **Book this time** (this pre-fills the date, time and package). *(The Today/Week timelines were removed in v1.7.)*
- **One studio space (v1.2).** The studio shoots one session at a time, so there are no studio sets (no "Set A / Set B") anywhere in the UI or the database.
- **Drawer form:** client (type-ahead; v1.7: new clients are added in Clients first), package, add-ons (qty), pax count, then **date and time picked on the embedded availability calendar** (§6.5A), then notes. There are no free-typed date or time fields.
- **Computed fields:** `end_at = start_at + package.duration + Σ addon.extra_min × qty`, and `quoted_total = base_price + Σ addon.price × qty` (a snapshot).
- **Reference code:** `LS-YYMM-####` (for example `LS-2612-0042`). It goes on the printed slip.

**Conflict engine** (in `LenSync.Core`, unit-tested). Because the studio has one shooting space, a new appointment is rejected if **any** *active* appointment (Pending; v1.7) satisfies:

```
existing.start_at < new.end_at + buffer  AND  existing.end_at + buffer > new.start_at
```

It's also rejected if it falls outside business hours, on a closed date, or in the past. The check-and-insert runs in **one transaction** that locks the single `studio_profile` row (`SELECT … FOR UPDATE`), so two PCs on a LAN can't book the same time at the same moment.

**Slot finder:** given a date and computed duration, it lists every valid start time (5-minute grid by default) and suggests the next 3 free times if the chosen time is taken.

**Status workflow (v1.7: four statuses, no "No-show", no Confirmed or Checked-in):**

```
Pending ──mark completed (from the session day on)──► Completed
   │
   ├──cancel(reason)──► Cancelled
   └──reschedule──► new appointment (linked) + old = Rescheduled
```

A client who never arrives is **Cancelled** with a reason (for example "Did not arrive").

Every status change is written to `appointment_status_log` (who, when, remark).

- **Confirmation message** (v1.5: the separate "Needs confirmation" panel was removed; the Dashboard's "Pending sessions" KPI counts Pending sessions for today and tomorrow). An open Pending appointment has a **Copy message** button that puts a ready-made confirmation text (studio name, date, time, package, reference code) on the clipboard so staff can paste it into Messenger or SMS. This needs no third-party integration, so it stays in scope.
- **Appointment slip** (RDLC, A5): studio header and logo, reference code and status, client, mobile, date and time, package and add-ons, people, notes, and the studio's **terms and conditions** (v1.7: they replace the old "Reminders" box; the Owner edits them in Settings → Studio profile). No amounts. Print or save as PDF; always one page.

### 6.5 Dashboard (v1.7; replaces the Today board, the Calendar and the Availability view)
- **KPI cards:** today's sessions, pending sessions (today and tomorrow), this week's sessions, cancelled appointments as a count (last 30 days, v1.5).
- **Left:** the availability month (`AvailabilityMonthControl`, §6.5A) with Today and Next available day.
- **Right** (v1.9: no Package or Extra time; times are the ones the shortest package fits, and the booking drawer checks the chosen package's real length): either **Appointments · upcoming pending** (Pending bookings from today on, earliest first; click one for its details: Mark completed, Edit, Reschedule, Cancel, slip, Copy message) or, once a day is picked, that day's free times (`SlotChipBoard`) with **Book this time**, **Copy free times** and **← Back to appointments**.
- **Refresh:** after every save, cancel, completion or reschedule, on F5, and every 60 seconds while the Dashboard is shown and no drawer is open.

### 6.5A Availability Calendar (adviser's recommendation) ★
**Purpose:** staff see at a glance which dates and times are free, both when booking and when answering a client's inquiry ("Free ka ba Saturday 3pm?"). It replaces the prototype's plain date/time pickers and its 8-month MonthCalendar.

**Two places it appears**
1. **Dashboard** (v1.7; was the Availability tab): the full-size calendar for checking availability and handling inquiries, next to the upcoming appointments.
2. **Appointment drawer:** a compact version that is the only way to choose the date and time.

**Inputs that drive it:** the selected package + add-ons, which set the session length. Availability is **duration-aware**: a day can be open for a 10-minute Student Promo but full for a 30-minute Family session.

**Design goal (v1.2, client): simple and obvious.** Two steps, read left to right: **1 Pick a day → 2 Pick a time.** No toggles, no per-set lanes, no legend to learn: every state is written in words as well as shown.

**Step 1: Month calendar (custom `AvailabilityMonthControl`)**
- Large day cells. A cell shows a number only on dates the Owner set slots for (v1.9): "5 slots", counting down with each booking until "Full". Other open dates show no number and stay bookable:

| State | Rule | Look (navy and white) |
|---|---|---|
| Open | ≥ 50% of the day's start times still fit | white cell, navy date; "5 slots" if set, else no text |
| Filling up | some fit but < 50% | same as Open (v1.9); the state is named on hover |
| Fully booked | no start time fits | navy-grey cell, struck date, "Full" |
| Closed | closed weekday or closed date | hatched cell, "Closed" (reason on hover) |
| Past | before today | faded, not clickable |

- Today has a gold ring; the selected day is a solid navy cell with white text. ◀ ▶ change month, plus a **Today** button and **Next available day**.

**Step 2: Time list (custom `SlotChipBoard`)**
- Shows **only the times that can be booked** for the chosen day and length, as large buttons every 15 minutes (plus the first time right after each booking), grouped **Morning / Afternoon / Evening**. Taken or too-short times are simply not offered, so staff can't pick a wrong one.
- One line above the list answers the question directly: *"Sat, Dec 12 · Family / Barkada (30 min)"*, plus *"2 slots left"* on a date with set slots.
- Picking a time shows the session it would make, *"2:15 – 2:45 PM"*, and enables **Book this time**.
- An empty day says why ("Closed: Rizal Day" / "Fully booked for 30 min. Next free: Tue, Dec 15") with a button to jump there.

**Actions**
- **Book this time:** opens the Appointment drawer with the date and time pre-filled; the package is chosen there (v1.9). If the time is too short for it, the drawer says so and asks for another.
- **Copy free times:** copies a ready-to-paste message (e.g. *"Available on Sat, Dec 12 for Family/Barkada (30 min): 9:00, 9:35, 1:15, 3:40 PM"*) for Messenger or SMS. This stays within scope because there's no gateway.
- **Next available day:** finds the first date with at least one fitting time.

**How it's computed** (`AvailabilityService` in `LenSync.Core`, unit-tested)
- **One query per month:** `SELECT appointment_id, ref_code, client name, start_at, end_at FROM appointments … WHERE status = 'PENDING' AND start_at < @monthEnd AND end_at > @monthStart`, plus business hours and closed dates. Everything else is calculated in memory, so it responds instantly.
- It uses the **same overlap rule and buffer as the conflict engine** (§6.4), so a time shown as free is always bookable. The final check still runs inside the save transaction to catch a booking made from another PC at the same moment.
- The calendar refreshes automatically after any appointment is saved, cancelled or rescheduled, and when you press F5.

**Acceptance tests**
- Booking 9:00–9:30 with a 5-min buffer means a 30-min session can't start before 9:35.
- A closed date shows as Closed and offers no times.
- A day where only 15-min gaps remain (after buffers) shows **Fully booked** for Family (30 min) and **Filling up** for Birthday Treat (15 min).
- Every offered time, once saved, passes the conflict engine (property-style test across random schedules).

### 6.6 Reports (RDLC, all exportable to PDF, Excel and Word)
1. **Daily Schedule Sheet**: the day's appointments by time. Printed each morning.
2. **Appointment Summary**: by date range and status, with totals.
3. **Service Demand**: bookings per package/add-on and the busiest days and hours (counts only, no Share column since v1.7).
4. **Cancellations**: with reasons, counted (no rate or percentages: v1.5 and v1.7).
5. **Client Directory & History**: one client or all.
6. **Activity Log** (Owner): audit trail by user and date.
7. *(Only if Q1 = yes)* **Quoted Value Summary**: clearly labelled "quoted, not collected".

### 6.7 Settings and administration
- Studio profile (name, address, contact, logo, reference prefix, **terms and conditions for the slip**: v1.7, Owner only, at most 1,500 characters and 12 lines, "Use the standard text" goes back to the built-in text), business hours per weekday, closed dates/holidays, slot step (default 5 min), buffer between sessions (default 5 min), idle-lock minutes, slots per date (Settings → Daily slots; v1.9 removed the every-day limit).
- *(Studio sets removed in v1.2: one studio space. Photographers removed in v1.5: the studio has none.)*
- **Backup/restore:** calls XAMPP's `mysqldump.exe` / `mysql.exe` (path auto-detected; v1.7: no setting). Timestamped `.sql` files. Reminds the owner if there's been no backup in 7 days.
- **Database connection:** `lensync.config` (host, port, db, user). Password stored encrypted with Windows DPAPI. Save and continue checks the connection before saving (no separate Test connection button since 2026-12-17).

---

## 7. Quality plan (mapped to ISO/IEC 25010:2023)

| Characteristic | What we build or do |
|---|---|
| Functional suitability | Conflict engine unit tests (overlap, buffer, hours, closed day, LAN race). A requirement-by-requirement test checklist. |
| Performance efficiency | Indexed queries. Lists load < 1 s with 5,000 appointments (seeded load test). |
| Compatibility | Runs on MariaDB 10.4 (XAMPP) and MySQL 8. Exports to PDF, Excel and Word. Multiple PCs on a LAN. |
| Interaction capability | Visual availability calendar (no typing of dates and times), consistent layout, inline validation messages, keyboard shortcuts, empty-state hints, WCAG-AA contrast, and status shown by text/pattern as well as color (color-blind safe). |
| Reliability | Transactions on all multi-table writes, friendly error screens plus a log file, auto-reconnect, backup/restore. |
| Security | bcrypt, role checks in the service layer (not just hidden buttons), lockout, parameterized SQL only, audit log. |
| Maintainability | Layered solution (§11), consistent naming, XML doc comments, tests. |
| Flexibility | All studio specifics live in settings. Config-file DB host. Installer for Windows 10/11 64-bit. |
| Safety | Confirm before destructive actions, archive instead of delete, backup reminders, no data loss on cancel/reschedule. |

---

## 8. Uniqueness strategy (keeping this separate from your other commission)

### 8.1 Rules
1. **Fresh codebase.** No forms, classes, SQL or images are copied from any other project, including the other commission and this prototype.
2. **Separate everything:** its own folder, its own Git repo, and a repo-level Git author identity. The other project's folder never gets opened in this Claude Code session.
3. **All diagrams get redrawn** in our own style (§1.4).

### 8.2 LenSync's fingerprint
Fill in the right-hand column from your other project and make sure no row matches.

| Aspect | LenSync choice | Other commission (fill in) |
|---|---|---|
| Visual theme | **Navy and white, minimalist (v1.3)**: Ink/Navy `#102A4C`, Charcoal/Navy 700 `#243B5E`, Slate `#5A6B85`, Silver `#97A6BB`, Mist `#E1E7EF`, Snow `#F4F7FB`, White, plus one gold accent (`#E0B455` / deep `#A97A1C`) that marks only "now": the active tab, today and the current time. Meaning is carried by text, icons, weight, outline and pattern, never by color. No viewfinder corner brackets (removed in v1.8). **v1.4 modern finish:** navy gradients, glows, glass chips on navy, rounded corners, soft inputs with a gold focus halo, and light motion; the studio's aperture logo (its orange arc is allowed in the logo only). *(Was "Darkroom" in v1.1, monochrome black/white in v1.2.)* | |
| Headings / body font | **Segoe UI Semibold** / Segoe UI, same as the billing app *(was Bahnschrift in v1.1)* | |
| Navigation | Left sidebar menu (collapsible to icons); details slide in on the right only when something is picked, with Close/Esc (v1.5; was a top strip + always-on inspector) | |
| CRUD pattern | List + slide-in drawer form (no "form above grid") | |
| Icons | Segoe MDL2 Assets glyphs | |
| Signature screens | Duration-aware availability calendar (pick a day → pick a time) + day timeline | |
| Terminology | Appointments · Services · Clients | |
| Status set | Pending/Completed/Cancelled/Rescheduled (v1.7) | |
| Projects | `LenSync.App`, `LenSync.Core`, `LenSync.Tests` | |
| Form naming | `ShellForm`, `LoginForm`; views are `*View` UserControls; drawers are `*Drawer` | |
| Control naming | `txtFullName`, `cboPackage`, `dgvAppointments`, `btnSaveAppt` (camel prefixes) | |
| Data access | Repository classes + MySqlConnector, raw parameterized SQL | |
| DB / tables | `lensync_sms_db`; snake_case plural (`appointments`, `appointment_addons`) | |
| Primary keys | `<entity>_id INT UNSIGNED AUTO_INCREMENT` | |
| Reference code | `LS-YYMM-####` | |
| Reports | RDLC | |
| Password hashing | BCrypt.Net-Next | |

### 8.3 Metadata hygiene (before every hand-off)
- `AssemblyInfo.vb`: Company/Product/Copyright set to **the client's names only**.
- Release builds with `DebugType=none` (or `embedded`) so no `C:\Users\<you>\…` PDB paths end up inside the `.exe`.
- In the Word/PDF docs you hand over, clear Author/Last-modified-by (*File → Info → Inspect Document*), and don't paste images with alt-text containing local paths.
- Use a Git `user.name`/`user.email` for this repo that matches what you've agreed with the client (`git config --local`).
- Screenshots should show sample data from this studio only.

---

## 9. Phase 1: Design Pack for client approval (before coding)

**Deliverables** (one review package):
1. **Style guide:** colors, type, spacing, buttons, inputs, tables, status pills, drawer.
2. **High-fidelity mockups** of every screen in §5, as a clickable HTML prototype that matches what WinForms can render. The **Availability Calendar** (§6.5A) gets the most detail: all 5 day states, the slot chips, the per-set timeline toggle, and the drawer's compact version. It's the adviser's recommendation, so the client should see it working.
3. **System architecture diagram:** layers, LAN topology, XAMPP.
4. **ERD + data dictionary** (§12).
5. **Use-case diagram** (Owner and Staff actors, full appointment lifecycle).
6. **Flowcharts:** login/setup, booking with conflict check, status lifecycle.
7. **Context diagram / DFD level 0–1** (common in AIS theses).
8. A one-page **list of changes from the prototype**, drawn from §1.1, so the client sees why things changed.

**Exit criteria:** the client signs off on the screens and answers Q1–Q7. After that, layout changes become change requests.

---

## 10. Build sprints (Agile, as the thesis describes)

| Sprint | Scope | Demo at end |
|---|---|---|
| **S1 Foundation** | Solution and projects, NuGet packages, `schema.sql` + `seed.sql`, config + connection test, theme kit (buttons, inputs, grid style, pills, drawer, toast), setup wizard, login, shell navigation | Fresh install → setup → login → empty shell |
| **S2 Master data** | Clients (with duplicate guard, archive, profile inspector), Services (packages + add-ons), Business hours and closed dates | Full client and service management |
| **S3 Scheduling core** | Conflict engine + `AvailabilityService` + unit tests, **AvailabilityMonthControl + time list** (embedded in the appointment drawer), status workflow + log, reschedule linking, reference codes | Pick a date and time visually and book it; overlaps are blocked; cancel and reschedule |
| **S4 Front desk** | **Availability view** (full size, copy free times, next available day), Today board (timeline, KPIs, copy message), bookings calendar month/week, appointment slip | A realistic day run-through, including answering a client inquiry |
| **S5 Reports & admin** | 6 RDLC reports + export, audit log, staff management, backup/restore, idle lock | Owner workflow end to end |
| **S6 Hardening** | ISO 25010:2023 test checklist, 5k-row load test, LAN two-PC test, installer, user manual, admin guide | Release candidate |

Fix the length of each sprint once Q7 (the defense date) is answered.

---

## 11. Architecture

```
LenSync.sln (.NET Framework 4.8, VB.NET, VS 2022)
├─ LenSync.App      WinForms UI
│   ├─ Shell/       ShellForm, LoginForm, SetupWizardForm, ConnectionForm,
│   │               ChangePasswordForm, BrandPanel (pre-login left panel)
│   ├─ Views/       TodayView, AvailabilityView, CalendarView, AppointmentsView,
│   │               ClientsView, ServicesView, ReportsView, SettingsView
│   ├─ Drawers/     AppointmentDrawer, ClientDrawer, PackageDrawer, ...
│   ├─ Kit/         owner-drawn controls (LsButton, LsInput, LsPill, LsCard,
│   │               LsDrawer, LsToast, LsDialog, LsSideNav, LsSteps, LsHoursRow,
│   │               LsStatCard, TimelineControl, MonthGridControl, AvailabilityMonthControl,
│   │               SlotChipBoard), Theme.vb, Glyphs.vb
│   └─ Reports/     *.rdlc + ReportHost (bind/export) + SlipReport + SlipPreviewDialog
├─ LenSync.Core     no UI references
│   ├─ Models/      Client, Package, Addon, StudioSet, Appointment, ...
│   ├─ Data/        Db.vb (MySqlConnector), *Repository.vb, schema.sql, seed.sql
│   ├─ Services/    AuthService, SchedulingService (conflict check),
│   │               AvailabilityService (day states + free slots, same rules),
│   │               FrontDeskService (KPIs, timelines, calendar counts, confirmations, slip),
│   │               StaffService (accounts, temporary passwords),
│   │               AppointmentService, ReportService, BackupService, AuditService
│   └─ Common/      Result(Of T), Validators (PH mobile, email), Clock (testable time)
└─ LenSync.Tests    MSTest: SchedulingService, validators, status transitions
```

**Rules:** UI → Services → Repositories → DB (no SQL in forms). All SQL is parameterized. Every multi-table write runs in a transaction. Dates are stored as local studio time (`DATETIME`); the `Clock` abstraction keeps tests deterministic.

**NuGet packages:** `MySqlConnector`, `BCrypt.Net-Next`, `Microsoft.ReportingServices.ReportViewerControl.Winforms`, `MSTest.TestFramework`/`MSTest.TestAdapter`.

**Deployment:** XAMPP on the "server" PC (MariaDB service only; Apache isn't needed). Run `schema.sql`. Install LenSync on each PC and point `lensync.config` to the server's IP. Create a MariaDB user `lensync_app` with privileges on `lensync_sms_db` only (not `root`).

---

## 12. Database design (`lensync_sms_db`, InnoDB, utf8mb4)

```
studio_profile        (profile_id PK=1, studio_name, address, contact_no, email, logo MEDIUMBLOB,
                       ref_prefix 'LS', slot_step_min 5, buffer_min 5, idle_lock_min 15,
                       max_sessions_per_day NULL [v1.6], terms_text TEXT NULL [v1.7: NULL = standard terms],
                       last_backup_at NULL, updated_at)
business_hours        (weekday 1-7 PK [ISO: 1 = Monday], opens_at TIME, closes_at TIME, is_closed)
closed_dates          (closed_date PK, reason)
users                 (user_id PK, full_name, email NULL [v1.4], username UQ, password_hash, role ENUM('OWNER','STAFF'),
                       is_active, must_change_pw, failed_attempts, locked_until, last_login_at,
                       created_at, updated_at)
clients               (client_id PK, full_name, mobile_no IDX, email, social_handle, notes,
                       is_archived, created_by FK users, created_at, updated_at)
packages              (package_id PK, name UQ, category, base_price DECIMAL(10,2), duration_min,
                       pax_included, pax_max NULL, backdrops_included, prints_included, enhanced_photos [v1.7],
                       raw_softcopy [v1.7], description, photo MEDIUMBLOB NULL [v1.7], is_active)
addons                (addon_id PK, name UQ, unit_label, price DECIMAL(10,2), extra_min, is_active)
appointments          (appointment_id PK, ref_code UQ, client_id FK, package_id FK,
                       pax_count, start_at DATETIME, end_at DATETIME,
                       status ENUM('PENDING','COMPLETED',
                                   'CANCELLED','RESCHEDULED'),
                       quoted_total DECIMAL(10,2), notes, cancel_reason,
                       rescheduled_from_id FK appointments NULL,
                       created_by FK, created_at, updated_at)
                       IDX (start_at), IDX (status, start_at), IDX (client_id)
appointment_addons    (appointment_id FK, addon_id FK, qty, unit_price, extra_min — PK(appointment_id, addon_id))
appointment_status_log(log_id PK, appointment_id FK, from_status NULL, to_status, remark, changed_by FK, changed_at)
audit_log             (audit_id PK, user_id FK NULL, action, entity, entity_id, details TEXT, created_at)
ref_counters          (yymm CHAR(4) PK, last_no INT UNSIGNED)   -- locked FOR UPDATE when a code is issued
password_resets       (code_id PK, user_id FK, code_hash CHAR(60), expires_at, attempts, used_at NULL,
                       created_at)                                -- v1.4: emailed reset codes, BCrypt hash only
day_limits            (limit_date PK, max_sessions, note)            -- v1.6: overrides max_sessions_per_day for one date
```

`utf8mb4_unicode_ci` on the database and every table (exists on both MariaDB 10.4 and MySQL 8). Every connection sets a strict session `sql_mode` so XAMPP behaves like MySQL 8. The exact DDL is `database/schema.sql` (embedded into LenSync.Core).

Prices and minutes are **snapshotted** into `appointments` and `appointment_addons`, so later price changes don't rewrite history.

---

## 13. Risks

| Risk | Mitigation |
|---|---|
| The client insists on web/client self-booking | Out of the VB.NET scope. Raise it at Q2, before design. |
| Two PCs book the same slot at once | Row lock + recheck inside the transaction (§6.4), tested in S6. |
| RDLC designer missing in VS 2022 | Install the "Microsoft RDLC Report Designer" extension in S1 and verify on day 1. |
| XAMPP MariaDB stops (port 3306 conflict) | The connection screen opens with a clear message, plus an admin-guide section. |
| Scope creep into billing | Q1 answered in writing. Anything else goes to a change request. |

---

## 14. Decision log

| Date | Decision | Source |
|---|---|---|
| 2026-11-30 | Add a visual date and time availability calendar (Availability view + drawer picker). Free-typed date/time inputs removed. | Thesis adviser's recommendation |
| 2026-12-01 | The Phase 1 Design Pack lives in `/design` inside this repo (answers VERIFY Q19). Its open assumptions are listed in `design/README.md` and stay proposals until the client signs off. | Developer |
| 2026-12-01 | Per-set timeline changed from horizontal lanes to vertical set columns. A 10-hour day in a ~500 px lane left every session as an unlabelled sliver. Columns give each booking a readable label and mark free windows as "fits" vs "too short" using the same `fits()` rule as the chips. | Design review of the prototype |
| 2026-12-01 | Week view: 1.6 px/min (was 0.95), a Set A / Set B sub-header under each date instead of a footer note, closed days collapsed to a narrow strip, a "now" line, click-to-book on empty space and click a day name to list it. Narrow day columns show the client name only (time comes from the grid). | Design review of the prototype |
| 2026-12-01 | **No studio sets.** The studio has one shooting space: no Set A / Set B in the UI, no `studio_sets` table, no `set_id` on appointments. The conflict check covers all active appointments and the booking transaction locks the single `studio_profile` row. Supersedes the per-set timeline entry above. | Client revision (v1.2) |
| 2026-12-01 | **Simpler availability picker:** two steps, pick a day → pick a time. The time list offers only bookable times; per-set timeline toggle and "Any set" removed; every day state is written in words. | Client revision (v1.2) |
| 2026-12-01 | **"No-show" status removed.** A client who doesn't arrive is Cancelled with a reason. The KPI becomes cancellation rate; report 4 becomes Cancellations. | Client revision (v1.2) |
| 2026-12-01 | **Monochrome theme** matching the studio's LenSync billing app (same company): its black/white/grey tokens, Segoe UI only, viewfinder corner brackets, filled vs outlined black pills. Replaces "Darkroom" and Bahnschrift. Only that app's theme was looked at; no code or assets were copied. CLAUDE.md's "never read outside this folder" rule now allows that one reference. | Client revision (v1.2) |
| 2026-12-01 | **Full window:** every main window (connection, setup, login, shell) opens maximized, with content centered so it reads well from 1280×720 up. | Client revision (v1.2) |
| 2026-12-01 | Sprint 1 technical choices (answers VERIFY Q5, Q6, Q17 and S1–S13 by default): classic `.vbproj` for App/Core with `PackageReference`; SDK-style MSTest project; MySqlConnector 2.4.0, BCrypt.Net-Next 4.2.0, MSTest 3.x; ReportViewer added in S4 when the first report is built. ISO weekdays (1 = Mon). `lensync.config` in `%ProgramData%\LenSync`, password DPAPI **LocalMachine** + entropy. The connection screen can create the tables from the embedded `schema.sql` + `seed.sql` when the database is empty; running the scripts by hand still works. Password rule: at least 8 characters with a letter and a digit. | Developer (Sprint 1) |
| 2026-12-01 | **Database renamed to `lensync_sms_db`** (was `lensync_db`). The studio's LenSync billing app already uses `lensync_db` on the same XAMPP, with its own `users`, `packages` and `addons` tables. The connection screen now refuses to create tables in a database that holds another app's tables. | Developer, found while running on the dev PC |
| 2026-12-01 | **Sprint 2 choices.** Settings has Studio profile · Hours & closed dates · Photographers · My account (no Studio sets tab: v1.2 has one space; Staff and Backup tabs come in S5). Staff see Services and Settings read-only, and the services refuse changes too. A mobile number already on file is reported while typing and on Save; staff can still save it as a different person after confirming. Package and add-on minutes use 5-minute steps; `pax_max` blank means "same as included". Closed dates can't be in the past, and removing one deletes the row (it's a calendar setting, not a record). The logo is shrunk to fit 256 × 256 PNG (≤ 512 KB). Closed dates are picked with the kit's own `LsDatePicker`. Appointment times still come only from the availability calendar. | Developer (Sprint 2) |
| 2026-12-01 | **Sprint 3 scheduling rules** (answers VERIFY C4, C7, C8, Q9–Q14 and the §1.2 gaps by default; design/README.md assumptions 1–6, 8 made final for v1.2). **One rule:** `ScheduleRules.Check` decides every start time; `AvailabilityService` offers a time only when it passes, and `SchedulingService` runs the same call inside the save transaction after `SELECT … FOR UPDATE` on the single `studio_profile` row (there is no studio-sets row in v1.2). A random-schedule test proves offered ⇔ bookable. **Grid:** start times are on the slot step counted from midnight; "past" is *now* rounded down to the step (a walk-in at 10:03 can take 10:00). **Hours:** the buffer applies between sessions only; a session may start at opening and end exactly at closing. **Chips:** every quarter hour plus the first free time of each free window; Morning < 12:00 PM ≤ Afternoon < 5:00 PM ≤ Evening. **Day states:** Open when at least half of the day's possible grid starts still fit; today after its last possible start shows as past ("Day over"). Test 3's "15-minute gaps" are gaps after buffers (25 raw minutes). **Workflow:** Pending → Confirmed / Cancelled / Rescheduled; Confirmed → Checked-in (from the session's day on) / Cancelled / Rescheduled; Checked-in → Completed; the rest are final. Cancel needs a reason (quick picks include "Did not arrive"). **Reschedule:** Pending or Confirmed only; books a new appointment with a **new ref code**, `rescheduled_from_id` pointing back, the old one set to Rescheduled in the same transaction; the client stays, package and add-ons may change, and the old booking's own time counts as free. **Edit:** Pending or Confirmed; package, add-ons, people, photographer and notes; the client and time stay (moving = Reschedule). Prices and minutes are re-read only when the package or add-ons change; a longer session is re-checked under the lock. **Ref codes:** `<prefix>-<YYMM of the booking date>-####` from `ref_counters`, issued inside the locked transaction; a refused booking uses no number. **Pax:** a hint when people exceed the package, never forced. The Appointments list leaves out the quoted amount (it's in the inspector as "not collected"). The kit keeps the names `AvailabilityMonthControl` and `SlotChipBoard` from CLAUDE.md (VERIFY C1) and adds `LsQtyList` (add-on quantities) and `LsLookup` (client type-ahead). | Developer (Sprint 3) |
| 2026-12-02 | **Sprint 4 front desk choices.** *v1.2 kept:* the request for a "per-set timeline toggle" and a "TimelineControl per set" was superseded by the one-studio decision above, so Today and the week view draw **one column per day**. **Timelines** show Pending, Confirmed, Checked-in and Completed sessions; Cancelled and Rescheduled ones free their time and aren't drawn. Status is told by outline (Pending), solid black (Confirmed), black with hatching (Checked-in), grey (Completed), plus the glyph and the status in words. Week view uses 1.6 px/min and scrolls; Today stretches to fit and opens scrolled to "now". **KPIs:** today's sessions (the four statuses above); pending confirmations = Pending today and tomorrow; this week = ISO week Mon–Sun; cancellation rate = Cancelled ÷ all appointments due in the last 30 days including today, leaving out Rescheduled rows (their replacement is counted). **Calendar busy level** = booked minutes ÷ opening minutes: under 25 / 50 / 75 % and above → 1–4, shown as a grey shade *and* a four-step bar. Counts come from one GROUP BY query per month (`DayTotals`). **Confirmation message:** "Hi {first name}! This is {studio}. We have your {package} session on {ddd, MMM d} at {h:mm tt} (reference {code}). Please reply YES to confirm. Kindly arrive 10 minutes early. Thank you!" No contact details or amounts. **Slip:** A5 portrait, 1.2 cm margins, hand-written RDLC (no designer needed) rendered with ReportViewer 150.1652.0 (+ `Microsoft.SqlServer.Types` 14.0.1016.290 pinned); studio header and logo (LenSync's aperture mark when the studio has none), code, status, client, mobile, date, time, package, add-ons, people, photographer, notes, reminders. No amounts and no set. Preview in a kit-styled dialog with Print (Windows print dialog, A5 paper when the printer has it) and Save as PDF; offered for every booking that isn't Cancelled or Rescheduled. **Availability view:** package plus an "Extra time" choice (add-ons that add minutes); Book this time opens the drawer over the view with day, time, package and that add-on filled in; the inspector lists what's already booked that day. **Refresh:** every booking, status change, hours, closed-date or buffer change tells the other open views to reload (a hidden view reloads when shown); Today also reloads every 5 minutes and after midnight. **Keys:** Ctrl+N books from Today, Calendar and Availability in place (other modules switch to Appointments); Ctrl+F focuses the current search, or Appointments' search where there is none; Esc closes the top drawer wherever the focus is. | Developer (Sprint 4) |
| 2026-12-02 | **Sprint 5 reports and admin choices.** *Q1 is still unanswered*, so the Quoted Value Summary (report 7) is **not built** and no report shows money. **Reports:** six RDLC layouts in `LenSync.App/Reports` (A4; Client Directory and Activity Log landscape), one shared look (studio caption, title, rule; subtitle; grey summary box; monochrome tables whose header repeats on each page; "Printed … by …" and "Page X of Y" footer), shown in the WinForms ReportViewer with its toolbar hidden and the kit's own buttons; Print, and export to PDF (.pdf), Excel (.xlsx) and Word (.docx) — answers VERIFY C3. Exports are written to the audit log. Daily Schedule lists Pending/Confirmed/Checked-in/Completed by time with add-ons and notes, and counts cancellations without listing them. Service Demand counts sessions that happened or are still booked (cancelled and rescheduled left out); "busiest hour" is by start hour. Cancellations use the same rate as the Today KPI. Client Directory: all clients (optionally archived ones) or one client with full history. Activity Log: Owner only, checked in `ReportService` as well as hidden in the UI; capped at 5,000 rows per run. **Staff (Owner only):** create with a random temporary password (four letters, a dash, four digits; no look-alike characters), shown once with a Copy button and stored only as a hash; must change at first sign-in. Edit name and role (username fixed). Reset password = new temporary password + unlock. Turn off / on, never delete. Guards: the studio keeps at least one active Owner; nobody turns off or demotes their own account; the Owner resets their own password through My account. A second Owner account is the recovery path for a forgotten Owner password (VERIFY Q18). **Backup (Owner only, on the XAMPP PC, VERIFY R13/Q16):** XAMPP's `mysqldump.exe` / `mysql.exe` found at `C:\xampp\mysql\bin` or a chosen folder; the password goes in a temporary `--defaults-extra-file` deleted straight after, never on the command line; files `lensync_sms_db_YYYY-MM-DD_HHmm.sql` in `Documents\LenSync Backups` (changeable); a dump only counts when it ends with "-- Dump completed", then `studio_profile.last_backup_at` is set. Restore refuses files that aren't LenSync dumps (must create studio_profile, users, clients, appointments, audit_log) or are incomplete, saves a `_before-restore` backup first (no restore if that fails), then signs the Owner out. Per-PC folders are saved in a `<backup>` element of `lensync.config`. Reminder: the Owner is asked at sign-in when there has been no backup for 7 days or ever. **Idle lock:** the studio profile's minutes (5–60); any key, click, wheel or real mouse move counts as activity; the lock covers the shell and opens only with the signed-in user's password; five wrong tries or "Sign out instead" end the session; Ctrl+L, the account drawer and My account lock on demand; it waits while another dialog (print, save) is open. Lock and unlock are audited. | Developer (Sprint 5) |
| 2026-12-02 | **One front door with the billing app.** At the client's request, the sign-in screen now matches the studio's LenSync billing app: ink brand panel with lens rings that settle in, viewfinder frame, corner captions, the lens-in-brackets mark and spaced LENSYNC wordmark, studio name and address; "LOG IN / Welcome back" form with Caps Lock hint, Log in and Forgot password? (which tells staff to ask the Owner for a reset; no email in scope). It was rebuilt with this app's kit from a reading of the billing app's screen; no code or assets were copied (CLAUDE.md updated). Connection settings stays as a small link at the top right. | Client request (Sprint 5) |
| 2026-12-02 | **Navy and white theme (v1.3).** The client asked for navy blue and white, minimalist. Only the palette in `Kit/Theme.vb` changed: Ink → navy `#102A4C`, Charcoal → navy 700 `#243B5E`, and the greys became cool navy-greys (Slate `#5A6B85`, Silver `#97A6BB`, Mist `#E1E7EF`, Snow `#F4F7FB`); hover, press and on-navy shades follow. Token names stay as roles, so no control, view or rule changed. Card shadows are navy-tinted, the brand panel's film strip and footer use navy shades, and the six RDLC reports plus the slip use the same values. Contrast stays at WCAG AA or better (navy on white 14.4:1, body 11.2:1, secondary 5.4:1, muted text on navy 7.4:1). Status is still told by text, glyph, outline/fill and hatching, never by color. **Effect on the billing-app match:** the sign-in screen keeps the layout it shares with the billing app, but the colors now differ unless that app gets the same palette (outside this repo). Supersedes the color part of the v1.2 monochrome entry. | Client revision (v1.3) |
| 2026-12-02 | **One accent color: gold.** After seeing navy and white the client found it plain and asked for one more color. Gold ("golden hour", the classic pair for navy) was added as `Theme.Gold #E0B455` (on navy, or as a fill behind navy text: 7.4:1) and `Theme.GoldDeep #A97A1C` (rings and lines on white: 3.8:1, above the 3:1 needed for graphics). It has **one meaning, "where you are now"**: the active top-strip tab's viewfinder brackets, today's ring in the availability calendar, bookings calendar and date picker, the timeline's "now" line and time pill, today's date pill in the timeline header, and the brackets of the sign-in lens mark. It is never used for a status, body text or a button, so the status rules and the color-blind safety above are unchanged. Reports stay navy only (print-friendly). | Client revision (v1.3) |
| 2026-12-02 | **Color balance 50 % white · 35 % navy · 15 % gold** (client: the gold was too small to notice). *Navy:* the top strip is the deepest navy (`InkPressed`), every page gets a navy title band (white title, muted subtitle) with a 3 px gold rule under it, drawers get the same band, table headers are navy with white caps, the Today KPI cards are navy, and the status bar is navy. *Gold* now means **focus**: primary buttons are gold with navy text (hover/press shades `#E9C677` / `#C99A3A`), the active tab has gold brackets plus a gold bar, the chosen day in the availability calendar and the chosen time chip are gold with navy text, the KPI icons are gold (filled = needs attention, outlined = normal, so meaning still isn't color-only), the user's initials disc and the "connected" dot are gold, and the current setup step is gold. White stays for every work area (lists, forms, calendars, inspector). The body starts 16 px under the title band. Supersedes "gold = now only" above. | Client revision (v1.3) |
| 2026-12-02 | **Sample data for reviews:** `tools/seed-sample-data.ps1` loads 46 invented clients (one archived) and about 320 appointments (it also added 3 photographers until v1.5) from five weeks back to four weeks ahead into an *empty* database, following the booking rules (hours, step, buffer, no overlaps, statuses vs. now, status log, ref codes, snapshots) with one packed Saturday. It refuses to run on a database that has clients or appointments. Demo use only; not shipped. | Developer |
| 2026-12-07 | **Modern UI (v1.4).** The client found the look dated and unfriendly to first-time users and asked for a modern, higher-quality feel with some motion. Same palette, layout and rules; the kit gains navy gradients (`InkDeep → Ink → InkLift`), soft glows, frosted "glass" chips on navy, rounded corners (radii 10/14/18), softer shadows, soft-filled inputs with a gold focus halo, row hover and a gold selection bar in grids, and motion (hover fades, a sliding gold tab indicator, title fade-and-rise, KPI count-up, toast slide, dialog rise, staggered sign-in intro). Pop-ups (dialogs, toasts, password cards) get rounded window corners (native on Windows 11, a rounded region elsewhere). **Sign-in mirrors the billing app's new login** (`..\LenSyncAccounting`, read for its look only, rebuilt with this app's kit and our navy/white/gold): brand panel left with headline, three feature rows and a studio card; "Welcome back" form right with Remember me (saves only the username, per PC) and Forgot password. No public sign-up: accounts still come from the Owner. **Logo:** the studio's aperture logo (black blades, orange arc) replaces the drawn mark everywhere (`Assets\logo.png`, `Assets\lensync.ico` as the app icon). Its orange arc is allowed as part of the brand logo only; the palette still has no other hues. On navy the logo sits on a white disc. | Client revision (v1.4) |
| 2026-12-07 | **Forgot password by email (v1.4, scope change).** The client asked for self-service password resets by email. *Exception to "no email gateways":* LenSync emails only reset codes, only to staff accounts, through the studio's own Gmail account; clients are never emailed. **Setup:** Settings → Email (Owner only): Gmail address, sender name and a Google app password (16 letters; needs 2-Step Verification), with Send test email and Turn off. Kept **per PC** in `lensync.config`, app password DPAPI-encrypted like the database password, so each PC where people sign in is set up once. SMTP `smtp.gmail.com:587` with STARTTLS (`System.Net.Mail`, no new package). **Accounts:** optional `users.email`, set by the Owner in Staff or by the person in My account. **Codes:** 6 digits from a secure generator, BCrypt-hashed in `password_resets` (never stored, logged or audited in plain text); valid 10 minutes, once; a newer code retires older ones; 5 wrong tries block the code; one code per minute and 5 per hour per account; a failed send leaves no code. The new password is checked before the code, so typos don't use a try. A reset clears the lock and the forced-change flag. Unknown usernames, accounts without email and turned-off accounts get the same message. Without email set up, Forgot password? still says "ask the Owner". This also lets the Owner recover their own account. **Upgrade:** a v1.3 database gets the column and table automatically at start-up (`SchemaRepository.Upgrade`; MySQL 8 has no `ADD COLUMN IF NOT EXISTS`, so it checks `information_schema`); if the database user can't ALTER, the connection screen offers Create tables. Update every PC together: an older LenSync sees `password_resets` as another app's table. | Client request (v1.4) |
| 2026-12-01 | The HTML prototype in `/design` still shows the v1.1 look (Darkroom colors, Set A/B, No-show). The WinForms build follows v1.2; the prototype gets refreshed only if the client needs to re-approve screens. | Developer |
| 2026-12-09 | **Sidebar navigation (v1.5).** The modules move from the top strip to a navy sidebar docked left across the full height (`Kit/LsSideNav`, replaces `LsNavStrip`): brand at the top, full-width rows with glyph and name (hover lift, hand cursor; the active row has a glass fill, gold glyph, viewfinder brackets and a gold bar on its left edge that glides between rows), the signed-in user at the foot (opens My account), and a "Collapse menu" row that shrinks it to glyphs only (names in a navy tooltip). Windows narrower than 1360 px start collapsed until the user chooses. No top strip remains: each page's navy title band already shows the page title. Same modules, order, `Ctrl+1…8`, `Ctrl+N/F/L`, F5 and Esc. Both roles see every module (each enforces its own permissions in the services); `SetItemVisible` hides a module per role if one is ever role-only. | Client revision (v1.5) |
| 2026-12-09 | **No photographers (v1.5).** The studio has no photographers. Removed from the booking drawer (People now spans the column), inspector, slip, Daily Schedule report, validation, INSERT/UPDATE/SELECT, the Settings → Photographers tab and its drawer, and the sample-data script. **Database:** new installs have no `photographers` table or `appointments.photographer_id`. Existing databases keep them, unused, until `database/migrations/002_v1.5_remove_photographers.sql` is run by hand (drops the foreign key, then the index, the column and the table; appointments are kept, only the names put on bookings are lost). v1.5 works with or without the migration: `SqlScripts.LegacyTables` keeps an unmigrated `photographers` table from being taken for another app's. Scheduling never used photographers (one studio space), so the conflict check is unchanged. Supersedes Q3's "photographers are optional resources". | Client revision (v1.5) |
| 2026-12-09 | **Cancellations as a count, not a rate (v1.5).** The Today KPI is "Cancelled": the number of Cancelled appointments due in the last 30 days (today included), from the same per-day status totals. The Cancellations report's summary reads "N Cancelled" for its date range, and its reasons table drops the Share column (count only). Supersedes the "cancellation rate" KPI of the v1.2 and Sprint 4 entries. | Client revision (v1.5) |
| 2026-12-07 | Settings pages center their cards on wide windows and scroll with the kit's thin `LsScrollBar` (no grey Windows bar). The status bar drops its left side (connected dot, server/database, studio name); it shows only shortcuts and the date/time. | Client feedback |
| 2026-12-09 | **No always-on right panel on any screen (v1.5).** Client: the panel was unnecessary. Every body uses the full width. Details (appointment, client, package/add-on) appear on the right only after clicking a row or session, with **Close** or Esc to hide them (`ModuleView.UseDetailPanel/OpenDetail/CloseDetail`). Removed outright: the default "Details" hint, Availability's day agenda, Settings' help text. Reports picks its report in a **Report** field at the start of the options row, and the page subtitle describes the chosen report. | Client review |
| 2026-12-09 | **Today board without the Needs confirmation panel (v1.5).** Client found it unnecessary. Today opens with no inspector so the timeline gets the full width; clicking a session slides its details in (Confirm, Copy message, slip) with Close/Esc. The Pending KPI is no longer clickable. `FrontDeskService.NeedsConfirmation` stays for the KPI's rule and tests. The sidebar wordmark now fits its tracking to the sidebar width so it never runs under the title band. | Client review |
| 2026-12-10 | **Clear save feedback for exports and slip PDFs.** On a client Windows 10 laptop staff couldn't tell where exported files went (the 3-second toast was missed). A successful report export or slip "Save as PDF" now shows a success box that stays until closed, naming the file and folder (long folders shortened), with **Show in folder** (Explorer, file selected) and **Done** (`Reports/SaveFeedback`, `LsDialog.SuccessChoice`; a success box with two buttons doesn't auto-close). Failed saves explain the cause in plain English: folder blocked by Windows/antivirus (Controlled folder access), file open in another program, drive full or not ready, folder missing, path too long, or the file couldn't be built. If the activity-log entry fails after the file is written, the user still sees "saved" and the failure is only logged. | Client feedback |
| 2026-12-10 | **Daily session limit (v1.6).** The Owner sets how many sessions the studio takes a day: an every-day limit (`studio_profile.max_sessions_per_day`, blank = no limit) and limits for single dates (`day_limits`, which override the every-day one), 1–50, in Settings → **Daily limits** (Owner only, checked in `StudioService`; changes are audited). The limit is part of the one rule: `ScheduleRules.Check` refuses a start time on a day that already has that many active sessions (the booking being edited or rescheduled doesn't count), so the calendar shows the day as "Full (limit)" and the save refuses it under the same `FOR UPDATE` lock. The calendar's count was free *start times*, not clients, so it now reads "12 open times" (short "12 open"); the tooltip and time board say "Daily limit reached (x of N)". Older databases get the column and table at start-up (`SqlScripts` upgrade lists) or by hand with `database/migrations/003_v1.6_daily_limits.sql`. | Client request (v1.6) |
| 2026-12-10 | **Custom title bar (v1.6).** The shell, sign-in and connection windows drop the Windows caption (`Kit/BorderlessWindow`) and draw their own minimize / maximize-restore / close buttons (`Kit/LsWindowButtons`, Segoe MDL2 glyphs) on the page's navy title band (on white for sign-in and connection). Kept: snap, edge resizing (6 px band, also over child controls), drag and double-click on the band or sidebar logo, taskbar-aware maximize, drop shadow and Windows 11 rounded corners, Alt+Space menu. Drawers start below the buttons. Close on the shell asks before exiting unless the user signed out. **Exception to "no other hues":** the close button turns Windows red `#E81123` (pressed `#B50E1C`) on hover only, the platform convention users expect; it never carries meaning on its own (the × glyph does). All Win32 declarations now live in `Kit/NativeMethods.vb`. | Client request (v1.6) |
| 2026-12-10 | **Four statuses (v1.7, phase 1).** The client dropped the Confirm and Check-in steps: appointments are **Pending, Completed, Cancelled or Rescheduled**. Workflow: Pending → Completed (**Mark completed**, from the session's day on, asks first because it is final) / Cancelled (with a reason) / Rescheduled; the other three are final. Only Pending holds time, so the conflict check, availability, daily limit and client "upcoming" count use Pending only. The inspector's main button is "Mark completed"; Copy message (the reminder text) shows for Pending; the Appointments status filter starts on "Pending (not finished)"; the Today KPI reads "Pending sessions"; the Daily Schedule summary reads "N pending". The timeline and pills keep Pending = outline and Completed = grey. **Database:** `appointments.status` and both `appointment_status_log` columns narrow to the four values. Existing CONFIRMED and CHECKED_IN rows become PENDING first (nothing is deleted); a log row that recorded a Confirm or Check-in keeps it in its remark ("Confirmed (before v1.7)"). The app does this at start-up (`SchemaRepository.Upgrade`, detected from information_schema's COLUMN_TYPE via `SqlScripts.UpgradeEnums`), or by hand with `database/migrations/004_v1.7_four_statuses.sql`. `StatusCodes.FromDb` still reads the old codes as Pending, so an old backup or unmigrated database still opens. Old activity-log rows still read "Appointment confirmed / checked in". Supersedes the Confirm/Check-in parts of §6.4 and the Sprint 3–4 entries. | Client revision (v1.7) |
| 2026-12-10 | **Quick fixes (v1.7, phase 2).** *Wording:* "Turn off / Turn on" becomes **Deactivate / Activate** for staff accounts (buttons, confirm boxes, list status "Deactivated", sign-in and service messages), emailed reset codes (Settings → Email) and services (list and detail status "Deactivated", "Show deactivated"). Google's own "Turn on 2-Step Verification" keeps Google's words. *Dates:* the Appointments list's Date column shows the full date ("Sat, December 12, 2026"; column widened to 196 px minimum); `AppointmentService.Moment` and the drawer's picked time, the picked-time card, the time board's heading and "Next free day", the scheduling rule messages, the copy-free-times text and the reminder message carry the year (`ddd, MMM d, yyyy`). Calendar cells and timeline tooltips stay short. *Reports:* no percentages anywhere: the Share column is removed from the Appointment Summary (status totals) and from all four Service Demand tables (the width goes to the first column); `CountRow.ShareText` and `ReportService.Share` are gone; Daily Schedule's summary reads "N pending". *Backup:* only two actions, **Back up now** and **Restore**. The XAMPP folder and backup folder buttons and Open folder are removed; a finished backup shows the saved-file box with **Show in folder** (`SaveFeedback`). One Restore button restores the selected backup, or opens a file picker when none is selected ("Restore from a file…"). XAMPP's tools are found by themselves: a folder saved by an older version, `C:\xampp`, `\xampp` on every fixed drive, then the folder of the running `mysqld`/`mariadbd`. A backup folder chosen before v1.7 is still used; otherwise `Documents\LenSync Backups`. *Sidebar:* Clients comes before Appointments (Ctrl+1…8 follow the order). *Booking drawer:* no "Add a new client" link or client drawer inside it; a search with no match says "No client matches … Add them first in Clients." and the service asks to "Choose a client. New clients are added in Clients first." | Client revision (v1.7) |
| 2026-12-10 | **Clients: visits and the session count (v1.7, phase 3).** *Bug:* a client showed "0 sessions" right after being booked. Cause: both the Clients list query and the profile query (`ClientRepository.Search` / `GetProfile`) counted `status = 'COMPLETED'` only, so every Pending booking was left out (the views did reload after a booking; the count itself was wrong). *Fix:* **Sessions = Pending + Completed** in the list and the profile; Cancelled and Rescheduled are not sessions. The inspector's tiles are **Sessions · Completed · Cancelled**, with "N upcoming sessions (pending)" under them. *Visits:* "Last visit" is gone from the inspector; a **Visits** list shows every Completed session, newest first (date with year, time range, package), above the History list. Both lists scroll with the mouse wheel (thin thumb on the right). The Clients list keeps its Last visit column. A real-server test books one session and checks the count is 1, then completes and cancels others. | Client revision (v1.7) |
| 2026-12-10 | **Dashboard with the calendar (v1.7, phase 4).** "Today" becomes **Dashboard** (`Views/DashboardView.vb`, sidebar glyph Home, first module) and the separate **Availability** and **Calendar** modules are removed (sidebar, `ShellForm.CreateView`, vbproj; `TodayView`, `AvailabilityView`, `CalendarView` deleted, and the `TimelineControl` / `MonthGridControl` kit controls they alone used). *Layout:* the four KPI cards on top; under them the `AvailabilityMonthControl` on the left (same look as the old Availability view; Today and Next available day kept); on the right **Package** and **Extra time** (they set the session length the month uses), then — with no day picked — **Appointments · upcoming pending** (a list of Pending bookings from today on, earliest first; three columns with two lines each: date with year / time, client / package, status pill, so all five fields fit at 1280×720); clicking a row slides in the appointment details (`AppointmentInspector` + `AppointmentDesk`: Mark completed, Edit, Reschedule, Cancel, slip, copy message). Picking a day swaps the list for that day's free times (`SlotChipBoard`), the picked-time card, **Copy free times** and **Book this time**, and a **← Back to appointments** link that clears the day and the picked time. New appointment / Ctrl+N books the picked day, time and package (or opens the drawer with the package). *Refresh:* after any save, cancel, completion or reschedule (here via `AppointmentDesk.Changed`, elsewhere via `AppServices.NotifyScheduleChanged`) the KPIs, month, picked day and list reload, so a booked time disappears from the free times and a picked time that was taken is dropped; F5 also reloads the package list; a 60-second timer reloads while the Dashboard is shown and no drawer is open (bookings from other PCs). The booking drawer now also listens to `NotifyScheduleChanged` and reloads its calendar while open. AppointmentsView and ClientsView already refresh on the same notice. *Keys:* Ctrl+1…6 = Dashboard, Clients, Appointments, Services, Reports, Settings (sidebar order; Ctrl+7…9 do nothing); Ctrl+N books in place on the Dashboard and Appointments, elsewhere it switches to Appointments. `FrontDeskService.GetDay/GetWeek/GetMonth` stay in Core (the Dashboard uses GetDay for the subtitle and the "completed" note; the rest keep their tests). Supersedes the Today board, the Availability view and the bookings calendar of §5, §6.5 and §6.5A. | Client revision (v1.7) |
| 2026-12-10 | **Packages as marketing cards (v1.7, phase 5).** *Data:* `packages.enhanced_photos` (TINYINT UNSIGNED, default 0, 0–200), `raw_softcopy` (TINYINT(1), default 1) and `photo` (MEDIUMBLOB, NULL). Lists never load the photo (`has_photo` only); `CatalogService.GetPackagePhoto` / `ListPackagePhotos` read it, and an edit writes the column only when the photo was chosen or removed (`Package.PhotoChanged`). The service accepts only PNG/JPEG bytes of at most 1 MB. Seed: Self-Love / Solo = 1 pax, 15 min, 1 backdrop, 1 printed 4R copy, 10 enhanced photos, soft copy of all raw photos, ₱300. Older databases get the columns at start-up (`SqlScripts.UpgradeColumns`) or with `database/migrations/004_v1.7_package_cards.sql`; when `enhanced_photos` is first added, the seeded Self-Love row gets its 1 print and 10 enhanced photos only if it still has its original seed values (`SqlScripts.UpgradeFollowUps`), so an Owner's edits are never overwritten. `Install` now adds missing columns before running `seed.sql`. *Drawer:* Printed 4R copies, Enhanced photos, "Soft copy of all raw photos", and a Poster photo field (preview cropped like the poster, **Choose photo…** / **Remove photo**). A chosen PNG/JPG is turned upright (EXIF), shrunk to at most 1200 px, flattened onto white and saved as JPEG at the best quality within 1 MB (`Kit/ImageTools`). Staff choose the studio's own photo or a free-license one; LenSync ships no stock photos. *Poster* (`Kit/PackagePoster`): one drawing in a 1080 × 1080 design space, scaled, so the card on screen and the saved PNG are the same picture: navy gradient with a soft gold glow and faint lens rings, gold viewfinder corners, "PACKAGE #n" and the category in spaced gold caps, the package name in a big gold title band (shrinks to fit), the photo in a white print-like frame (cover-cropped; without a photo the card says "Add a photo" and the saved poster shows the studio logo), "WHAT'S INCLUDED" with gold-ringed Segoe MDL2 icons (person = pax, stopwatch = "N minutes (Unli Shots)", picture = backdrops, printer = "N printed 4R copy/copies", mail = enhanced photos and "Soft copy of all raw photos"; lines for things not included are left out), the price in a big gold pill ("Php 300.00"), and the studio logo (Settings logo, else LenSync's aperture badge) with the studio name and contact number (else address) at the bottom. Text is GDI+ with grayscale anti-aliasing (no ClearType fringes in the PNG). The wording lives in Core (`PackageInclusions`, tested). "4R" is a constant (`PackageInclusions.PrintSize`), from the studio's posters. *Services → Packages:* a wrapping grid of cards (`Views/PackageCards.vb`): 330–520 px a card, sized so a whole card fits the height at 1280 × 720, one more column whenever cards stay readable, kit scrollbar and mouse wheel; hover/focus draws gold viewfinder corners; click (or Enter) edits for the Owner and opens the details for Staff. "PACKAGE #n" numbers the active packages in list order (price, then name). Deactivated packages (with Show deactivated) are greyed out with a "Deactivated" tag and no Save button. **Table view / Card view** switches to the old table (now with an Enhanced column) and back. *Save as image:* a 1080 × 1080 PNG ("Package 3 - Self-Love Solo.png", default folder Pictures\LenSync Posters) with the saved-file box and Show in folder (`SaveFeedback`); **Export all posters** saves every active package's poster into a chosen folder. Exports are open to Staff too (read-only marketing). | Client revision (v1.7) |
| 2026-12-10 | **Terms and conditions on the slip (v1.7, phase 6).** *Data:* `studio_profile.terms_text` (TEXT, NULL). NULL means "print the standard text", so a later wording fix reaches every studio that never changed it; older databases get the column at start-up (`SqlScripts.UpgradeColumns`) or with `database/migrations/004_v1.7_slip_terms.sql`, and the setup wizard leaves it NULL. *Standard text* (`Core/Models/Studio.vb`, `StudioTerms.Standard`, tested): 1. arrive 10 minutes before your time; 2. a late arrival shortens the session (the next client's time can't move); 3. reschedule at least 1 day ahead quoting the reference code; 4. no refunds for no-shows; 5. the studio may use session photos for marketing unless the client says no; 6. unclaimed files are kept for 30 days. *Settings → Studio profile:* a multi-line **Terms and conditions (printed on the slip)** box, prefilled with the text in use, a hint with the character count and whether it is the standard or own text, and **Use the standard text** (puts the standard text back; Save profile stores it). Saved with the profile by **Save profile**: Owner only (`StudioService.SaveProfile`, `ManageStudio`), audited in the STUDIO_UPDATED row ("standard terms" / "own terms (N characters)", never the text itself). `StudioTerms.Normalize` trims each line and drops blank lines at the ends; a blank box or the standard text (spacing ignored) is stored as NULL. Limit: **1,500 characters and 12 lines** (field "terms"). *Slip:* the **Reminders** box is merged into the terms, because the standard text already holds all three reminders (arrive early, late start, reschedule with the code), so nothing prints twice; `FrontDeskService.SlipReminders` and `AppointmentSlip.RemindersText` are gone (`TermsText` instead). The slip prints them under **T E R M S   A N D   C O N D I T I O N S** in 7 pt Segoe UI, as typed (one point a line). To keep the longest allowed text on one A5 page the detail rows are 0.55 cm instead of 0.65 cm, and the footer moved into the ticket: "Keep this slip and show it at the front desk." on the APPOINTMENT SLIP line and "Printed …" under the status box. Tests render the slip with 1,500 characters in 12 lines, in 11 lines that each wrap, and as one paragraph, and check it stays one page for printing (EMF) and PDF. At 7.5 pt the print renderer spilled the worst case onto a second page, so 7 pt it is. Very long appointment notes (up to 2,000 characters) can still push the terms to a second page, as before v1.7. | Client revision (v1.7) |
| 2026-12-10 | **v1.7 final pass (phase 6, item 18).** Docs brought in line with v1.7: README (status, modules, shortcuts), PLAN §3–§6.6 (Dashboard, roles, sidebar layout, reports without rates), `design/README.md` and `changes-from-prototype.md`, VERIFY.md (marked as the historical record), and all nine `design/diagrams` sources (status lifecycle with four statuses; use cases; booking flow, DFDs and ERD without sets or photographers; ERD and data dictionary rebuilt from `schema.sql`), re-rendered to SVG with `design/tools/render-diagrams.ps1`. The diagrams keep the Phase 1 pack's warm colors: only their content changed. The clickable prototype and style guide stay as the approved Phase 1 record. `docs/LenSync User Manual.docx` was **not** edited; its outdated sections are listed in `REVISIONS-v1.7.md`. A by-hand test script for items 1–17 and the v1.6 upgrade check is in `TEST-SCRIPT-v1.7.md`. | Developer (v1.7) |
| 2026-12-14 | **Full-height side panels, plain package cards, no brackets (v1.8).** *Side panels:* every drawer (booking, cancel, client, package, add-on, staff, My account) covers the window from top to bottom like a web side sheet, window buttons and status bar included; the rest dims behind a see-through layer (`LsScrim`) and waits. Forms close with Cancel, the X or Esc, never by a click outside (typing would be lost); My account also closes on a click outside. While a drawer is open only Esc and Ctrl+L act among the shell's shortcuts, and Tab stays inside. The details panel now runs past the status bar too and stays non-modal, so rows can still be browsed. *Services:* cards are white and minimal instead of the poster itself: the photo large and upright on the left (or "No photo yet"), and category, name, price, check list, Edit / Details and Save image (was "Save as image") on the right. The poster remains what Save image and Export all posters produce. *Brackets:* the viewfinder corners are removed everywhere, the saved poster included; picked items use a plain outline. Supersedes the bracket and poster-card parts of v1.2 to v1.7. | Client revision (v1.8) |
| 2026-12-14 | **Slots per date, simpler Dashboard, inclusions (v1.9).** *Dashboard:* the Session block (Package, Extra time) is removed; free times use the shortest package's length and the booking drawer re-checks with the chosen package and add-ons. *Closed wording:* "Closed on Mondays" is never prefixed with a second "Closed". *Slots:* the automatic "N open times" and the every-day limit are gone. The Owner sets slots for a date in Settings → Daily slots; only those dates show a number, which goes down with each booking until "Full". Dates without slots show nothing and stay bookable. `studio_profile.max_sessions_per_day` stays in the schema but is neither read nor written. *Inclusions:* the appointment details and the booking drawer list what the package includes, read from the current price list (not a snapshot). Supersedes the matching parts of v1.6 and v1.7. | Client revision (v1.9) |
| 2026-12-14 | **Deactivate is a switch in Edit, with the Owner's password (v1.9).** The package and add-on edit drawers replace the "Active" checkbox with a Deactivate switch. Turning it on asks for the signed-in Owner's password (`AuthService.ConfirmOwner`) and takes effect at once; turning it off needs no password. The Deactivate button in the details panel is gone, and saving edits never changes the active state. | Client revision (v1.9) |
| 2026-12-17 | **Test connection removed.** The "Connection settings" link on the sign-in screen is removed (`LoginExit.OpenConnectionSettings` gone), and so is the Test connection button on the database connection screen. **Save and continue** is always enabled: it checks the values on screen (same `ConnectionService.Probe`) and saves only when they're usable; otherwise it shows what it found, with **Create tables** when the database is empty. The connection screen still opens by itself on first run and whenever the database can't be reached at start-up; to move a PC to another server, edit or delete `lensync.config` and restart. Supersedes the "Test connection" button in §6.7/§7 and the last sentence of the 2026-12-02 entry. | Client revision |

---

## 15. Next actions

1. Send the §2 questions to the client (with the §1.2 manuscript notes).
2. Create the folder `lensync-studio-sms/`, put `PLAN.md` + `CLAUDE.md` inside, then run `git init`.
3. Build the **Phase 1 Design Pack** (§9) and send it for approval.
