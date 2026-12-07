# PayFlow.Gateway

A Clean Architecture **.NET 8** payment gateway service implementing **idempotent payment authorization, settlement, void, and partial/full refunds**, backed by **SQL Server**, **Redis**, and **RabbitMQ** via the **Transactional Outbox Pattern**.

---

## Architecture Overview

```mermaid
flowchart LR
    Client["Merchant / Checkout"] -->|"POST /authorize + Idempotency-Key"| API["PayFlow.Api (.NET 8)"]
    API -->|"1. Fast Replay Check"| Redis["Redis Cache"]
    API -->|"2. Atomic Write (Tx + Outbox)"| SQL["SQL Server"]
    Worker["OutboxDispatcherService"] -->|"3. Poll Unpublished Events"| SQL
    Worker -->|"4. Publish Topic Event"| RMQ["RabbitMQ (payflow.payments.events)"]
```

### Key Engineering Decisions
1. **Two-Tier Idempotency (`Redis` + `SQL Unique Index`):** High-speed replay detection in Redis with graceful fallback to a composite unique index `(MerchantId, IdempotencyKey)` in SQL Server if Redis is unavailable or evicted.
2. **Transactional Outbox Pattern:** State changes (`Authorized`, `Settled`, `Voided`, `Refunded`) and domain events are committed in the same SQL transaction so events are never lost if RabbitMQ is temporarily unreachable.
3. **Strict Domain State Machine:** `PaymentTransaction` enforces all monetary invariants (`Money` value object, currency matching, refundable balance checks, valid state transitions).

---

## Project Structure

- `src/PayFlow.Domain` — Aggregate roots (`PaymentTransaction`, `OutboxMessage`), `Money` value object, domain exceptions.
- `src/PayFlow.Application` — `PaymentGatewayService` orchestration, repository/cache/publisher abstractions, DTOs.
- `src/PayFlow.Infrastructure` — EF Core SQL Server persistence, `RedisIdempotencyStore`, `RabbitMqEventPublisher`, `OutboxDispatcherService`.
- `src/PayFlow.Api` — ASP.NET Core 8 Web API, Swagger UI, Serilog structured logging, `/health` endpoint.
- `tests/PayFlow.UnitTests` — NUnit + Moq tests covering state transitions, idempotent replays, and refund invariants.

---

## Quick Start

### Run with Docker Compose
```bash
docker compose up --build
```
Swagger UI is available at `http://localhost:8080/swagger`.

### Run Unit Tests Locally
```bash
dotnet test
```

## API Endpoints

| Method | Endpoint | Purpose |
| :--- | :--- | :--- |
| `POST` | `/api/v1/payments/authorize` | Authorize payment (`Idempotency-Key` header required) |
| `POST` | `/api/v1/payments/{id}/settle` | Settle an authorized payment |
| `POST` | `/api/v1/payments/{id}/void` | Void an unsettled authorized payment |
| `POST` | `/api/v1/payments/{id}/refund` | Partial or full refund on a settled payment |
| `GET` | `/api/v1/payments/{id}` | Fetch payment transaction state |
