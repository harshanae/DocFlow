# DocFlow

Multi-tenant invoice ingestion, extraction, and validation platform built with **.NET 10** and **.NET Aspire**.

> **Status:** Work in Progress (MVP) — see [Project Spec & Plan](docs/docflow_project_spec.md).

## Problem & Goal

Small and mid-sized businesses and accounting firms still receive supplier invoices as a mix of PDFs, scans, and structured e-invoices (e-SLOG / UBL XML). Manual data entry creates month-end backlogs and errors.

**DocFlow** provides an asynchronous, API-first pipeline that:
1. Ingests invoices (PDF, images, XML) individually or in bulk with duplicate protection (`Idempotency-Key` + SHA-256 content hash).
2. Extracts structured fields (AI for PDFs/images, deterministic parser for XML) with per-field confidence scores.
3. Validates business rules (totals, VAT, dates, duplicate invoice numbers) and routes low-confidence results to human review.
4. Guarantees zero lost or duplicate-processed documents via a hand-written **transactional outbox** (`FOR UPDATE SKIP LOCKED`) and **idempotent consumers**.

### Target Workload
- **Volume:** 1,000,000 docs/month (~200 tenants × 5,000 docs/month)
- **Peak / Burst:** 100 req/s ingestion burst; ≥ 20,000 docs/hour sustained worker throughput
- **Reliability:** Zero lost documents, effectively-once processing

---

## Architecture

```mermaid
flowchart LR
    C["Client / k6"] -->|"OAuth 2.1 / JWT"| KC[("Keycloak<br/>OIDC / PKCE / M2M")]
    C -->|"POST /documents"| API["Ingestion API<br/>ASP.NET Core"]
    API -->|"store file"| BLOB[("Blob Storage<br/>Azurite")]
    API -->|"1 transaction:<br/>document + outbox row"| DB[("PostgreSQL")]
    RELAY["Outbox Relay<br/>BackgroundService"] -->|"poll (SKIP LOCKED)<br/>+ publish"| MQ[["RabbitMQ<br/>(Service Bus in cloud)"]]
    DB --> RELAY
    MQ --> W["Extraction Worker(s)<br/>scale 1..N"]
    W -->|"idempotency check +<br/>state update"| DB
    W -->|"read file"| BLOB
    W --> EX{"IExtractor"}
    EX --> FAKE["FakeExtractor<br/>(load tests)"]
    EX --> LLM["LlmExtractor<br/>(accuracy)"]
    EX --> XML["XmlExtractor<br/>(e-SLOG/UBL)"]
    MQ -.->|"after max retries"| DLQ[["Dead Letter Queue"]]
```

---

## Tech Stack

- **Runtime & Orchestration:** .NET 10, .NET Aspire (local Postgres, RabbitMQ, Azurite, Keycloak, OpenTelemetry Dashboard)
- **Auth & Multi-Tenancy:** Keycloak (OAuth 2.1 PKCE + `client_credentials` M2M JWTs) + EF Core Global Query Filters
- **Data & Messaging:** PostgreSQL + EF Core, RabbitMQ (behind `IMessageBus`), Azurite Blob Storage
- **AI Extraction:** `Microsoft.Extensions.AI` with structured JSON output
- **Testing & Load:** xUnit, Testcontainers (integration & fault-injection reliability tests), k6 (arrival-rate load tests)

---

## Getting Started

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- Docker Desktop (or compatible container runtime for Aspire)

### Run Locally
```bash
dotnet run --project DocFlow.AppHost
```
This boots the Aspire Dashboard along with the local infrastructure containers and services.

---

## Documentation
- [Project Spec, Test Strategy & Time-Box Plan](docs/docflow_project_spec.md)
- Benchmarks *(coming in Week 4)*
- AI Evaluation Report *(coming in Week 5)*
- Architecture Decision Records (ADRs) *(coming as core components are built)*
