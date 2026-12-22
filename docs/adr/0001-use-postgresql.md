# ADR 0001: Use PostgreSQL as the database

- Status: Accepted
- Date: 2026-12-22

## Context

The engine must keep stock counters correct under concurrent writes, so it needs a relational database with row-level locking and transactions. The project must be free to run and to deploy publicly. The main candidates were PostgreSQL and SQL Server.

## Decision

Use PostgreSQL. The exact version is pinned in the project setup step, after checking compatibility with the .NET and driver versions in use.

## Consequences

- No licensing restriction or edition limit when the project is deployed publicly.
- Locking and returning-clause syntax is PostgreSQL-specific (`FOR UPDATE`, `RETURNING`). The concepts (transactions, isolation levels, indexes, deadlocks) transfer to SQL Server, but raw SQL would need porting.
- The default isolation level is `READ COMMITTED`. The concurrency strategy in ADR 0003 is designed around it.

## Alternatives considered

- SQL Server: the Developer edition may not be used in production, and the free Express edition has size limits. Container images are heavier on Windows.
