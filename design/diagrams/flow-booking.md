# LenSync: Flowchart, Booking with Conflict Check

*Design Pack v1 · LenSync project · December 2026 · updated for v1.7 (December 10, 2026) · PLAN.md §6.4 and §6.5A*

The availability calendar only offers times that pass the scheduling rule. The same rule runs again inside the save transaction to catch a booking made on another PC at the same moment.

**One rule (shared by AvailabilityService and SchedulingService, `ScheduleRules`):** the studio has one shooting space (no sets since v1.2, no photographers since v1.5). A **Pending** appointment (the only status that holds time since v1.7) blocks the new one when
`existing.start < new.end + buffer` **and** `existing.end + buffer > new.start`.
The time must also be inside business hours, not on a closed date, not in the past, and on a day below its daily session limit (v1.6).

```mermaid
flowchart TD
  S([Staff starts a booking]) --> SRC{From where?}
  SRC -->|"New appointment / Ctrl+N"| DRW
  SRC -->|"Dashboard: pick a day and a time,<br/>Book this time"| PRE[Pre-fill date, time, package]
  PRE --> DRW[Appointment drawer opens]
  DRW --> CL{Client found<br/>by type-ahead?}
  CL -->|No| ADD[Add the client in Clients first<br/>duplicate-mobile warning there] --> DRW
  CL -->|Yes| PKG[Choose package, add-ons, pax]
  PKG --> DUR[Compute session length<br/>package + add-on minutes]
  DUR --> AV[AvailabilityService marks the month<br/>and lists the free times for this length]
  AV --> DAY[1 Pick a day: Open or Filling up]
  DAY --> CHIP[2 Pick a free time<br/>the card shows the session]
  CHIP --> SAVE[Save]
  SAVE --> TX[SchedulingService: BEGIN transaction<br/>lock the studio_profile row FOR UPDATE]
  TX --> RULES{Inside hours, not closed,<br/>not past, below the daily limit?}
  RULES -->|No| RB
  RULES -->|Yes| OVL{Overlap with a Pending<br/>appointment + buffer?}
  OVL -->|Yes| RB[ROLLBACK]
  RB --> MSG[Say why, e.g. 'That time was just taken'<br/>and reload the free times]
  MSG --> CHIP
  OVL -->|No| REF[Generate reference code LS-YYMM-####]
  REF --> INS[Insert appointment + add-ons<br/>status log: new → Pending]
  INS --> CM[COMMIT]
  CM --> RF[Every open view reloads<br/>Dashboard, Appointments, Clients]
  RF --> NEXT{Next step?}
  NEXT -->|Print| SLIP[Print the A5 slip<br/>with terms and conditions]
  NEXT -->|Message| COPY[Copy reminder message]
  NEXT -->|Done| E([End])
  SLIP --> E
  COPY --> E

  classDef term fill:#1E1A17,stroke:#1E1A17,color:#F7F2EA
  classDef dec fill:#F7E8C8,stroke:#D49A2A,color:#1E1A17
  classDef bad fill:#F6DDD5,stroke:#C2492F,color:#1E1A17
  classDef good fill:#DCEBE1,stroke:#3E7C59,color:#1E1A17
  class S,E term
  class SRC,CL,RULES,OVL,NEXT dec
  class RB,MSG bad
  class TX,REF,INS,CM good
```
