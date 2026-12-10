# LenSync: Data Flow Diagram, Level 0

*Design Pack v1 · LenSync project · December 2026 · updated for v1.7 (December 10, 2026)*

Seven processes and seven data stores. Rectangles are external entities, rounded boxes are processes, and cylinders are data stores (D1–D7).

```mermaid
flowchart TB
  STAFF["Staff"]
  OWNER["Owner"]
  CLIENT["Studio client"]

  P1("1.0<br/>Manage access<br/>and accounts")
  P2("2.0<br/>Manage clients")
  P3("3.0<br/>Manage services<br/>and studio setup")
  P4("4.0<br/>Schedule<br/>appointments")
  P5("5.0<br/>Track appointment<br/>status")
  P6("6.0<br/>Produce reports")
  P7("7.0<br/>Back up and<br/>restore data")

  D1[("D1 Users")]
  D2[("D2 Clients")]
  D3[("D3 Packages and add-ons")]
  D4[("D4 Studio settings<br/>profile and slip terms, hours,<br/>closed dates, daily limits")]
  D5[("D5 Appointments<br/>and appointment add-ons")]
  D6[("D6 Status log")]
  D7[("D7 Audit log")]

  STAFF -->|credentials| P1
  OWNER -->|"staff accounts, resets"| P1
  P1 <-->|"user records"| D1
  P1 -->|"login and account events"| D7

  STAFF -->|"client details"| P2
  CLIENT -->|"name, mobile, social handle"| P2
  P2 <-->|"client records"| D2

  OWNER -->|"prices, durations, inclusions,<br/>hours, daily limits, slip terms"| P3
  P3 <-->|"package and add-on data"| D3
  P3 <-->|"studio configuration"| D4
  P3 -->|"setting changes"| D7

  STAFF -->|"booking request"| P4
  D2 -->|"client"| P4
  D3 -->|"duration, price"| P4
  D4 -->|"hours, closed dates, daily limits"| P4
  P4 <-->|"active appointments"| D5
  P4 -->|"created as Pending"| D6
  P4 -->|"slip with terms, free times"| CLIENT

  STAFF -->|"mark completed, cancel,<br/>reschedule"| P5
  P5 <-->|"status"| D5
  P5 -->|"status change"| D6
  P5 -->|"reminder message"| CLIENT

  STAFF -->|"report request"| P6
  OWNER -->|"report request"| P6
  D5 -->|"appointments"| P6
  D6 -->|"history"| P6
  D2 -->|"clients"| P6
  D7 -->|"activity"| P6
  P6 -->|"printed / exported reports"| OWNER
  P6 -->|"daily schedule sheet"| STAFF

  OWNER -->|"backup or restore command"| P7
  P7 -->|".sql backup file"| OWNER
  P7 -->|"backup events"| D7

  classDef ext fill:#F7F2EA,stroke:#1E1A17,color:#1E1A17
  classDef proc fill:#1E1A17,stroke:#C2492F,color:#F7F2EA
  classDef store fill:#DCEBE1,stroke:#3E7C59,color:#1E1A17
  class STAFF,OWNER,CLIENT ext
  class P1,P2,P3,P4,P5,P6,P7 proc
  class D1,D2,D3,D4,D5,D6,D7 store
```

Process 7.0 works on the whole database through `mysqldump.exe` / `mysql.exe`, so it isn't linked to one store.
