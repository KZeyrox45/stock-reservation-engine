# API Contract

Status: draft. The machine-readable contract is [openapi.yaml](openapi.yaml).

## Conventions

- Base path: `/api/v1`. All bodies are JSON (`application/json`).
- Timestamps are ISO 8601 in UTC (for example `2026-12-22T10:15:30Z`).
- Reservations are identified by a UUID. SKUs are identified by their `code`.
- Errors use Problem Details ([RFC 9457](https://www.rfc-editor.org/rfc/rfc9457)) with the media type `application/problem+json`. The `type` field is a stable, machine-readable identifier (see "Error types").

## Endpoints

| Method and path | Purpose | Success |
|---|---|---|
| `POST /channels` | Create a sales channel | `201` |
| `GET /channels/{code}` | Get a channel | `200` |
| `POST /skus` | Create a SKU with zero stock | `201` |
| `GET /skus/{code}` | Get a SKU with on-hand, reserved and available quantities | `200` |
| `POST /skus/{code}/stock-movements` | Record a `RECEIPT` or an `ADJUSTMENT` | `201` |
| `GET /skus/{code}/stock-movements` | List movements, newest first (`limit`, `before`) | `200` |
| `POST /reservations` | Reserve stock for a channel (requires `Idempotency-Key`) | `201` |
| `GET /reservations/{id}` | Get a reservation | `200` |
| `POST /reservations/{id}/confirm` | Confirm a reservation (ships the goods) | `200` |
| `POST /reservations/{id}/cancel` | Cancel a reservation | `200` |

`ISSUE` movements are never created directly. They are created by confirming a reservation.

## Channels

A channel must exist before it can reserve stock. Create it with `POST /channels`. Channel codes and names follow the same rules as SKU codes and names. Reserving for an unknown `channelCode` returns `404`.

## Reservation rules

- `ttlSeconds` is optional. Default 900 (15 minutes), minimum 30, maximum 86400.
- A reservation is `ACTIVE` until it is confirmed, cancelled, or expired (see the lifecycle in the domain model).
- Expired reservations are marked `EXPIRED` and release their stock by a background job that runs every few seconds (see [ADR 0004](adr/0004-reservation-expiry-and-lock-ordering.md)). Until it runs, reading the reservation still shows `ACTIVE` with an `expiresAt` in the past.
- Confirming an expired reservation is rejected, even if the background job has not marked it `EXPIRED` yet.
- Repeating a transition that already happened (confirm a `CONFIRMED` reservation, cancel a `CANCELLED` one) returns `200` with the current state, so clients can retry safely.
- A conflicting transition (confirm a `CANCELLED` or `EXPIRED` reservation, cancel a `CONFIRMED` one, and so on) returns `409`.
- Cancelling an `ACTIVE` reservation always succeeds, even if its expiry time has passed but the background job has not marked it `EXPIRED` yet.

## Idempotency

`POST /reservations` requires the `Idempotency-Key` header: a client-generated string of 1 to 255 characters, for example a UUID. The key is scoped to the channel (`channelCode` in the body), so two channels can use the same key independently. Keys are kept for 24 hours.

| Situation | Result |
|---|---|
| Header is missing | `400` |
| New key | The request is processed and its response is stored |
| Same key, same body | The stored response is replayed (same status and body) with the header `Idempotency-Replayed: true` |
| Same key, different body | `422`. The server compares a hash of the request body |
| Server error (`5xx`) | Nothing is stored, so the client can retry with the same key |

Business-rule outcomes are deterministic, so they are stored and replayed too: a retried request that was rejected with `409` (insufficient stock) gets the same `409` back, even if stock has been received since. The client must use a new key to try again.

### Concurrent duplicates

The key is inserted in the same database transaction that reserves the stock, using the primary key of `idempotency_keys` (`channel_id`, `idempotency_key`). If a second request with the same key arrives while the first is still running, its insert waits until the first transaction finishes, then finds the stored result and replays it. This means the engine needs no separate "request in progress" state.

Note: the current IETF draft for the `Idempotency-Key` header (draft-ietf-httpapi-idempotency-key-header-09, November 2026) is still a work in progress, not a final standard. It suggests `400` for a missing key, `422` for a key reused with a different payload, and `409` for a retry that arrives while the original is still processing. This contract follows the first two. For concurrent duplicates it deliberately differs and waits instead of returning `409`. The wait behaviour is to be verified by the concurrency tests.

## Error types

| `type` | Status | Meaning |
|---|---|---|
| `/problems/validation-error` | 400 | Invalid body, parameter, or missing header |
| `/problems/not-found` | 404 | SKU, channel, or reservation does not exist |
| `/problems/duplicate-sku` | 409 | A SKU with this code already exists |
| `/problems/duplicate-channel` | 409 | A channel with this code already exists |
| `/problems/insufficient-stock` | 409 | Not enough available stock for the reservation or adjustment |
| `/problems/reservation-not-active` | 409 | The transition is not allowed in the current state, or the reservation has expired |
| `/problems/idempotency-key-reused` | 422 | The key was already used with a different request body |

## Out of scope for the MVP

- Authentication and authorization. Channels are identified only by `channelCode` in the request body. This is a known limitation of the MVP.
- Reservations that contain several SKUs.
- Listing or searching reservations.
- Rate limiting.
