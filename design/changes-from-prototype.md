# What changed from the prototype, and why

*LenSync Design Pack v1 · December 2026*

The prototype was a good starting point: it showed the screens the studio needs. While turning it into a working system, we found places where the prototype doesn't yet do what the thesis promises, or where it could cause problems for the studio. Here is each change in plain terms.

| # | In the prototype | In LenSync | Why it matters |
|---|---|---|---|
| A | A booking has no length, and nothing stops two clients from taking the same time. | Every package has a duration. LenSync checks each booking against the others on the same studio set (with a short buffer between sessions) and blocks any overlap. | Preventing overlapping appointments is the main problem the thesis sets out to solve. |
| ★ | Date and time are picked from plain pickers, and the dashboard has a large month calendar with no bookings on it. | A color-coded **Availability calendar** (the adviser's recommendation) shows which days are open, filling up, full or closed for the chosen package, then lists the free times. Staff can book a slot directly or copy the free times into a chat. | Staff can answer "Are you free Saturday at 3?" at a glance, and can't pick a time that's already taken. |
| B | The definitions describe a web platform where clients book themselves. | A desktop system operated by studio staff. Clients get a printed slip and a ready-made message instead. | It matches the chosen tools (VB.NET desktop) and the thesis's own definition of users. The Definition of Terms needs a small update. |
| C | A "Daily Sales" report. | Service reports: daily schedule, appointment summary, service demand, cancellations and no-shows, client history, activity log. | Billing is outside the thesis scope. At most, a "quoted amount" is kept for reference (your decision, Q1). |
| D | Session length and inclusions are written inside the package description text. | Duration, pax, backdrops and prints are separate fields. | The system can only prevent overlaps if it knows how long each session takes. |
| E | Extra time, extra people and pets are listed as if they were packages, and a booking allows one item only. | Add-ons are their own list. One appointment = one package + any add-ons, with quantities. Extra-time add-ons lengthen the session. | Bookings are recorded accurately, and the schedule stays correct when a session runs longer. |
| F | Anyone can sign up at the login screen and choose to be an Admin. | No public sign-up. A first-run setup creates the Owner, and only the Owner creates staff accounts. | Closes a security hole: a stranger could have given themselves full control. |
| G | The Users screen only changes the current password. | A Staff accounts screen for the Owner: create, deactivate, reset password. Staff must change a temporary password at first sign-in. | The thesis names two roles (Owner and Staff), so the system needs to manage both. |
| H | The use-case diagram has one generic actor and no confirm, cancel or reschedule steps. | Redrawn with two actors (Owner and Staff) and the full appointment lifecycle. | The panel will expect the diagram to match the system's real users and features. |
| I | The flowchart sends users to "change password" after every action, and has spelling errors. | Redrawn. Changing a password is its own separate path. | The old flow would force a password change after every task. |
| J | The dashboard lists bookings by ID number (for example "Client 6"). | Names are shown everywhere. Today has a timeline per studio set; Calendar shows how busy each day is. | Staff read names, not database numbers. |
| K | Only two statuses: Pending and Confirmed. | Pending → Confirmed → Checked-in → Completed, plus Cancelled (with reason), No-show and Rescheduled. Every change is logged. | The thesis promises confirmation, rescheduling, cancellation and missed-appointment tracking. |
| L | The time picker saves odd times with seconds (for example 1:30:04). | Start times come only from the free-slot list, in 5-minute steps. | Clean, bookable times that always line up with the schedule. |
| M | Clients, bookings and packages can be permanently deleted. | Records are archived or deactivated, never deleted. | Deleting a client would erase their history and break reports. |
| N | The studio's details are fixed in the design. | Studio name, logo, hours, closed dates, sets and price list are all settings. | Any of the studios that evaluate the system can run it without changes. |
| O | *(Your revision, December 2026: not a problem in the prototype.)* | A **navy blue and white**, minimalist look: white work areas, a navy top bar, navy buttons and headings, soft navy-grey lines and backgrounds, and a warm **gold** accent (about half white, a third navy, the rest gold) for the main button on each screen, the open tab, today and the current time, and the day and time you pick when booking. Screens, steps and rules stay the same. | The look you asked for. It stays easy to read (high contrast), and statuses are still shown in words and icons, so nothing depends on telling colors apart. |

**All diagrams were redrawn from scratch** in LenSync's own style. No images from the prototype were reused.

**What we need from you** to finish the design: answers to the seven questions in the project plan (money recorded or not, who uses the system, roles, number of studio sets, which studio and price list, one PC or several, and the defense date), plus sign-off on the screens in this pack.
