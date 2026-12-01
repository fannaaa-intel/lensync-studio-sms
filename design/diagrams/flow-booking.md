# LenSync: Flowchart, Booking with Conflict Check

*Design Pack v1 · LenSync project · December 2026 · PLAN.md §6.4 and §6.5A*

The availability calendar only offers slots that pass the conflict rule. The same rule runs again inside the save transaction to catch a booking made on another PC at the same moment.

**Overlap rule (shared by AvailabilityService and SchedulingService):** an active appointment (Pending, Confirmed or Checked-in) on the same studio set, or with the same photographer, blocks the new one when
`existing.start < new.end + buffer` **and** `existing.end + buffer > new.start`.

```mermaid
flowchart TD
  S([Staff starts a booking]) --> SRC{From where?}
  SRC -->|"New button / Ctrl+N"| DRW
  SRC -->|"Empty slot on Today timeline"| PRE[Pre-fill date, time, set]
  SRC -->|"Book this slot in Availability"| PRE
  PRE --> DRW[Appointment drawer opens]
  DRW --> CL{Client found<br/>by type-ahead?}
  CL -->|No| QA[Quick add client]
  QA --> DUP{Mobile already<br/>on file?}
  DUP -->|Yes| OPEN[Offer to use that client] --> PKG
  DUP -->|No| PKG
  CL -->|Yes| PKG[Choose package, add-ons, pax]
  PKG --> DUR[Compute session length<br/>package + add-on minutes]
  DUR --> SET[Choose studio set or Any set<br/>and optional photographer]
  SET --> AV[AvailabilityService colors the month<br/>and builds slot chips for this length]
  AV --> DAY[Pick an Open or Filling-up day]
  DAY --> CHIP[Pick a free chip<br/>preview shows the session block]
  CHIP --> SAVE[Save]
  SAVE --> TX[SchedulingService: BEGIN transaction<br/>lock studio set row FOR UPDATE]
  TX --> RULES{Inside hours, not a closed<br/>date, not in the past?}
  RULES -->|No| RB
  RULES -->|Yes| OVL{Overlap with an active<br/>appointment + buffer?}
  OVL -->|Yes| RB[ROLLBACK]
  RB --> MSG[Show 'That time was just taken'<br/>and the next 3 free slots]
  MSG --> CHIP
  OVL -->|No| REF[Generate reference code LS-YYMM-####]
  REF --> INS[Insert appointment + add-ons<br/>status log: new → Pending]
  INS --> CM[COMMIT]
  CM --> RF[Refresh Today, Calendar, Availability]
  RF --> NEXT{Next step?}
  NEXT -->|Print| SLIP[Print appointment slip]
  NEXT -->|Message| COPY[Copy confirmation message]
  NEXT -->|Done| E([End])
  SLIP --> E
  COPY --> E

  classDef term fill:#1E1A17,stroke:#1E1A17,color:#F7F2EA
  classDef dec fill:#F7E8C8,stroke:#D49A2A,color:#1E1A17
  classDef bad fill:#F6DDD5,stroke:#C2492F,color:#1E1A17
  classDef good fill:#DCEBE1,stroke:#3E7C59,color:#1E1A17
  class S,E term
  class SRC,CL,DUP,RULES,OVL,NEXT dec
  class RB,MSG bad
  class TX,REF,INS,CM good
```
