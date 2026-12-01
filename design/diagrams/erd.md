# LenSync: Entity-Relationship Diagram and Data Dictionary

*Design Pack v1 · LenSync project · December 2026 · PLAN.md §12*

Database `lensync_db` · InnoDB · `utf8mb4` with `utf8mb4_unicode_ci` on the database and every table (this collation exists on both MariaDB 10.4 and MySQL 8).

```mermaid
erDiagram
  users ||--o{ clients : "creates"
  users ||--o{ appointments : "books"
  users ||--o{ appointment_status_log : "changes status"
  users |o--o{ audit_log : "performs"
  clients ||--o{ appointments : "has"
  packages ||--o{ appointments : "booked as"
  studio_sets ||--o{ appointments : "hosts"
  photographers |o--o{ appointments : "shoots"
  appointments |o--o| appointments : "rescheduled from"
  appointments ||--o{ appointment_addons : "includes"
  addons ||--o{ appointment_addons : "added as"
  appointments ||--o{ appointment_status_log : "history"

  studio_profile {
    TINYINT profile_id PK "always 1"
    VARCHAR studio_name
    VARCHAR address
    VARCHAR contact_no
    VARCHAR email
    MEDIUMBLOB logo
    VARCHAR ref_prefix "default LS"
    TINYINT slot_step_min "default 5"
    TINYINT buffer_min "default 5"
    SMALLINT idle_lock_min "default 15"
    DATETIME updated_at
  }
  business_hours {
    TINYINT weekday PK "1-7"
    TIME opens_at
    TIME closes_at
    TINYINT is_closed
  }
  closed_dates {
    DATE closed_date PK
    VARCHAR reason
  }
  users {
    INT user_id PK
    VARCHAR full_name
    VARCHAR username UK
    CHAR password_hash "bcrypt"
    ENUM role "OWNER, STAFF"
    TINYINT is_active
    TINYINT must_change_pw
    TINYINT failed_attempts
    DATETIME locked_until
    DATETIME last_login_at
    DATETIME created_at
  }
  clients {
    INT client_id PK
    VARCHAR full_name
    CHAR mobile_no "09XXXXXXXXX, indexed"
    VARCHAR email
    VARCHAR social_handle
    TEXT notes
    TINYINT is_archived
    INT created_by FK
    DATETIME created_at
    DATETIME updated_at
  }
  packages {
    INT package_id PK
    VARCHAR name UK
    VARCHAR category
    DECIMAL base_price
    SMALLINT duration_min
    TINYINT pax_included
    TINYINT backdrops_included
    TINYINT prints_included
    TEXT description
    TINYINT is_active
  }
  addons {
    INT addon_id PK
    VARCHAR name UK
    VARCHAR unit_label
    DECIMAL price
    SMALLINT extra_min
    TINYINT is_active
  }
  studio_sets {
    INT set_id PK
    VARCHAR name UK
    CHAR color_hex
    VARCHAR description
    TINYINT is_active
  }
  photographers {
    INT photographer_id PK
    VARCHAR full_name
    TINYINT is_active
  }
  appointments {
    INT appointment_id PK
    VARCHAR ref_code UK "LS-YYMM-####"
    INT client_id FK
    INT package_id FK
    INT set_id FK
    INT photographer_id FK "nullable"
    TINYINT pax_count
    DATETIME start_at
    DATETIME end_at
    ENUM status
    DECIMAL quoted_total "snapshot"
    TEXT notes
    VARCHAR cancel_reason
    INT rescheduled_from_id FK "nullable"
    INT created_by FK
    DATETIME created_at
    DATETIME updated_at
  }
  appointment_addons {
    INT appointment_id PK, FK
    INT addon_id PK, FK
    TINYINT qty
    DECIMAL unit_price "snapshot"
    SMALLINT extra_min "snapshot"
  }
  appointment_status_log {
    INT log_id PK
    INT appointment_id FK
    ENUM from_status "NULL on create"
    ENUM to_status
    VARCHAR remark
    INT changed_by FK
    DATETIME changed_at
  }
  audit_log {
    INT audit_id PK
    INT user_id FK "nullable"
    VARCHAR action
    VARCHAR entity
    INT entity_id
    TEXT details
    DATETIME created_at
  }
```

`studio_profile`, `business_hours` and `closed_dates` are configuration tables with no foreign keys. `AvailabilityService` and `SchedulingService` read them on every check.

## Data dictionary

All `*_id` keys are `INT UNSIGNED AUTO_INCREMENT`, and every foreign key uses exactly the same type. Flags are `TINYINT(1)`. Money is `DECIMAL(10,2)`. Times are studio-local `DATETIME` without fractional seconds. Column sizes are **proposed** and will be fixed in `schema.sql` (Sprint 1).

### studio_profile (one row)
| Column | Type | Null | Key | Notes |
|---|---|:-:|:-:|---|
| profile_id | TINYINT UNSIGNED | – | PK | `CHECK (profile_id = 1)` |
| studio_name | VARCHAR(120) | – | | Shown in header, slip, messages |
| address / contact_no / email | VARCHAR(200) / VARCHAR(20) / VARCHAR(120) | ✓ | | |
| logo | MEDIUMBLOB | ✓ | | ≤ 512 KB, resized on upload |
| ref_prefix | VARCHAR(4) | – | | Default `LS` |
| slot_step_min / buffer_min | TINYINT UNSIGNED | – | | Defaults 5 / 5 |
| idle_lock_min | SMALLINT UNSIGNED | – | | Default 15 |
| updated_at | DATETIME | – | | Auto-updated |

### business_hours / closed_dates
| Column | Type | Null | Key | Notes |
|---|---|:-:|:-:|---|
| weekday | TINYINT UNSIGNED | – | PK | ISO: 1 = Monday … 7 = Sunday |
| opens_at / closes_at | TIME | ✓ | | `CHECK (opens_at < closes_at OR is_closed = 1)` |
| is_closed | TINYINT(1) | – | | Weekly rest day |
| closed_date | DATE | – | PK | One row per closed date |
| reason | VARCHAR(120) | ✓ | | Shown on hover in the calendar |

### users
| Column | Type | Null | Key | Notes |
|---|---|:-:|:-:|---|
| user_id | INT UNSIGNED | – | PK | |
| full_name | VARCHAR(120) | – | | Shown in the header |
| username | VARCHAR(40) | – | UQ | |
| password_hash | CHAR(60) | – | | BCrypt, cost 11 |
| role | ENUM('OWNER','STAFF') | – | | |
| is_active / must_change_pw | TINYINT(1) | – | | Deactivate, never delete |
| failed_attempts | TINYINT UNSIGNED | – | | 5 failures → locked 5 min |
| locked_until / last_login_at | DATETIME | ✓ | | |
| created_at | DATETIME | – | | |

### clients
| Column | Type | Null | Key | Notes |
|---|---|:-:|:-:|---|
| client_id | INT UNSIGNED | – | PK | |
| full_name | VARCHAR(120) | – | | |
| mobile_no | CHAR(11) | – | IDX | Normalized `09XXXXXXXXX`; duplicate warning |
| email | VARCHAR(120) | ✓ | | |
| social_handle | VARCHAR(120) | ✓ | | Facebook / Messenger name |
| notes | TEXT | ✓ | | |
| is_archived | TINYINT(1) | – | | Archive only, Owner only |
| created_by | INT UNSIGNED | – | FK users | |
| created_at / updated_at | DATETIME | – | | |

### packages / addons
| Column | Type | Null | Key | Notes |
|---|---|:-:|:-:|---|
| package_id | INT UNSIGNED | – | PK | |
| name | VARCHAR(80) | – | UQ | |
| category | VARCHAR(20) | – | | Solo, Group, Family, Kids, Promo, Event |
| base_price | DECIMAL(10,2) | – | | |
| duration_min | SMALLINT UNSIGNED | – | | `CHECK (duration_min > 0)`; drives availability |
| pax_included / backdrops_included / prints_included | TINYINT UNSIGNED | – | | |
| description | TEXT | ✓ | | |
| is_active | TINYINT(1) | – | | Deactivate, never delete |
| addon_id | INT UNSIGNED | – | PK | |
| name / unit_label | VARCHAR(80) / VARCHAR(20) | – | UQ / | |
| price | DECIMAL(10,2) | – | | |
| extra_min | SMALLINT UNSIGNED | – | | 0 if the add-on adds no time |

### studio_sets / photographers
| Column | Type | Null | Key | Notes |
|---|---|:-:|:-:|---|
| set_id | INT UNSIGNED | – | PK | The "servers" of the schedule |
| name | VARCHAR(60) | – | UQ | |
| color_hex | CHAR(7) | – | | Lane color in timelines |
| description | VARCHAR(200) | ✓ | | |
| photographer_id | INT UNSIGNED | – | PK | Optional resource, not a login |
| full_name | VARCHAR(120) | – | | |
| is_active | TINYINT(1) | – | | |

### appointments
| Column | Type | Null | Key | Notes |
|---|---|:-:|:-:|---|
| appointment_id | INT UNSIGNED | – | PK | |
| ref_code | VARCHAR(16) | – | UQ | `LS-YYMM-####`, printed on the slip |
| client_id / package_id / set_id | INT UNSIGNED | – | FK | |
| photographer_id | INT UNSIGNED | ✓ | FK | |
| pax_count | TINYINT UNSIGNED | – | | |
| start_at / end_at | DATETIME | – | IDX | `CHECK (end_at > start_at)`; end = start + package + add-on minutes |
| status | ENUM('PENDING','CONFIRMED','CHECKED_IN','COMPLETED','CANCELLED','NO_SHOW','RESCHEDULED') | – | IDX | |
| quoted_total | DECIMAL(10,2) | – | | Snapshot at booking (pending Q1) |
| notes | TEXT | ✓ | | |
| cancel_reason | VARCHAR(200) | ✓ | | Required when cancelled |
| rescheduled_from_id | INT UNSIGNED | ✓ | FK self | Links the new booking to the old one |
| created_by | INT UNSIGNED | – | FK users | |
| created_at / updated_at | DATETIME | – | | |

Indexes: `(set_id, start_at)`, `(status, start_at)`, `(client_id)`, `(photographer_id, start_at)`.

### appointment_addons / appointment_status_log / audit_log
| Column | Type | Null | Key | Notes |
|---|---|:-:|:-:|---|
| appointment_id + addon_id | INT UNSIGNED | – | PK, FK | Composite key |
| qty | TINYINT UNSIGNED | – | | `CHECK (qty >= 1)` |
| unit_price / extra_min | DECIMAL(10,2) / SMALLINT UNSIGNED | – | | Snapshots |
| log_id | INT UNSIGNED | – | PK | |
| from_status / to_status | same ENUM as appointments | ✓ / – | | `from_status` is NULL on create |
| remark | VARCHAR(200) | ✓ | | e.g. cancel reason |
| changed_by / changed_at | INT UNSIGNED / DATETIME | – | FK users | |
| audit_id | INT UNSIGNED | – | PK | |
| user_id | INT UNSIGNED | ✓ | FK users | NULL for failed or unknown logins |
| action / entity / entity_id | VARCHAR(40) / VARCHAR(40) / INT UNSIGNED | – / – / ✓ | | |
| details | TEXT | ✓ | | Never contains passwords |
| created_at | DATETIME | – | | |

**Open items (VERIFY.md, awaiting decision):** a `ref_counters` table so two PCs never generate the same reference code; a place to store `last_backup_at`; a `pax_max` column for packages such as Family/Barkada (4–6).
