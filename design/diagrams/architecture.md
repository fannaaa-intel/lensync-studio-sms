# LenSync: System Architecture

*Design Pack v1 · LenSync project · December 2026 · updated for v1.7 (December 10, 2026) · PLAN.md §11*

One or more front-desk PCs (Windows 10/11, .NET Framework 4.8) run the LenSync desktop app. They connect over the studio LAN to a single server PC that runs only the MariaDB service from XAMPP. On a one-PC setup the "server PC" and the front-desk PC are the same machine.

Every request follows the same path: **Views/Drawers → Services → Repositories → database**. Forms never contain SQL.

```mermaid
flowchart TB
  subgraph FD["Front-desk PC (one or more)"]
    direction TB
    subgraph APP["LenSync.App (WinForms)"]
      direction TB
      SH["Shell<br/>ShellForm · LoginForm · SetupWizardForm"]
      VW["Views (sidebar order, v1.7)<br/>Dashboard · Clients · Appointments<br/>Services · Reports · Settings"]
      DR["Drawers<br/>AppointmentDrawer · ClientDrawer · PackageDrawer"]
      KIT["Kit (owner-drawn controls)<br/>LsButton · LsInput · LsPill · LsDrawer<br/>AvailabilityMonthControl · SlotChipBoard · PackagePoster"]
      RPT["Reports<br/>RDLC + ReportViewer · Appointment slip"]
    end
    subgraph CORE["LenSync.Core (no UI)"]
      direction TB
      SVC["Services<br/>AuthService · SchedulingService<br/>AvailabilityService · AppointmentService<br/>FrontDeskService · StudioService · CatalogService<br/>ReportService · BackupService · PasswordResetService"]
      REPO["Data<br/>Repositories · Db (MySqlConnector)<br/>parameterized SQL · transactions"]
      MOD["Models + Common<br/>Result · Validators · Clock"]
    end
    CFG[/"lensync.config<br/>host · port · db · user<br/>password (DPAPI-encrypted)"/]
  end

  subgraph SRV["Server PC (XAMPP)"]
    direction TB
    DB[("MariaDB 10.4<br/>lensync_sms_db (InnoDB, utf8mb4)")]
    TOOLS["mysqldump.exe / mysql.exe"]
    BAK[/"Backups<br/>timestamped .sql files"/]
  end

  TST["LenSync.Tests (MSTest)<br/>conflict engine · availability<br/>validators · status transitions"]

  SH --> VW
  VW --> DR
  VW --- KIT
  DR --- KIT
  VW --> RPT
  VW -->|calls| SVC
  DR -->|calls| SVC
  RPT -->|report data| SVC
  SVC --> REPO
  SVC --- MOD
  REPO --- CFG
  REPO ==>|"TCP 3306 over studio LAN<br/>app account lensync_app"| DB
  SVC -->|"backup / restore"| TOOLS
  TOOLS --> DB
  TOOLS --> BAK
  TST -.->|tests| SVC

  classDef ui fill:#F7F2EA,stroke:#1E1A17,color:#1E1A17
  classDef core fill:#EFE7DA,stroke:#1E1A17,color:#1E1A17
  classDef store fill:#DCEBE1,stroke:#3E7C59,color:#1E1A17
  classDef accent fill:#F6DDD5,stroke:#C2492F,color:#1E1A17
  class SH,VW,DR,KIT,RPT ui
  class SVC,REPO,MOD core
  class DB,BAK store
  class CFG,TOOLS,TST accent
```

## Rules the architecture enforces

| Rule | Where it lives |
|---|---|
| No SQL in forms; UI only calls services | `LenSync.App` has no reference to MySqlConnector |
| All SQL parameterized; multi-table writes in one transaction | `LenSync.Core/Data` repositories |
| Create and reschedule go through the conflict check with a row lock (`SELECT … FOR UPDATE` on the single `studio_profile` row; one studio space) | `SchedulingService` |
| A time shown as free is always bookable | `AvailabilityService` and `SchedulingService` share one rule (`ScheduleRules`: overlap + buffer, hours, closed dates, daily limit) |
| Role checks (Owner / Staff) run in services, not only in hidden buttons | every service method that changes data |
| "Now" comes from one testable source | `Clock` |
| No hard deletes for clients, appointments or services | archive / deactivate flags |

## Deployment notes

- The server PC runs the XAMPP **MariaDB service only** (Apache is not needed).
- Each PC's `lensync.config` points to the server's LAN address. A **Test connection** screen appears before login if the database can't be reached.
- The app connects with a dedicated `lensync_app` account that has rights on `lensync_sms_db` only, never `root`.
