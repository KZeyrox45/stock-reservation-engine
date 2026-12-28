# Domain Model

Status: draft. Scope: MVP.

## Glossary

| Term | Meaning |
|---|---|
| SKU | Identifier of one sellable item variant (for example, a black T-shirt, size M). |
| On-hand quantity | Units physically present in the warehouse. |
| Reserved quantity | Units promised to active reservations but not yet shipped. |
| Available quantity | `on-hand - reserved`. The amount that may still be promised to a new reservation. |
| Stock movement | One immutable record of a change to on-hand quantity. Types: `RECEIPT`, `ISSUE`, `ADJUSTMENT`. |
| Reservation | A promise to hold a quantity of one SKU for a channel. |
| Channel | A source of reservations (for example, a marketplace or a live-stream shop). |
| Allocation policy | The rule that decides how stock is shared between channels. MVP: one shared pool. |
| Idempotency key | A client-supplied key that makes a repeated request produce the same result without a second effect. |

## Quantities

```
available = on_hand - reserved
```

| Operation | on_hand | reserved | available |
|---|---|---|---|
| Receipt of q units | +q | 0 | +q |
| Reserve q units (requires available >= q) | 0 | +q | -q |
| Confirm a reservation of q units (ships the goods) | -q | -q | 0 |
| Cancel or expire a reservation of q units | 0 | -q | +q |
| Adjustment of d units (requires available + d >= 0) | +d | 0 | +d |

## Reservation lifecycle

```mermaid
stateDiagram-v2
    [*] --> ACTIVE: reserve
    ACTIVE --> CONFIRMED: confirm
    ACTIVE --> CANCELLED: cancel
    ACTIVE --> EXPIRED: expiry time reached
    CONFIRMED --> [*]
    CANCELLED --> [*]
    EXPIRED --> [*]
```

## Invariants

1. Available quantity is never negative.
2. Every change to on-hand quantity is recorded as a stock movement. Movements are never updated or deleted.
3. A reservation can only leave the `ACTIVE` state once. `CONFIRMED`, `CANCELLED`, and `EXPIRED` are final.
4. An expired reservation cannot be confirmed, even if the background job that marks it as expired has not run yet.
5. Repeating a request with the same idempotency key does not apply its effect twice.

## Worked example

SKU `TSHIRT-M-BLACK`, starting with 10 units received.

| Event | On-hand | Reserved | Available |
|---|---|---|---|
| Receipt of 10 units | 10 | 0 | 10 |
| Reservation #1 for 3 units | 10 | 3 | 7 |
| Reservation #2 for 5 units | 10 | 8 | 2 |
| Reservation #3 for 4 units | 10 | 8 | 2 (rejected: 4 > 2) |
| Confirm reservation #1 | 7 | 5 | 2 |
| Cancel reservation #2 | 7 | 0 | 7 |

## Open questions

None at the moment.

Resolved:

- Stock is stored as counters plus a movement ledger ([ADR 0002](adr/0002-stock-counters-with-movement-ledger.md)).
- The database is PostgreSQL ([ADR 0001](adr/0001-use-postgresql.md)).
- Expiry is applied by a background job, and confirm also rejects expired reservations ([ADR 0004](adr/0004-reservation-expiry-and-lock-ordering.md)).
- Idempotency keys are kept for 24 hours; the rules are in the [API contract](03-api-contract.md).
