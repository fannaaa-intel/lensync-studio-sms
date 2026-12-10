# LenSync: Use-Case Diagram

*Design Pack v1 · LenSync project · December 2026 · updated for v1.7 (December 10, 2026) · replaces the prototype's single-actor diagram (PLAN.md §1.1 H)*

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
      U7(["Copy reminder message"])
      U8(["Save package poster (image)"])
      U9(["Reset password with emailed code"])
      U10(["Mark session completed"])
      U11(["Cancel appointment (with reason)"])
      U12(["View dashboard"])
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
      A3(["Manage hours, closed dates, daily limits"])
      A4(["Manage staff accounts"])
      A5(["Archive client"])
      A6(["View activity log"])
      A7(["Back up and restore data"])
      A8(["Edit studio profile and slip terms"])
      A9(["Set up email for reset codes"])
    end
  end

  STAFF --- U1 & U2 & U3 & U5 & U7 & U8 & U9 & U10
  STAFF --- U11 & U12 & U13 & U14 & U15 & U16 & U17
  OWNER --- A1 & A2 & A3 & A4 & A5 & A6 & A7 & A8 & A9

  U3 -.->|extend| U4
  U5 -.->|include| U6
  U13 -.->|include| U6
  U12 -.->|include| U3
  U5 -.->|extend| U14

  classDef actor fill:#1E1A17,stroke:#1E1A17,color:#F7F2EA
  classDef uc fill:#F7F2EA,stroke:#4A423B,color:#1E1A17
  classDef ownerUc fill:#F6DDD5,stroke:#C2492F,color:#1E1A17
  classDef incl fill:#DCEBE1,stroke:#3E7C59,color:#1E1A17
  class STAFF,OWNER actor
  class U1,U2,U3,U4,U5,U7,U8,U9,U10,U11,U12,U13,U14,U15,U16,U17 uc
  class U6 incl
  class A1,A2,A3,A4,A5,A6,A7,A8,A9 ownerUc
```

## Use-case summary

| Use case | Actor | Notes |
|---|---|---|
| Sign in / sign out | Staff, Owner | 5 failed attempts lock the account for 5 minutes. Auto-lock after 15 idle minutes. |
| Change own password | Staff, Owner | Forced on first sign-in and after the Owner resets a password. |
| View dashboard | Staff, Owner | KPIs, the availability month and the upcoming Pending appointments (v1.7). |
| Check availability | Staff, Owner | Duration-aware month calendar and time list (PLAN.md §6.5A), on the Dashboard and in the booking drawer. |
| Copy free times | Staff, Owner | Ready-to-paste text for Messenger or SMS. No gateway. |
| Book appointment | Staff, Owner | Always **includes** *Check for conflicts* (overlap, buffer, hours, closed dates, daily limit). Date and time come only from the availability calendar. The client is added in Clients first. |
| Mark session completed / cancel | Staff, Owner | v1.7: Pending → Completed (from the session day) or Cancelled (with a reason). Every change is written to the status log with who, when and a remark. |
| Copy reminder message | Staff, Owner | Ready-to-paste text with the date, time, package and reference code, for a Pending booking. |
| Reschedule appointment | Staff, Owner | Creates a new linked appointment. The old one becomes *Rescheduled*. Includes the conflict check. |
| Print appointment slip | Staff, Owner | A5 slip with the reference code and the studio's terms and conditions. Print or save as PDF. |
| Add / edit client | Staff, Owner | Duplicate-mobile warning. |
| Archive client | Owner | Archive, never delete. History is kept. |
| Manage hours, closed dates, daily limits | Owner | Staff can view only. One studio space: no sets (v1.2), no photographers (v1.5). |
| Save package poster (image) | Staff, Owner | 1080 × 1080 PNG of a package's marketing card; Export all posters (v1.7). |
| Edit studio profile and slip terms | Owner | Name, contact, logo, reference prefix, times, and the terms printed on the slip (v1.7). |
| Reset password with emailed code | Staff, Owner | From the sign-in screen, once the Owner has set up Email (v1.4). |
| Set up email for reset codes | Owner | The studio's Gmail with an app password (stored with DPAPI). Never emails clients. |
| Manage staff accounts | Owner | Create, deactivate / activate, reset password. |
| View activity log | Owner | Audit trail by user and date. |
| Back up and restore data | Owner | Back up now and Restore (v1.7); timestamped `.sql` files, XAMPP found automatically. Reminder after 7 days without a backup. |
| Set up studio (first run) | Owner | Only when no Owner account exists yet. |
