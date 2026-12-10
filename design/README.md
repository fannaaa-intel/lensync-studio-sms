# LenSync Design Pack v1 (Phase 1)

*For client approval before any code is written (PLAN.md §9). December 2026.*

## Open in this order

1. **`index.html`**: the clickable prototype. Open it in Edge or Chrome on Windows (it uses the Bahnschrift, Segoe UI and Segoe MDL2 Assets fonts built into Windows 10/11). Sign in as `carmela` / `lensync`, or jump to any screen with the **Screen** menu in the dark bar at the top. **Notes for this screen** explains what each screen does. **Signed in as** switches between Owner and Staff.
2. **`changes-from-prototype.md`**: one page for the client on what changed and why.
3. **`style-guide.html`**: colors, type, spacing, controls, status pills, availability states, drawer, icons and the WinForms mapping.
4. **`diagrams/`**: each `.md` holds the Mermaid source and notes; the `.svg` next to it is the rendered picture (plain SVG text, so it pastes cleanly into Word).

| Diagram | File |
|---|---|
| System architecture (layers, LAN, XAMPP) | `diagrams/architecture.md` / `.svg` |
| ERD + data dictionary | `diagrams/erd.md` / `.svg` |
| Use cases (Owner, Staff) | `diagrams/use-case.md` / `.svg` |
| Flowchart: start-up, setup, login | `diagrams/flow-setup-login.md` / `.svg` |
| Flowchart: booking with conflict check | `diagrams/flow-booking.md` / `.svg` |
| Appointment status lifecycle | `diagrams/flow-status-lifecycle.md` / `.svg` |
| Context diagram | `diagrams/context-diagram.md` / `.svg` |
| DFD level 0 | `diagrams/dfd-level-0.md` / `.svg` |
| DFD level 1 (4.0 Schedule appointments) | `diagrams/dfd-level-1.md` / `.svg` |

To re-render the SVGs after editing a `.md`: `powershell -ExecutionPolicy Bypass -File design\tools\render-diagrams.ps1` (uses Microsoft Edge and loads Mermaid 11.4.1 from jsDelivr; installs nothing).

## The app has moved on since this pack (v1.2 → v1.7)

The prototype and the diagrams' first drafts show the December 1 design. The working app follows PLAN.md §14. The main differences:

- **One studio space** (v1.2): no Set A / Set B anywhere, so the per-set timeline and "Any set" are gone.
- **Navy, white and gold** look (v1.3–v1.4) and a **left sidebar** (v1.5) instead of the top bar; details slide in on pick.
- **Four statuses** (v1.7): Pending, Completed, Cancelled, Rescheduled. No Confirmed, Checked-in or No-show.
- **Dashboard** (v1.7) replaces Today, Calendar and Availability: KPIs, the availability month, and the upcoming Pending list or the picked day's free times.
- **Packages as poster cards** with Save as image (v1.7), **daily session limits** (v1.6), **terms and conditions on the slip** (v1.7), emailed reset codes for staff (v1.4).

The diagrams in `diagrams/` are updated to v1.7; the clickable prototype (`index.html`) and the style guide are not, and are kept as the approved Phase 1 record.

## Things to try in the prototype (December 1 design)

- **Availability**: change the package and watch the month re-color. Dec 19 is *Fully booked* for Family / Barkada but *Filling up* for Birthday Treat. Hover days and chips. Toggle **Per-set timeline**: green windows are where the session fits (hover to see its outline, click to place it), amber hatched gaps are too short. Use **Copy free times** and **Next available**.
- **Book**: pick a chip → **Book this slot** → choose a client → **Save**. The slot disappears from the calendar. In the drawer, *"Prototype: simulate another PC booking this slot first"* shows the conflict check catching a two-PC race.
- **Today**: click an empty part of the timeline to start a booking there; use **Copy message** and **Confirm** on the Needs-confirmation list.
- **Calendar → Week**: each day has a Set A | Set B column; click an empty space to book there, a session for its details, or a day name to list that day.
- **Appointments**: open a row, then Check in → Complete, or Cancel (reason required), or Reschedule.
- **Clients → New client**: type `0917 555 0140` to see the duplicate-mobile warning.
- **Login**: five wrong passwords lock the account. `ronel` shows the forced password change.

## Assumptions the prototype makes (please confirm)

These fill gaps listed in VERIFY.md. They are shown working so they're easy to judge, but none is final until the client signs off.

| # | Assumption shown | VERIFY ref |
|---|---|---|
| 1 | Slot chips every 15 minutes, plus one chip at the earliest start right after each booking (5-minute precision). The per-set timeline lets you place a session at any 5-minute step. | C7, Q9 |
| 2 | A day is **Open** when at least half of its possible 5-minute start times still fit the chosen length; **Filling up** when some fit; **Fully booked** when none fit. | Q10 |
| 3 | Morning = before 12:00 PM, Afternoon = 12:00–5:00 PM, Evening = after 5:00 PM. | Q10 |
| 4 | The buffer applies between sessions only. A session may start at opening time and end exactly at closing time. | Q11 |
| 5 | Acceptance test 3's "15-minute gaps" means gaps *after* buffers (25 raw minutes). The Dec 19 sample day is built that way. | C4 |
| 6 | Pending and Confirmed can both be cancelled, rescheduled or marked no-show (no-show only after the start time). Checked-in can only be completed. A rescheduled booking gets a new reference code; the old one stays and links to it. *(Superseded: v1.2 dropped No-show, v1.7 dropped Confirmed and Checked-in. Pending → Completed / Cancelled / Rescheduled.)* | C8, Q12 |
| 7 | With "Any set", the lowest-numbered free set is picked first, and staff can switch to another free set before saving. *(Superseded by v1.2: one studio space.)* | §1.2 gap |
| 8 | When pax exceeds what the package includes, LenSync warns and offers a one-click "Additional pax" add-on. It doesn't force it. | Q14 |
| 9 | Booked chips show the ref code and client on hover; **Copy free times** never includes client details. | C6 |
| 10 | Date pickers appear only for report date ranges. | C10 |
| 11 | The quoted amount is shown as "quoted, not collected". It disappears if Q1 = no money at all. | Q1 |
| 12 | The sample studio has two sets, Monday closed, Tue–Fri 9 AM–6 PM, Sat–Sun 9 AM–7 PM. *(Sets superseded by v1.2: one studio space.)* | Q4, Q5 |

## Sample data and metadata

- The studio ("Harbor Light Photo Studio"), staff, clients, phone numbers (`555` numbers) and emails (`.example` domain) are **fictional** and generated inside the prototype. Package and add-on prices and minutes are the seed list from PLAN.md §6.3.
- Nothing was copied from the prototype document or any other project. All pages, diagrams and the aperture mark were drawn from scratch.
- Author metadata is the neutral **"LenSync project"**. No personal names, machine names or local file paths are embedded in any file.
