# ShiftOps — Restaurant Operations Management

[![CI](https://github.com/akahilbatth62-bit/shiftops/actions/workflows/ci.yml/badge.svg)](https://github.com/akahilbatth62-bit/shiftops/actions/workflows/ci.yml)

**ShiftOps** is a full-stack operations system for quick-service restaurants: inventory counts, waste tracking,
supply ordering, end-of-shift reports and sales-vs-labour KPIs — the paperwork a shift supervisor does every day,
in one place.

Built with **C# / ASP.NET Core 10 Web API, Entity Framework Core, SQL Server** (or SQLite) and a **React + TypeScript** dashboard.
130 backend tests (xUnit) and 15 frontend tests (Vitest) run on Linux and Windows in GitHub Actions, including a
job that runs the API integration tests against a real SQL Server container.

![Dashboard](docs/screenshots/dashboard.png)

---

## Contents

- [The problem it solves](#the-problem-it-solves)
- [Features](#features)
- [Tech stack](#tech-stack)
- [Architecture](#architecture)
- [Database ERD](#database-erd)
- [Getting started on Windows](#getting-started-on-windows)
- [Deploy free on Render](#deploy-free-on-render)
- [Demo logins](#demo-logins)
- [API](#api)
- [Running the tests](#running-the-tests)
- [Screenshots](#screenshots)
- [Project structure](#project-structure)
- [Future improvements](#future-improvements)

New to C#? Read **[LEARNING.md](LEARNING.md)** — a beginner's guide to this codebase written for JavaScript developers.

---

## The problem it solves

In most fast-food stores the end of a shift looks like this:

1. **Count stock** on a clipboard, then type it into a spreadsheet (if anyone has time).
2. **Write waste** — dropped buns, patties held too long, expired lettuce — on a sheet taped to the walk-in.
   Nobody knows what it cost until the month-end food-cost report.
3. **Build the truck order** by eyeballing the shelves: "we're low on cups… I think?" — and over-order items
   that are already on the next delivery.
4. **Count the drawer**, work out expected cash on a calculator, and hope the over/short is right.
5. **Text the manager** the sales and labour hours so they can work out labour % (the store's biggest
   controllable cost).

ShiftOps turns each of those into a short form with the math done for you:

| Supervisor task | ShiftOps |
|---|---|
| Stock count | Enter counts; variance vs. system stock (and its $ cost) is calculated; low-stock alerts update |
| Waste sheet | Anyone (including crew) logs waste in seconds; cost is auto-calculated at that day's unit cost |
| Truck order | One click: `par − on hand − already on order`, rounded up to full supplier cases; manager edits and submits |
| Receiving | Check the delivery in (including short shipments); stock updates automatically |
| Drawer count | `expected = float + cash sales − payouts`, over/short flagged if outside ±$5 |
| Labour % | `labour hours × wage ÷ sales`, per shift, per day and on 7/30-day charts |
| Manager review | Every shift report is reviewed and signed off with a comment |

## Features

1. **Authentication & roles** — JWT login with three roles. The API is *secure by default*: every endpoint requires
   a valid token unless explicitly marked public.

   | Capability | Manager | Supervisor | Crew |
   |---|:-:|:-:|:-:|
   | Dashboard & KPIs | ✅ | ✅ | — |
   | View items, opening/closing tasks | ✅ | ✅ | ✅ |
   | Log waste | ✅ | ✅ | ✅ |
   | Waste reports, inventory counts, low-stock list | ✅ | ✅ | — |
   | Submit shift reports, receive deliveries | ✅ | ✅ | — |
   | Create/edit items, generate/edit/submit orders, review shift reports, list users | ✅ | — | — |

2. **Inventory** — items with category (buns, patties, produce, sauces, packaging, beverages), unit, par level,
   current count, unit cost and case size. Shift counts record system vs. counted quantity and variance.
   Low-stock alerts (below par) sorted by urgency.
3. **Waste log** — item, quantity, reason (expired, dropped, overcooked, customer return), shift; cost is
   calculated by the server and snapshotted. Daily and weekly (Mon–Sun) totals, totals by reason, top wasted items.
4. **Supply ordering** — auto-generated suggested order; manager edits quantities, adds or removes lines and submits.
   Order history with `Draft → Submitted → Received` statuses; receiving adds stock (supports short shipments).
5. **Shift reports** — opening/closing checklist, sales, cash reconciliation (expected vs. counted, over/short),
   labour hours and cost, notes. Supervisor submits; manager reviews. One report per shift per day.
6. **Dashboard** — today's sales, labour %, waste %, low-stock items, recent shift reports, and 7/30-day charts.
7. **Seed data** — 30 days of realistic, deterministic history for a store in Mississauga, ON: 27 items, 59 shift
   reports, ~200 waste entries, nightly counts, Monday/Thursday deliveries and one order in transit.

**Quality details:** RFC 7807 `ProblemDetails` for every error with correct status codes
(400/401/403/404/409/422/500), FluentValidation on every request, no secrets in the repo (user-secrets / env vars),
store-local business dates (`America/Toronto`) via `TimeProvider`, Swagger UI with JWT support.

## Tech stack

| Layer | Technology |
|---|---|
| API | C# 14, ASP.NET Core 10 Web API (controllers), Swagger / OpenAPI (Swashbuckle) |
| Data | Entity Framework Core 10 with migrations; **SQL Server** (primary) or **SQLite** (zero-install) |
| Validation | FluentValidation |
| Auth | JWT bearer tokens, role-based `[Authorize]`, ASP.NET Core Identity password hasher (PBKDF2) |
| Frontend | React 19, TypeScript, Vite, React Router, Recharts |
| Tests | xUnit, FluentAssertions, `WebApplicationFactory` integration tests, Vitest + Testing Library |
| DevOps | Docker (multi-stage), docker-compose, GitHub Actions (Linux + Windows + SQL Server service container) |

> **Why .NET 10?** It is the current Long-Term-Support release (.NET 8 LTS reached end of support in November 2026).

## Architecture

```mermaid
flowchart LR
    subgraph Browser
        UI["React + TypeScript SPA<br/>(Vite dev server / nginx)"]
    end

    subgraph API["ASP.NET Core 10 Web API"]
        direction TB
        MW["Middleware pipeline<br/>Exception handler → ProblemDetails<br/>JWT authentication → role authorization"]
        C["Controllers<br/>(thin: HTTP in/out)"]
        V["FluentValidation<br/>(ValidationFilter)"]
        S["Services<br/>(business logic)"]
        R["Domain rules<br/>OrderSuggestion · CashReconciliation · CostMetrics"]
        D["ShiftOpsDbContext<br/>(EF Core: repository + unit of work)"]
        MW --> C
        C --> V
        C --> S
        S --> R
        S --> D
    end

    DB[("SQL Server<br/>or SQLite")]

    UI -- "fetch /api/* + Bearer JWT" --> MW
    D -- "LINQ → SQL" --> DB
```

**Request flow:** `POST /api/waste` → JWT validated → role checked → `ValidationFilter` runs
`CreateWasteEntryRequestValidator` → `WasteController.Log` → `WasteService.LogAsync` (looks up the unit cost, calculates
cost, reduces stock) → `SaveChangesAsync` (one transaction) → `201 Created` with a `WasteEntryDto`. Any exception a
service throws (`NotFoundException`, `ConflictException`, …) is turned into the right status code by
`GlobalExceptionHandler`.

**Why these choices** (more in [LEARNING.md](LEARNING.md)):
- *Services hold the logic, controllers stay thin* — business rules are unit-testable without HTTP.
- *Pure static rule classes* for the money math — the most important logic has no dependencies at all.
- *DbContext as the repository* — EF Core's `DbSet<T>` already is a repository and `SaveChanges` a unit of work;
  wrapping it in another layer would add code without adding value at this size.
- *One DbContext subclass per provider* — SQL Server and SQLite generate different SQL types, so each has its own
  migrations folder; the app picks one with `Database:Provider`.

## Database ERD

```mermaid
erDiagram
    Users ||--o{ InventoryCounts : "counts"
    Users ||--o{ WasteEntries : "logs"
    Users ||--o{ SupplyOrders : "creates"
    Users ||--o{ ShiftReports : "submits / reviews"

    InventoryItems ||--o{ InventoryCountLines : ""
    InventoryItems ||--o{ WasteEntries : ""
    InventoryItems ||--o{ SupplyOrderLines : ""

    InventoryCounts ||--|{ InventoryCountLines : "has"
    SupplyOrders ||--|{ SupplyOrderLines : "has"
    ShiftReports ||--|{ ShiftReportChecklistItems : "has"

    Users {
        int Id PK
        string Username UK
        string DisplayName
        string PasswordHash
        string Role "Manager | Supervisor | Crew"
        bool IsActive
    }
    InventoryItems {
        int Id PK
        string Name UK
        string Category "Buns | Patties | Produce | Sauces | Packaging | Beverages"
        string Unit
        decimal ParLevel
        decimal CurrentCount
        decimal UnitCost
        decimal CaseSize
        bool IsActive
    }
    InventoryCounts {
        int Id PK
        date BusinessDate
        string Shift "Open | Mid | Close"
        int CountedByUserId FK
        datetime CreatedAtUtc
    }
    InventoryCountLines {
        int Id PK
        int InventoryCountId FK
        int InventoryItemId FK
        decimal SystemQuantity
        decimal CountedQuantity
        decimal Variance
    }
    WasteEntries {
        int Id PK
        int InventoryItemId FK
        decimal Quantity
        string Reason "Expired | Dropped | Overcooked | CustomerReturn"
        string Shift
        date BusinessDate
        decimal UnitCost "snapshot"
        decimal TotalCost
        int LoggedByUserId FK
    }
    SupplyOrders {
        int Id PK
        string Status "Draft | Submitted | Received"
        int CreatedByUserId FK
        datetime CreatedAtUtc
        datetime SubmittedAtUtc
        datetime ReceivedAtUtc
    }
    SupplyOrderLines {
        int Id PK
        int SupplyOrderId FK
        int InventoryItemId FK
        decimal SuggestedQuantity
        decimal Quantity
        decimal ReceivedQuantity
        decimal UnitCost
    }
    ShiftReports {
        int Id PK
        date BusinessDate "unique with Shift"
        string Shift
        string Status "Submitted | Reviewed"
        int SupervisorUserId FK
        decimal SalesTotal
        decimal CashSales
        decimal OpeningFloat
        decimal Payouts
        decimal ExpectedCash
        decimal CountedCash
        decimal OverShort
        decimal LabourHours
        decimal HourlyRate
        decimal LabourCost
        int ReviewedByUserId FK
    }
    ShiftReportChecklistItems {
        int Id PK
        int ShiftReportId FK
        string Phase "Opening | Closing"
        string Description
        bool IsCompleted
    }
    ChecklistTasks {
        int Id PK
        string Phase
        string Description
        int SortOrder
        bool IsActive
    }
```

`ChecklistTasks` are templates; each shift report copies them into its own checklist items so history survives
template edits. Costs on waste and order lines are **snapshots** so past reports never change when prices do.

## Getting started on Windows

### Prerequisites

| Tool | Install (PowerShell) |
|---|---|
| .NET 10 SDK | `winget install Microsoft.DotNet.SDK.10` |
| Node.js 22 LTS | `winget install OpenJS.NodeJS.LTS` |
| Git | `winget install Git.Git` |
| *(optional)* Docker Desktop | `winget install Docker.DockerDesktop` |

Open a **new** PowerShell window after installing so the tools are on your `PATH`. If PowerShell refuses to run
scripts, allow local scripts once: `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned`.

### Option A — without Docker (SQLite, nothing else to install) ⭐ easiest

```powershell
git clone https://github.com/akahilbatth62-bit/shiftops.git
cd shiftops
.\setup.ps1     # restores packages, creates a dev JWT key in user-secrets, builds the demo database
.\run.ps1       # opens the API and the React app in two windows
```

- App: <http://localhost:5173>
- Swagger: <http://localhost:5080/swagger>

### Option B — without Docker, using your own SQL Server / LocalDB

```powershell
.\setup.ps1 -SqlServer "Server=(localdb)\MSSQLLocalDB;Database=ShiftOps;Trusted_Connection=True;TrustServerCertificate=True"
.\run.ps1
```

The connection string is stored with `dotnet user-secrets`, never in a file in the repo. EF Core migrations create the
database on first start.

### Option C — everything in Docker (SQL Server + API + client)

```powershell
.\run.ps1 -Docker       # creates .env with random secrets, then: docker compose up --build
```

- App: <http://localhost:3000>
- Swagger: <http://localhost:5080/swagger>

(Or by hand: copy `.env.example` to `.env`, edit the two values, run `docker compose up --build`.)

### Handy commands

| What | Command |
|---|---|
| Run all tests | `.\test.ps1` |
| Reset the database with fresh demo data (30 days ending today) | `.\reseed.ps1` |
| Run only the API | `dotnet run --project src/ShiftOps.Api` |
| Run only the client | `cd client; npm run dev` |
| Add a migration after changing an entity | `dotnet ef migrations add <Name> -p src/ShiftOps.Api -c SqlServerShiftOpsDbContext -o Data/Migrations/SqlServer` (and again with `SqliteShiftOpsDbContext` / `Data/Migrations/Sqlite`) |

On macOS/Linux the same `dotnet` and `npm` commands work; the `.ps1` scripts also run under PowerShell 7 (`pwsh`).

### Configuration

| Setting | Where | Default |
|---|---|---|
| `Database:Provider` | `appsettings*.json`, user-secrets, env `Database__Provider` | `SqlServer` (`Sqlite` in Development) |
| `ConnectionStrings:SqlServer` | user-secrets / env `ConnectionStrings__SqlServer` | — |
| `Jwt:Key` (32+ chars) | user-secrets / env `Jwt__Key` | random per run in Development |
| `Store:TimeZone`, `Store:DefaultHourlyRate`, `Store:CashVarianceTolerance` | `appsettings.json` | `America/Toronto`, `17.60`, `5.00` |

See `src/ShiftOps.Api/appsettings.Development.example.json` for an example.

## Deploy free on Render

The repo is ready to run as **one free Render web service**. The root `Dockerfile` builds the React app and the .NET
API into a single image, and ASP.NET Core serves the UI and the API from the same URL.

**How it fits Render's free tier**

| Free-tier limit | What ShiftOps does |
|---|---|
| No persistent disk; files are wiped on restart | SQLite in `/tmp`, **deleted and re-seeded with 30 days of demo data on every start** (`Database__ResetOnStartup=true`), so the demo is always fresh and its dates end "today" |
| 512 MB RAM | Workstation GC + `DOTNET_GCConserveMemory`; the container uses about 115 MB |
| Port chosen by Render | The API listens on the `PORT` environment variable |
| No secrets in git | `render.yaml` tells Render to **generate** `Jwt__Key` |
| Service sleeps after 15 minutes idle | The first visit after a nap takes about a minute to wake up (and gets fresh demo data) |

### Step by step (about 10 minutes)

1. **Make sure the code is on GitHub** in the `main` branch (it is: `akahilbatth62-bit/shiftops`).
2. Go to **<https://render.com>** and click **Get Started**. Choose **Sign up with GitHub**. That's the easiest way
   because Render can then see your repositories.
3. In the Render Dashboard click **New +** (top right), then **Blueprint**.
4. Under *Connect a repository*, find **shiftops**. If it isn't listed, click **Configure account** /
   **Connect GitHub**, allow Render access to the `shiftops` repository, and come back.
5. Click **Connect** next to the repo. Render reads `render.yaml` and shows one service: **shiftops**
   (Web Service · Docker · Free).
6. Type any **Blueprint name** (for example `shiftops`) and click **Deploy Blueprint** (called **Apply** on some screens).
7. Click the **shiftops** service and open the **Logs** tab. The first build takes about 5–10 minutes
   (it downloads .NET and Node and builds both). It's done when you see a message like `Your service is live 🎉` and the
   status badge says **Live**.
8. Click the URL at the top of the page, which looks like `https://shiftops-xxxx.onrender.com`. Sign in with a
   [demo login](#demo-logins), or use the **Manager / Supervisor / Crew** buttons on the login page.
9. The API docs are at `https://<your-url>/swagger`.

From now on, **every push to `main` redeploys automatically** (`autoDeploy: true`).

**Prefer clicking instead of a Blueprint?** New + → **Web Service** → pick the repo → set **Language/Runtime**
to **Docker** → **Instance Type: Free** → under **Environment Variables** add `Jwt__Key` and click
**Generate** for its value → **Create Web Service**. The other settings already default correctly in the `Dockerfile`.

**Troubleshooting**

| You see | Fix |
|---|---|
| The page takes ~1 minute to load | Normal on the free plan: the service was asleep |
| Data you entered disappeared | By design: the free demo resets on every restart or deploy |
| `Jwt:Key is not configured` in the logs | Add the `Jwt__Key` environment variable (Generate a value) and redeploy |
| You were logged out after a redeploy | If you changed `Jwt__Key`, old tokens no longer work. Just sign in again |

**Run the same image locally:** `docker build -t shiftops .` then
`docker run -p 10000:10000 -e Jwt__Key=<any 32+ characters> shiftops` and open <http://localhost:10000>.

## Demo logins

| Role | Username | Password | Lands on |
|---|---|---|---|
| Manager | `manager` | `Manager123!` | Dashboard (everything) |
| Supervisor | `supervisor` | `Supervisor123!` | Dashboard |
| Crew | `crew` | `Crew123!` | Tasks + waste log |

Extra seeded accounts: `supervisor2` / `Supervisor123!`, `crew2` / `Crew123!`. These are demo-only credentials
created by the seeder; the login page has one-click buttons for each role.

## API

Interactive docs: **<http://localhost:5080/swagger>** — call `POST /api/auth/login`, click **Authorize**, paste the token.

| Method | Endpoint | Roles | Description |
|---|---|---|---|
| POST | `/api/auth/login` | public | Username + password → JWT |
| GET | `/api/auth/me` | any | Current user |
| GET | `/api/users` | M | All staff accounts |
| GET | `/api/inventory/items?category=&lowStockOnly=&includeInactive=` | M S C | List items |
| GET | `/api/inventory/items/{id}` | M S C | One item |
| POST | `/api/inventory/items` | M | Create item → `201` |
| PUT | `/api/inventory/items/{id}` | M | Update item (not stock) |
| DELETE | `/api/inventory/items/{id}` | M | Deactivate (soft delete) → `204` |
| GET | `/api/inventory/low-stock` | M S | Items below par, most urgent first |
| POST | `/api/inventory/counts` | M S | Record a stock count → `201` |
| GET | `/api/inventory/counts?from=&to=` | M S | Count history |
| GET | `/api/inventory/counts/{id}` | M S | One count with variances |
| POST | `/api/waste` | M S C | Log waste → `201` (cost auto-calculated) |
| GET | `/api/waste?from=&to=&shift=` | M S | Waste entries |
| GET | `/api/waste/summary?from=&to=&top=` | M S | Daily/weekly totals, by reason, top items |
| DELETE | `/api/waste/{id}` | M | Remove a mistaken entry (restores stock) |
| GET | `/api/orders?status=` | M S | Order history |
| GET | `/api/orders/{id}` | M S | One order |
| POST | `/api/orders/suggest` | M | Generate suggested Draft order → `201` |
| PUT | `/api/orders/{id}` | M | Edit Draft lines |
| POST | `/api/orders/{id}/submit` | M | Draft → Submitted |
| POST | `/api/orders/{id}/receive` | M S | Submitted → Received; adds stock |
| DELETE | `/api/orders/{id}` | M | Delete a Draft |
| POST | `/api/shift-reports` | M S | Submit shift report → `201` |
| GET | `/api/shift-reports?from=&to=&status=` | M S | Reports (default last 30 days) |
| GET | `/api/shift-reports/{id}` | M S | One report |
| POST | `/api/shift-reports/{id}/review` | M | Manager sign-off |
| POST | `/api/shift-reports/cash-preview` | M S | Expected cash & over/short without saving |
| GET | `/api/checklist-tasks?phase=` | M S C | Opening/closing tasks |
| POST | `/api/checklist-tasks` | M | Add a task |
| DELETE | `/api/checklist-tasks/{id}` | M | Retire a task |
| GET | `/api/dashboard?days=7\|30` | M S | KPIs, charts data, low stock, recent reports |
| GET | `/health` | public | Health check |

M = Manager, S = Supervisor, C = Crew.

**Error responses** are `application/problem+json`:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Validation failed",
  "status": 400,
  "errors": { "CashSales": ["Cash sales cannot exceed total sales."] }
}
```

| Status | When |
|---|---|
| 400 | Validation failed (FluentValidation) or malformed JSON |
| 401 | Missing/invalid/expired token, wrong password |
| 403 | Logged in but your role can't do this |
| 404 | Resource doesn't exist |
| 409 | Conflicts with current state (duplicate shift report, editing a submitted order, a draft already exists) |
| 422 | Valid input that breaks a business rule (future date, nothing to order, unsupported period) |

## Running the tests

```powershell
.\test.ps1                                   # everything
dotnet test                                  # backend only (unit + integration)
dotnet test tests/ShiftOps.UnitTests         # unit tests only
cd client; npm test                          # frontend only
```

| Suite | Count | What it covers |
|---|---|---|
| `ShiftOps.UnitTests` | 84 | Order suggestion (case rounding, on-order stock), cash over/short and tolerance boundaries, waste/labour cost and %, every service against a real in-memory SQLite DB built from the migrations, validators, JWT claims, seeder, store-local dates |
| `ShiftOps.IntegrationTests` | 46 | The real API in memory via `WebApplicationFactory`: login, 401/403 for each role, 400/404/409/422 ProblemDetails, full order workflow (suggest → edit → submit → receive → stock), shift report review, dashboard, Swagger, serving the React app (deep links, static files, API 404s) and reset-on-startup |
| `client` (Vitest) | 15 | Cash calculation, `<CashSummary>`, `<LowStockList>`, role-based `<ProtectedRoute>`, login flow with mocked `fetch` |

**Against SQL Server:** set `TEST_SQLSERVER_CONNECTION` (without a database name) and the integration tests create and
drop a throwaway database per test class:

```powershell
$env:TEST_SQLSERVER_CONNECTION = "Server=localhost,1433;User Id=sa;Password=<pwd>;TrustServerCertificate=True"
dotnet test tests/ShiftOps.IntegrationTests
```

CI runs: backend tests on Ubuntu **and** Windows, integration tests against a SQL Server 2022 service container,
a check that the EF model has no un-migrated changes, the frontend typecheck/tests/build, the Render image (built, started
with `PORT`, and smoke-tested through the UI, API and a demo login), the Windows `.ps1`
scripts end to end, and both Docker image builds.

## Screenshots

| | |
|---|---|
| ![Dashboard](docs/screenshots/dashboard.png) **Dashboard** | ![Orders](docs/screenshots/orders.png) **Suggested supply order** |
| ![New shift report](docs/screenshots/newreport.png) **Shift report with live over/short** | ![Waste](docs/screenshots/waste.png) **Waste log & summary** |
| ![Shift reports](docs/screenshots/reports.png) **Shift report review** | ![Crew tasks](docs/screenshots/crew-tasks.png) **Crew view on a phone** |

## Project structure

```
ShiftOps.slnx
├── src/ShiftOps.Api/
│   ├── Controllers/        HTTP endpoints (thin)
│   ├── Services/           business logic + entity→DTO mapping
│   ├── Domain/             entities, enums
│   │   └── Rules/          pure calculators: order suggestion, cash reconciliation, cost %
│   ├── DTOs/               request/response shapes
│   ├── Validators/         FluentValidation rules
│   ├── Data/               DbContext, provider subclasses, migrations, seeder
│   ├── Auth/               JWT token service, roles, current user
│   ├── Middleware/         exception → ProblemDetails, validation filter
│   ├── Common/             options, business clock, exception types
│   └── Program.cs          DI registration + HTTP pipeline
├── tests/
│   ├── ShiftOps.UnitTests/
│   └── ShiftOps.IntegrationTests/
├── client/                 React + TypeScript (Vite)
├── Dockerfile              single-service image for Render (API + built React app)
├── render.yaml             Render Blueprint (free web service)
├── docker-compose.yml
├── setup.ps1 · run.ps1 · test.ps1 · reseed.ps1
└── .github/workflows/ci.yml
```

## Future improvements

- **Multi-store support** — a `Store` entity, store-scoped queries and an area-manager role.
- **Refresh tokens** and HttpOnly cookies instead of `localStorage`, plus account lockout after failed logins.
- **POS integration** — import sales and cash totals automatically instead of typing them.
- **Scheduling** — plan labour against forecast sales and compare scheduled vs. actual labour %.
- **Theoretical vs. actual food cost** — recipes (bill of materials) × items sold, compared with counts and waste.
- **Supplier management** — per-supplier delivery days and lead times feeding the order suggestion.
- **Audit log** of who changed what, and optimistic concurrency (`rowversion`) on orders.
- **Offline-friendly PWA** for the walk-in freezer with no Wi-Fi; Playwright end-to-end tests; dark mode.
- **Deployment** — Azure App Service + Azure SQL with infrastructure as code.
