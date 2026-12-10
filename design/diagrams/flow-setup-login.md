# LenSync: Flowchart, Start-up, Setup and Login

*Design Pack v1 · LenSync project · December 2026 · updated for v1.7 (December 10, 2026) · PLAN.md §6.1 · replaces the prototype flowchart (PLAN.md §1.1 I)*

Changing a password is its own branch. It isn't forced after every module action, as the prototype's flowchart did.

```mermaid
flowchart TD
  S([Start LenSync]) --> CFG[Read lensync.config]
  CFG --> CON{Can the database<br/>be reached?}
  CON -->|No| DBS[Database connection screen<br/>edit host / port, Test connection]
  DBS --> CON
  CON -->|Yes| OWN{Does an Owner<br/>account exist?}
  OWN -->|No| W1[Setup wizard 1<br/>Studio profile]
  W1 --> W2[Setup wizard 2<br/>Business hours]
  W2 --> W3[Setup wizard 3<br/>Owner account]
  W3 --> W4[Setup wizard 4<br/>Done]
  W4 --> LG
  OWN -->|Yes| LG[Login screen<br/>username + password]
  LG --> LCK{Account locked<br/>right now?}
  LCK -->|Yes| LMSG[Show 'Locked until h:mm'] --> LG
  LCK -->|No| PW{Password<br/>correct?}
  PW -->|No| FAIL[Add 1 failed attempt<br/>write audit entry]
  FAIL --> FIVE{5 failed<br/>attempts?}
  FIVE -->|Yes| LOCK[Lock account for 5 minutes] --> LG
  FIVE -->|No| LG
  PW -->|Yes| RST[Reset failed attempts<br/>record last login]
  RST --> MCP{Must change<br/>password?}
  MCP -->|Yes| CHG[Change password dialog] --> SHELL
  MCP -->|No| SHELL[Shell opens on the Dashboard<br/>sidebar modules follow the role]
  SHELL --> IDLE{Idle for the set<br/>minutes, default 15?}
  IDLE -->|Yes| LOCKS[Lock screen<br/>re-enter password] --> SHELL
  IDLE -->|No| ACT[Work in any view]
  ACT --> OUT{Log out?}
  OUT -->|No| SHELL
  OUT -->|Yes| CONF{Confirm<br/>log out?}
  CONF -->|No| SHELL
  CONF -->|Yes| LG

  classDef term fill:#1E1A17,stroke:#1E1A17,color:#F7F2EA
  classDef dec fill:#F7E8C8,stroke:#D49A2A,color:#1E1A17
  classDef bad fill:#F6DDD5,stroke:#C2492F,color:#1E1A17
  classDef good fill:#DCEBE1,stroke:#3E7C59,color:#1E1A17
  class S term
  class CON,OWN,LCK,PW,FIVE,MCP,IDLE,OUT,CONF dec
  class LMSG,FAIL,LOCK,DBS bad
  class SHELL good
```
