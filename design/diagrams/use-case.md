# LenSync: Use-Case Diagram

*Design Pack v1 · LenSync project · December 2026 · replaces the prototype's single-actor diagram (PLAN.md §1.1 H)*

Two actors use the system: **Staff** (front desk) and **Owner**. The Owner can do everything Staff can (shown by the "is also" arrow) and also has the administration use cases. The studio's clients don't log in. They benefit through the slip and the messages that staff copy for them.

```mermaid
flowchart LR
  STAFF(["Staff"])
  OWNER(["Owner"])
  OWNER ==>|"is also"| STAFF

  subgraph SYS["LenSync (desktop system)"]
    direction TB
    subgraph FRONT["Front desk"]
      direction TB
      U1(["Sign in / sign out"])
      U2(["Change own password"])
      U3(["Check availability"])
      U4(["Copy free times"])
      U5(["Book appointment"])
      U6(["Check for conflicts"])
      U7(["Confirm appointment"])
      U8(["Copy confirmation message"])
      U9(["Check in client"])
      U10(["Complete session"])
      U11(["Cancel appointment (with reason)"])
      U12(["Mark no-show"])
      U13(["Reschedule appointment"])
      U14(["Print appointment slip"])
      U15(["Add / edit client"])
      U16(["View services and price list"])
      U17(["View and print reports"])
    end
    subgraph ADMIN["Owner only"]
      direction TB
      A1(["Set up studio (first run)"])
      A2(["Manage packages and add-ons"])
      A3(["Manage hours, closed dates, sets, photographers"])
      A4(["Manage staff accounts"])
      A5(["Archive client"])
      A6(["View activity log"])
      A7(["Back up and restore data"])
    end
  end

  STAFF --- U1 & U2 & U3 & U5 & U7 & U9 & U10
  STAFF --- U11 & U12 & U13 & U14 & U15 & U16 & U17
  OWNER --- A1 & A2 & A3 & A4 & A5 & A6 & A7

  U3 -.->|extend| U4
  U5 -.->|include| U6
  U13 -.->|include| U6
  U7 -.->|extend| U8
  U5 -.->|extend| U14

  classDef actor fill:#1E1A17,stroke:#1E1A17,color:#F7F2EA
  classDef uc fill:#F7F2EA,stroke:#4A423B,color:#1E1A17
  classDef ownerUc fill:#F6DDD5,stroke:#C2492F,color:#1E1A17
  classDef incl fill:#DCEBE1,stroke:#3E7C59,color:#1E1A17
  class STAFF,OWNER actor
  class U1,U2,U3,U4,U5,U7,U8,U9,U10,U11,U12,U13,U14,U15,U16,U17 uc
  class U6 incl
  class A1,A2,A3,A4,A5,A6,A7 ownerUc
```

## Use-case summary

| Use case | Actor | Notes |
|---|---|---|
| Sign in / sign out | Staff, Owner | 5 failed attempts lock the account for 5 minutes. Auto-lock after 15 idle minutes. |
| Change own password | Staff, Owner | Forced on first sign-in and after the Owner resets a password. |
| Check availability | Staff, Owner | Duration-aware month calendar and slot chips (PLAN.md §6.5A). |
| Copy free times | Staff, Owner | Ready-to-paste text for Messenger or SMS. No gateway. |
| Book appointment | Staff, Owner | Always **includes** *Check for conflicts*. Date and time come only from the availability calendar. |
| Confirm / check in / complete / cancel / mark no-show | Staff, Owner | Every change is written to the status log with who, when and a remark. |
| Reschedule appointment | Staff, Owner | Creates a new linked appointment. The old one becomes *Rescheduled*. Includes the conflict check. |
| Print appointment slip | Staff, Owner | A5 slip with the reference code. Print or save as PDF. |
| Add / edit client | Staff, Owner | Duplicate-mobile warning. |
| Archive client | Owner | Archive, never delete. History is kept. |
| Manage services, hours, sets, photographers | Owner | Staff can view only. |
| Manage staff accounts | Owner | Create, deactivate, reset password. |
| View activity log | Owner | Audit trail by user and date. |
| Back up and restore data | Owner | Timestamped `.sql` files. Reminder after 7 days without a backup. |
| Set up studio (first run) | Owner | Only when no Owner account exists yet. |
