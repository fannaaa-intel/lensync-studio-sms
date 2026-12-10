# LenSync: Data Flow Diagram, Level 1 (Process 4.0 Schedule appointments)

*Design Pack v1 · LenSync project · December 2026 · updated for v1.7 (December 10, 2026)*

This breaks down the core process: how a booking request becomes a saved appointment without overlaps.

```mermaid
flowchart LR
  STAFF["Staff"]
  CLIENT["Studio client"]

  P41("4.1<br/>Compute session<br/>length and quote")
  P42("4.2<br/>Compute availability<br/>day states + slot chips")
  P43("4.3<br/>Select date<br/>and time slot")
  P44("4.4<br/>Check conflict<br/>in a locked transaction")
  P45("4.5<br/>Save appointment<br/>and reference code")
  P46("4.6<br/>Produce slip<br/>and messages")

  D2[("D2 Clients")]
  D3[("D3 Packages and add-ons")]
  D4[("D4 Studio settings<br/>incl. slip terms")]
  D5[("D5 Appointments")]
  D6[("D6 Status log")]

  STAFF -->|"client, package,<br/>add-ons, pax"| P41
  D2 -->|"client record"| P41
  D3 -->|"duration, price, extra minutes"| P41
  P41 -->|"session length"| P42
  D4 -->|"hours, closed dates,<br/>buffer, slot step, daily limits"| P42
  D5 -->|"Pending appointments<br/>for the month"| P42
  P42 -->|"colored month,<br/>free chips"| P43
  STAFF -->|"chosen day and chip"| P43
  P42 -->|"free-times message"| CLIENT
  P43 -->|"proposed start, end"| P44
  D4 -->|"rules, daily limit"| P44
  D5 -->|"overlapping rows (locked)"| P44
  P44 -->|"refused: why, free times reload"| STAFF
  P44 -->|"clear to save"| P45
  P41 -->|"quoted total"| P45
  P45 -->|"appointment + add-ons"| D5
  P45 -->|"new → Pending"| D6
  P45 -->|"saved appointment"| P46
  P46 -->|"appointment slip with terms,<br/>reminder message"| CLIENT

  classDef ext fill:#F7F2EA,stroke:#1E1A17,color:#1E1A17
  classDef proc fill:#1E1A17,stroke:#C2492F,color:#F7F2EA
  classDef store fill:#DCEBE1,stroke:#3E7C59,color:#1E1A17
  class STAFF,CLIENT ext
  class P41,P42,P43,P44,P45,P46 proc
  class D2,D3,D4,D5,D6 store
```

Processes 4.2 and 4.4 use the **same** overlap and buffer rule, so a chip shown as free in 4.2 always passes 4.4 unless another PC booked it in the meantime.
