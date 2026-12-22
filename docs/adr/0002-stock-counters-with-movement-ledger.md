# ADR 0002: Store stock as counters plus an immutable movement ledger

- Status: Accepted
- Date: 2026-12-22

## Context

A reservation must check available stock quickly and atomically. Stock changes must also be auditable.

## Decision

Keep two things:

1. A counter row per SKU in `stock_levels` (`on_hand`, `reserved`). It is the fast path used by every reservation.
2. An append-only `stock_movements` table that records every change to `on_hand`. Rows are never updated or deleted.

Both are updated in the same database transaction. Changes to `reserved` are recorded by the lifecycle timestamps of the `reservations` table.

## Consequences

- Checking availability reads a single row.
- The counters can drift from the ledger if the code has a bug. Automated consistency checks (see the data model document) must verify that `on_hand` equals the sum of movements and `reserved` equals the sum of active reservations.
- Every write touches two or three tables, so transactions must be kept short.

## Alternatives considered

- Derive stock only from the ledger (sum of movements): simple concept, but every reservation would aggregate many rows and contend on them.
