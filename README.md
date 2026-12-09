# SNMClaimTrack

[![CI](https://github.com/Sibu912/SNMClaimTrack/actions/workflows/ci.yml/badge.svg)](https://github.com/Sibu912/SNMClaimTrack/actions/workflows/ci.yml)

An insurance policy and claims administration system built with **ASP.NET Core Web API, Entity Framework
Core, SQL Server and Angular**. It quotes and issues Motor and Home policies, collects premiums, moves claims
through an audited approval workflow, tracks client support tickets against SLA deadlines, and reports on
claims and loss ratios with SQL Server stored procedures, SSIS and SSRS.

I built it to practise the stack that insurance and financial services teams use day to day: C#, LINQ,
EF Core, T-SQL and the SQL Server BI tools, with an Angular front end.

> **Status:** version 1 is complete. See the [roadmap](#roadmap) for what I would add next.

**Demo video:** https://www.youtube.com/watch?v=0LLf4v-tGGw

### Demo

**[Watch the 5-minute demo with voice-over on YouTube](https://www.youtube.com/watch?v=0LLf4v-tGGw)**. It covers what the app does,
the tech stack and the architecture, then a run through the dashboard, a quote and a new policy, the claims workflow
(including a concurrency conflict), support tickets, and the SQL Server reporting and SSIS import.

[![SNMClaimTrack demo video](docs/screenshots/demo-thumbnail.jpg)](https://www.youtube.com/watch?v=0LLf4v-tGGw)

The video file is also in the repo: [docs/demo/SNMClaimTrack-demo.mp4](docs/demo/SNMClaimTrack-demo.mp4).

![Dashboard](docs/screenshots/dashboard.png)

---

## What it does

| Area | Features |
|------|----------|
| **Underwriting** | Quote calculator with a transparent premium breakdown (age, area risk, claims history, minimum premium). Issuing a policy re-prices it from the client's *actual* age and claims on record. Too many claims are declined. |
| **Policies** | 12-month cover periods, monthly premium payments (one per month, enforced by a database unique index), cancellations. |
| **Claims** | Submitted → Under assessment → Approved / Rejected → Paid. Every change is written to an audit trail (who, when, why). Rules: incident must be inside the cover period, amount ≤ sum insured, approval ≤ amount claimed, rejection needs a reason. |
| **Data integrity** | Optimistic concurrency: two assessors can't overwrite each other's decision (HTTP 409 + "Reload"). Check constraints, unique indexes, and all money as `decimal(18,2)`. |
| **Support & SLA** | Tickets with priority-based SLAs (Critical 4h, High 8h, Medium 24h, Low 72h), live countdowns, and a breached list. |
| **Reporting** | Dashboard (claims by status, loss ratio by product), T-SQL reporting procedures for **SSRS**, and an **SSIS** bulk claims import with row-level validation. |
| **Three views** | A **View** switch in the top bar changes the whole app between **HUD** (black, orange and lime, angled panels), **Light** (white background, blue text) and **Cyan** (dark navy with a cyan glow). Your choice is remembered in the browser. All colours come from CSS variables in `client/src/styles.css`. |
| **Quality** | 64 xUnit tests for the business rules and services. A written root cause analysis ([RCA-001](docs/root-cause-analysis/RCA-001-sla-timezone.md)) with regression tests. CI on GitHub Actions. |

| Quote with premium breakdown | Claim with audit trail |
|---|---|
| ![Quote](docs/screenshots/quote.png) | ![Claim](docs/screenshots/claim-audit-trail.png) |

![Support tickets with SLA countdown](docs/screenshots/tickets-sla.png)

The same dashboard in the three views (HUD, Light and Cyan):

![HUD, Light and Cyan views](docs/screenshots/three-views.png)

---

## Tech stack

- **Backend:** C# 14 / .NET 10, ASP.NET Core Web API (controllers), Entity Framework Core 10, LINQ
- **Database:** SQL Server 2022 (T-SQL views and stored procedures, check constraints, indexes), SSIS, SSRS
- **Frontend:** Angular 22 (standalone components, signals, reactive forms, lazy-loaded routes), TypeScript, HTML, CSS
- **Testing:** xUnit, in-memory fakes, a controllable clock (`TimeProvider`)
- **Tooling:** OpenAPI + Swagger UI, GitHub Actions, Docker Compose (optional SQL Server)

## Architecture

Clean, layered architecture. Business rules live in the **Domain** and have no dependencies, so they are
easy to unit test. The **Application** layer talks to the database only through interfaces.

```mermaid
flowchart LR
    UI[Angular client] -->|HTTP /api| API[SNMClaimTrack.Api<br/>controllers, error handling]
    API --> APP[SNMClaimTrack.Application<br/>services, DTOs, interfaces]
    APP --> DOM[SNMClaimTrack.Domain<br/>entities, business rules]
    INF[SNMClaimTrack.Infrastructure<br/>EF Core, repositories] -.implements.-> APP
    INF --> DB[(SQL Server)]
    SSIS[SSIS package] --> DB
    SSRS[SSRS reports] --> DB
    TESTS[SNMClaimTrack.Tests<br/>xUnit + in-memory fakes] -.-> APP
```

```
SNMClaimTrack/
├── src/
│   ├── SNMClaimTrack.Domain/          Entities (Client, Policy, Claim, SupportTicket...), QuoteCalculator,
│   │                                  ClaimWorkflow, SlaPolicy. No NuGet dependencies.
│   ├── SNMClaimTrack.Application/     Services (use cases), DTOs, repository interfaces, demo data seeder
│   ├── SNMClaimTrack.Infrastructure/  AppDbContext, Fluent API configurations, repositories, report queries
│   └── SNMClaimTrack.Api/             Controllers, global exception handler (ProblemDetails), Program.cs
├── tests/SNMClaimTrack.Tests/         Domain + service tests, in-memory repositories, FakeTimeProvider
├── client/                            Angular app
├── database/                          Reporting procedures, SSIS staging + import procedure, sample CSV
├── scripts/ + start.cmd               One-click start on Windows
└── docs/                              SSIS and SSRS guides, root cause analysis, screenshots
```

---

## Getting started

### Quickest way (Windows): double-click `start.cmd`

It checks for .NET 10 and Node.js, finds your SQL Server (default instance, a named instance, or
LocalDB), then opens two windows (**SNMClaimTrack API** and **SNMClaimTrack Angular**) and your browser on
http://localhost:4200 and http://localhost:5080/swagger. To stop, close those two windows.

- It installs nothing on your PC. The first run downloads the project's NuGet and npm packages into
  the project folder (needs internet, a few minutes) and creates the `SNMClaimTrack` database with demo data.
- To choose the SQL Server yourself: `start.cmd -Server "(localdb)\MSSQLLocalDB"`
- If Windows warns about running a downloaded file, right-click the zip → **Properties** → tick **Unblock**
  before extracting, or choose **Run anyway**.

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- **SQL Server 2022** (Developer or Express) *or* LocalDB (comes with Visual Studio / SQL Server) *or* Docker
- [Node.js](https://nodejs.org) **22.22+ or 24.15+** (required by Angular 22)
- For editing: VS Code (with the *C# Dev Kit* and *SQL Server (mssql)* extensions) or Visual Studio
- Only for the SSIS package and SSRS reports: Visual Studio Community 2022/2026 with the
  *SQL Server Integration Services Projects 2022+* extension, and Report Builder

### Manual start (any OS)

### 1. Point the API at your SQL Server

`src/SNMClaimTrack.Api/appsettings.json` uses a local default instance with Windows authentication:

```json
"DefaultConnection": "Server=localhost;Database=SNMClaimTrack;Trusted_Connection=True;TrustServerCertificate=True"
```

| Using... | Connection string |
|---|---|
| SQL Server Express | `Server=localhost\\SQLEXPRESS;Database=SNMClaimTrack;Trusted_Connection=True;TrustServerCertificate=True` |
| LocalDB | `Server=(localdb)\\MSSQLLocalDB;Database=SNMClaimTrack;Trusted_Connection=True` |
| Docker (`docker compose up -d`) | `Server=localhost,1433;Database=SNMClaimTrack;User Id=sa;Password=SnmClaimTrack#2026;TrustServerCertificate=True` |

### 2. Run the API

```bash
dotnet run --project src/SNMClaimTrack.Api --launch-profile http
```

On first start in Development, the API **creates the database and loads demo data**: 8 clients,
10 policies, 8 claims and 7 tickets, all fictional. Open **http://localhost:5080/swagger** to try the endpoints.

### 3. Run the Angular app

```bash
cd client
npm install
npm start
```

Open **http://localhost:4200**. The dev server forwards `/api` calls to the API (see `client/proxy.conf.json`),
so there are no CORS problems. Use **"Acting as"** in the top bar to switch between call centre, assessor,
claims manager and finance. The name you pick is what goes into the claim audit trail.

### 4. Run the tests

```bash
dotnet test
```

### 5. (Recommended) Use EF Core migrations

For a quick start, the API creates the schema with `EnsureCreated`. To manage the schema with migrations instead:

```bash
dotnet tool install --global dotnet-ef
# drop the demo database first if it already exists
dotnet ef migrations add InitialCreate --project src/SNMClaimTrack.Infrastructure --startup-project src/SNMClaimTrack.Api --output-dir Persistence/Migrations
dotnet run --project src/SNMClaimTrack.Api   # applies migrations automatically
```

### 6. Reporting and ETL (SQL Server)

1. Run `database/01_reporting.sql` and `database/02_claims_import.sql` in SSMS (or VS Code with the *mssql* extension).
2. **CSV import without SSIS:** run `database/03_import_csv_without_ssis.sql` (BULK INSERT + the same validation procedure).
3. **CSV import with SSIS:** follow **[docs/ssis-claims-import.md](docs/ssis-claims-import.md)** (needs Visual Studio).
4. Follow **[docs/ssrs-reports.md](docs/ssrs-reports.md)** to build the Claims, Loss Ratio and SLA Breach reports (Report Builder or Visual Studio).

---

## API

| Method | Endpoint | Purpose |
|---|---|---|
| GET | `/api/reports/dashboard` | Counts, claims by status, loss ratio by product |
| GET / POST | `/api/clients` | Search / create clients |
| POST | `/api/quotes` | Price a policy (nothing saved) |
| GET / POST | `/api/policies` | List (filter by status, search) / issue a policy |
| GET | `/api/policies/{id}` | Policy with payments and claims |
| POST | `/api/policies/{id}/payments` | Record a monthly premium |
| POST | `/api/policies/{id}/cancel` | Cancel a policy |
| GET / POST | `/api/claims` | List (filter by status, policy) / submit a claim |
| GET | `/api/claims/{id}` | Claim, audit trail, allowed next statuses, version |
| POST | `/api/claims/{id}/transitions` | Move the claim on (send `version`; 409 if stale) |
| GET / POST | `/api/tickets` | List (`breachedOnly=true` for SLA exceptions) / open a ticket |
| POST | `/api/tickets/{id}/start`, `/resolve` | Work a ticket |
| GET | `/health` | Health check |

Errors use the standard **ProblemDetails** format: `400` for validation and business rules, `404` for not found,
`409` for concurrency conflicts, `500` with a `traceId` for anything unexpected.

## Business rules

**Premium:** `sum insured × annual base rate ÷ 12 × age factor × area factor × claims factor`, rounded once
at the end (rounding at every step drifts by cents). Base rates: Motor 4.8%, Home 0.45% per year. Factors:
driver under 25 ×1.45 · 25–29 ×1.20 · 60+ ×1.10 · area Low ×0.90 / High ×1.30 · no claims ×0.90 · 1/2/3 claims
×1.10/1.30/1.60 · 4+ claims declined. Minimum premium R150. *The rates are illustrative.*

**Claims workflow:** defined once in `ClaimWorkflow` and used by the API, the UI buttons and the tests.

**SLA:** due time = created + target hours (calendar hours), stored in UTC.

---

## Design decisions

- **Rich domain model.** Entities protect their own rules (`claim.TransitionTo(...)`), so invalid states
  can't be created from any entry point: API, seeder or tests.
- **Two layers of concurrency protection.** The client sends the version it loaded (catches stale screens),
  and EF Core's concurrency token catches two saves racing each other.
- **UTC everywhere, converted only for display.** See [RCA-001](docs/root-cause-analysis/RCA-001-sla-timezone.md).
- **Enums stored as text.** Reports and ad-hoc SQL stay readable without lookup tables.
- **Repositories return entities; report queries return aggregates.** Totals are calculated by SQL
  `GROUP BY`, not by loading rows into memory.

## Roadmap

Authentication with roles (JWT / Entra ID), paging on large lists, business-hours SLAs, integration tests
against a real SQL Server (Testcontainers), and a Blazor version of the front end.

---

*All people, policies and claims in the demo data are fictional.*
