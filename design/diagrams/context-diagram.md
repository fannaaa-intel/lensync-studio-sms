# LenSync: Context Diagram

*Design Pack v1 · LenSync project · December 2026 · updated for v1.7 (December 10, 2026)*

The whole system is one process. Clients reach it only through the front desk: staff key in their details, and the client receives a printed slip or a message that staff paste into Messenger or SMS. No gateway is involved, so this stays inside the thesis scope.

```mermaid
flowchart LR
  CLIENT["Studio client<br/>(customer)"]
  STAFF["Staff<br/>(front desk)"]
  OWNER["Owner"]
  SYS(("0<br/>LenSync<br/>Service Management<br/>System"))

  CLIENT -->|"inquiry, client details,<br/>preferred date and package"| SYS
  SYS -->|"appointment slip with terms,<br/>free-times message,<br/>reminder message, package posters"| CLIENT

  STAFF -->|"credentials, client records,<br/>bookings, status updates"| SYS
  SYS -->|"dashboard, availability,<br/>upcoming appointments, reports"| STAFF

  OWNER -->|"studio settings and slip terms,<br/>services, daily limits,<br/>staff accounts, backup commands"| SYS
  SYS -->|"reports, activity log,<br/>backup files, alerts"| OWNER

  classDef ext fill:#F7F2EA,stroke:#1E1A17,color:#1E1A17
  classDef proc fill:#1E1A17,stroke:#C2492F,color:#F7F2EA
  class CLIENT,STAFF,OWNER ext
  class SYS proc
```
