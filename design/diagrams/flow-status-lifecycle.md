# LenSync: Appointment Status Lifecycle

*Design Pack v1 · LenSync project · December 2026 · PLAN.md §6.4*

Every arrow is written to `appointment_status_log` (who, when, remark). **Active** statuses (Pending, Confirmed, Checked-in) block their time slot. The other statuses free it.

This version fills the gaps in the plan's first sketch: Pending can also be rescheduled or marked no-show. **These transitions need the client's confirmation** (VERIFY.md question 12).

```mermaid
stateDiagram-v2
  direction LR
  [*] --> Pending : booked
  Pending --> Confirmed : confirm
  Confirmed --> CheckedIn : check in
  CheckedIn --> Completed : complete
  Pending --> Cancelled : cancel + reason
  Confirmed --> Cancelled : cancel + reason
  Pending --> NoShow : no-show (after start)
  Confirmed --> NoShow : no-show (after start)
  Pending --> Rescheduled : reschedule
  Confirmed --> Rescheduled : reschedule
  Completed --> [*]
  Cancelled --> [*]
  NoShow --> [*]
  Rescheduled --> [*]

  CheckedIn : Checked-in
  NoShow : No-show

  note right of Rescheduled
    New linked appointment,
    Pending, new reference code.
    Old record keeps its code
    and points to the new one.
  end note
```

## Transition table (source for the unit tests)

| From → To | Action | Who | Rule |
|---|---|---|---|
| (new) → Pending | Book | Staff, Owner | Passes the conflict check |
| Pending → Confirmed | Confirm | Staff, Owner | |
| Confirmed → Checked-in | Check in | Staff, Owner | On the appointment day |
| Checked-in → Completed | Complete | Staff, Owner | |
| Pending / Confirmed → Cancelled | Cancel | Staff, Owner | Reason required |
| Pending / Confirmed → No-show | Mark no-show | Staff, Owner | Only after the start time |
| Pending / Confirmed → Rescheduled | Reschedule | Staff, Owner | New slot passes the conflict check, in the same transaction |
| Completed, Cancelled, No-show, Rescheduled → anything | – | – | Final. No further changes. |
