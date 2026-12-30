# Data Model

Status: draft. Database: PostgreSQL (see [ADR 0001](adr/0001-use-postgresql.md)). This is a design sketch; the real schema will be created by migrations.

## Entity relationships

```mermaid
erDiagram
    SKUS ||--|| STOCK_LEVELS : has
    SKUS ||--o{ STOCK_MOVEMENTS : records
    SKUS ||--o{ RESERVATIONS : "is reserved by"
    CHANNELS ||--o{ RESERVATIONS : creates
    CHANNELS ||--o{ IDEMPOTENCY_KEYS : scopes
    RESERVATIONS ||--o{ STOCK_MOVEMENTS : "issues stock when confirmed"
```

## Tables

### skus

| Column | Type | Notes |
|---|---|---|
| id | bigint, identity | Primary key |
| code | text | Not null, unique. Public identifier, for example `TSHIRT-M-BLACK` |
| name | text | Not null |
| created_at | timestamptz | Not null, default `now()` |

### stock_levels

One row per SKU, created together with the SKU with zero quantities.

| Column | Type | Notes |
|---|---|---|
| sku_id | bigint | Primary key, foreign key to `skus` |
| on_hand | integer | Not null |
| reserved | integer | Not null, default 0 |
| updated_at | timestamptz | Not null, default `now()` |

Constraints: `on_hand >= 0`, `reserved >= 0`, `reserved <= on_hand`. The last one means available stock can never be negative, even if application code has a bug.

### stock_movements

Append-only ledger of every change to `on_hand`.

| Column | Type | Notes |
|---|---|---|
| id | bigint, identity | Primary key |
| sku_id | bigint | Not null, foreign key to `skus` |
| movement_type | text | `RECEIPT`, `ISSUE` or `ADJUSTMENT` |
| quantity_delta | integer | Signed change to `on_hand`, never 0 |
| reservation_id | uuid | Null. Set for the `ISSUE` created by confirming a reservation |
| note | text | Null |
| created_at | timestamptz | Not null, default `now()` |

Constraints: `RECEIPT` has a positive delta, `ISSUE` has a negative delta, `ADJUSTMENT` can be either sign.
Index: `(sku_id, created_at)` for history queries.

### channels

| Column | Type | Notes |
|---|---|---|
| id | bigint, identity | Primary key |
| code | text | Not null, unique |
| name | text | Not null |

### reservations

| Column | Type | Notes |
|---|---|---|
| id | uuid | Primary key, default `gen_random_uuid()`. Exposed through the API |
| sku_id | bigint | Not null, foreign key to `skus` |
| channel_id | bigint | Not null, foreign key to `channels` |
| quantity | integer | Not null, greater than 0 |
| status | text | `ACTIVE`, `CONFIRMED`, `CANCELLED` or `EXPIRED` |
| expires_at | timestamptz | Not null |
| created_at | timestamptz | Not null, default `now()` |
| resolved_at | timestamptz | Null while `ACTIVE`, set when the status becomes final |

Constraint: `(status = 'ACTIVE') = (resolved_at IS NULL)`.
Indexes: partial index on `(expires_at)` where `status = 'ACTIVE'` for the expiry job; partial index on `(sku_id)` where `status = 'ACTIVE'` for consistency checks.

### idempotency_keys

Behavior is described in the [API contract](03-api-contract.md). Keys are kept for 24 hours and removed by a cleanup job.

| Column | Type | Notes |
|---|---|---|
| channel_id | bigint | Part of the primary key, foreign key to `channels` |
| idempotency_key | text | Part of the primary key |
| request_hash | text | Not null. Detects the same key used with a different request |
| response_status | integer | Null until the request completes. Stored result, replayed on retries |
| response_body | jsonb | Null until the request completes. Stored result, replayed on retries |
| created_at | timestamptz | Not null, default `now()` |

The primary key makes two simultaneous requests with the same key conflict in the database: the second insert waits for the first transaction to finish, then replays its stored result. The key is inserted in the same transaction that reserves the stock, so a rolled-back request leaves no key behind.

## Foreign key indexes

EF Core also creates plain indexes on foreign key columns that no other index covers: `reservations.channel_id` and `stock_movements.reservation_id`. They are not part of the design above and are harmless. `reservations.sku_id` is covered by the partial index on active reservations.

## Core operations

Each operation runs in one transaction at the default `READ COMMITTED` isolation level. See [ADR 0003](adr/0003-atomic-conditional-update-for-reservations.md).

### Reserve

```sql
UPDATE stock_levels
SET reserved = reserved + @qty, updated_at = now()
WHERE sku_id = @sku_id AND on_hand - reserved >= @qty;
-- 0 rows affected: reject, not enough available stock

INSERT INTO reservations (sku_id, channel_id, quantity, status, expires_at)
VALUES (@sku_id, @channel_id, @qty, 'ACTIVE', now() + @ttl)
RETURNING id;
```

### Confirm

```sql
UPDATE reservations
SET status = 'CONFIRMED', resolved_at = now()
WHERE id = @id AND status = 'ACTIVE' AND expires_at > now()
-- 1 row affected: read sku_id and quantity of the reservation (this transaction holds its row lock)
-- 0 rows affected: read the reservation to explain why. Already CONFIRMED: answer 200 with the
-- current state. Not found: 404. Any other state, or ACTIVE but expired: 409.

UPDATE stock_levels
SET on_hand = on_hand - @qty, reserved = reserved - @qty, updated_at = now()
WHERE sku_id = @sku_id;

INSERT INTO stock_movements (sku_id, movement_type, quantity_delta, reservation_id)
VALUES (@sku_id, 'ISSUE', -@qty, @id);
```

### Cancel and expire

Same as confirm, with these differences: the status becomes `CANCELLED` or `EXPIRED`, only `reserved` decreases, and no movement is written. Expiry is applied by a background job; confirm already rejects expired reservations by itself.

### Expire (background job)

One transaction handles one batch.

```sql
-- Claim a batch of due reservations. Rows held by another transaction are skipped, never waited for.
SELECT * FROM reservations
WHERE status = 'ACTIVE' AND expires_at <= now()
ORDER BY expires_at
LIMIT @batch_size
FOR UPDATE SKIP LOCKED;

-- The claimed reservations are marked EXPIRED with resolved_at = now(). Then, for each SKU in
-- ascending sku_id order:
UPDATE stock_levels
SET reserved = reserved - @quantity, updated_at = now()
WHERE sku_id = @sku_id;
```

### Receipt and adjustment

```sql
UPDATE stock_levels
SET on_hand = on_hand + @delta, updated_at = now()
WHERE sku_id = @sku_id AND on_hand + @delta - reserved >= 0;
-- 0 rows affected: reject, the change would make available stock negative

INSERT INTO stock_movements (sku_id, movement_type, quantity_delta, note)
VALUES (@sku_id, @type, @delta, @note);
```

## Lock ordering

Every transaction that touches both a reservation and its stock level locks them in the same order: the `reservations` row first (through the conditional status `UPDATE`), then the `stock_levels` row. Confirm, cancel, and expiry follow this order. Reserve takes the `stock_levels` row first and then inserts a new reservation row; nobody else can hold a lock on a row that does not exist yet, so it cannot form a cycle with the others. The expiry job claims reservations with `FOR UPDATE SKIP LOCKED`, so it never waits for a row locked by another transaction, and it updates stock levels in ascending `sku_id` order. See [ADR 0004](adr/0004-reservation-expiry-and-lock-ordering.md).

## Consistency checks

Both queries must return zero rows. They are used by automated tests after concurrent runs.

```sql
-- on_hand must equal the sum of movements
SELECT l.sku_id
FROM stock_levels l
LEFT JOIN stock_movements m ON m.sku_id = l.sku_id
GROUP BY l.sku_id, l.on_hand
HAVING l.on_hand <> COALESCE(SUM(m.quantity_delta), 0);

-- reserved must equal the sum of active reservations
SELECT l.sku_id
FROM stock_levels l
LEFT JOIN reservations r ON r.sku_id = l.sku_id AND r.status = 'ACTIVE'
GROUP BY l.sku_id, l.reserved
HAVING l.reserved <> COALESCE(SUM(r.quantity), 0);
```
