# LenSync: Appointment Status Lifecycle

*Design Pack v1 · LenSync project · December 2026 · updated for v1.7 (December 10, 2026) · PLAN.md §6.4*

Every arrow is written to `appointment_status_log` (who, when, remark). Only **Pending** holds its time; the other three statuses are final and free the time.

**v1.7 (client revision):** four statuses only. The Confirm and Check-in steps were dropped, and there is no "No-show" (since v1.2): a client who never arrives is **Cancelled** with a reason such as "Did not arrive". Older databases are upgraded automatically: Confirmed and Checked-in bookings become Pending, and their log rows keep what happened in the remark ("Confirmed (before v1.7)").

```mermaid
stateDiagram-v2
  direction LR
  [*] --> Pending : booked
  Pending --> Completed : mark completed
  Pending --> Cancelled : cancel + reason
  Pending --> Rescheduled : reschedule
  Completed --> [*]
  Cancelled --> [*]
  Rescheduled --> [*]

  note right of Completed
    From the session's day on.
    Asks first: it is final.
  end note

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
| (new) → Pending | Book | Staff, Owner | Passes the conflict check and the daily limit |
| Pending → Completed | Mark completed | Staff, Owner | From the session's day on; asks for confirmation first |
| Pending → Cancelled | Cancel | Staff, Owner | Reason required (also for a client who didn't arrive) |
| Pending → Rescheduled | Reschedule | Staff, Owner | New time passes the conflict check, in the same transaction |
| Completed, Cancelled, Rescheduled → anything | – | – | Final. No further changes. |
