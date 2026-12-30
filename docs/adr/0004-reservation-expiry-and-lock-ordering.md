# ADR 0004: Apply expiry with a background job and a fixed lock order

- Status: Accepted
- Date: 2026-12-27

## Context

A reservation holds stock until it is confirmed, cancelled, or expires. Expired reservations must release their stock, and the engine must not deadlock when confirm, cancel, expiry, and new reservations touch the same rows.

## Decision

Expiry is applied by a background service that runs every few seconds. It is configured with `ReservationExpiry:IntervalSeconds` (default 5), `ReservationExpiry:BatchSize` (default 100) and `ReservationExpiry:Enabled` (default true; the integration tests switch it off and call the expirer directly). In each run it claims a batch of `ACTIVE` reservations whose `expires_at` has passed, using `FOR UPDATE SKIP LOCKED`, marks them `EXPIRED`, and decreases `reserved` on the affected stock levels in ascending `sku_id` order.

Confirm does not rely on the job: it rejects any reservation whose `expires_at` has passed, even if the job has not marked it `EXPIRED` yet.

Every transaction that touches both a reservation and its stock level locks them in the same order: the `reservations` row first, then the `stock_levels` row. Reserving takes the `stock_levels` row first and then inserts a new reservation row. A row that does not exist yet cannot be locked by anyone else, so this cannot form a cycle with the others.

## Consequences

- Stock of an expired reservation is released up to one job interval late, so available stock can be understated for a short time.
- Until the job runs, reading an expired reservation still shows `ACTIVE` with an `expiresAt` in the past.
- Several instances of the service can run safely because `SKIP LOCKED` never waits for rows that another instance holds.
- The job is a hosted service inside the API process. It stops when the API stops, and missed runs are caught up by the next run.

## Alternatives considered

- Lazy expiry inside the reserve path: no background job, but every reservation pays the cost and the code becomes harder to reason about.
- A database-side scheduler such as the `pg_cron` extension: not available in the plain PostgreSQL image used here.
- In-memory timers per reservation: lost when the process restarts.
