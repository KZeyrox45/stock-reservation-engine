# Stock Reservation Engine

[![CI](https://github.com/KZeyrox45/stock-reservation-engine/actions/workflows/ci.yml/badge.svg)](https://github.com/KZeyrox45/stock-reservation-engine/actions/workflows/ci.yml)

A multi-channel stock reservation engine. It keeps one shared stock per SKU, lets several sales channels reserve quantities at the same time, and guarantees that the available quantity never goes below zero (no overselling), even under concurrent load.

> Status: work in progress (design phase).

## Scope (MVP)

- SKU catalog and on-hand stock, with an immutable log of every stock movement
- Reservation lifecycle: reserve, confirm, cancel, expire
- Available quantity (on-hand minus reserved)
- One allocation policy: a shared pool for all channels
- REST API (ASP.NET Core) and a sales channel simulator
- Concurrency and load tests that prove no overselling

## Documentation

- [Domain model](docs/01-domain-model.md)
- [Data model](docs/02-data-model.md)
- [API contract](docs/03-api-contract.md) and [OpenAPI draft](docs/openapi.yaml)
- Architecture decision records: [docs/adr](docs/adr)

## Conventions

- All code, comments, documentation, and commit messages are written in English.
- Commits follow [Conventional Commits](https://www.conventionalcommits.org/).
- Work happens on short-lived branches (`feat/...`, `fix/...`, `docs/...`) merged into `main` through pull requests.

## License

[MIT](LICENSE)
