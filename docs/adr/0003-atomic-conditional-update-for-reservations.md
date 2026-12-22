# ADR 0003: Prevent overselling with an atomic conditional update

- Status: Accepted
- Date: 2026-12-22

## Context

Several channels may reserve the last units of a SKU at the same time. The engine must never let available stock go below zero.

## Decision

Take stock with a single statement that checks and updates in one step:

```sql
UPDATE stock_levels
SET reserved = reserved + @qty, updated_at = now()
WHERE sku_id = @sku_id AND on_hand - reserved >= @qty;
```

If it affects one row, the reservation succeeds. If it affects zero rows, the request is rejected. Under `READ COMMITTED`, a concurrent writer waits for the row lock and then re-evaluates the `WHERE` condition against the latest committed row, so two requests cannot both take the last units.

As defence in depth, `stock_levels` also has a `CHECK (reserved <= on_hand)` constraint.

## Consequences

- No explicit locks or retry loops in application code.
- Requests for the same SKU are serialized by the row lock. Throughput for one very hot SKU is limited by that lock. This is measured in the load tests.
- A reservation covers one SKU. Reserving several SKUs in one request is out of scope for the MVP, which also avoids lock-ordering deadlocks.

## Alternatives considered

- Pessimistic locking (`SELECT ... FOR UPDATE`, then check and update): more code, and it can deadlock when several rows are locked in different orders.
- Optimistic locking with a version column and retries: many retries when many requests contend for the same SKU.

The two alternatives will be implemented later as benchmark experiments and compared with this decision using load-test results.
