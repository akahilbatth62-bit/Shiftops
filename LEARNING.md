# Learning ShiftOps — a C# / .NET guide for JavaScript developers

This guide walks through the whole project assuming you know **JavaScript/Node/Express** well and C# not so much.
Read it top to bottom once, then use it as a reference while you read the code. Every section points at real files.

1. [C# in 10 minutes (compared to JavaScript/TypeScript)](#1-c-in-10-minutes)
2. [ASP.NET Core vs. Express](#2-aspnet-core-vs-express)
3. [How a request flows: Controller → Service → DbContext](#3-how-a-request-flows)
4. [Dependency injection (the thing Express doesn't have)](#4-dependency-injection)
5. [Entity Framework Core: DbContext, LINQ and migrations](#5-entity-framework-core)
6. [Two databases: SQL Server and SQLite](#6-two-databases)
7. [Authentication & roles with JWT](#7-authentication--roles-with-jwt)
8. [Validation and error handling](#8-validation-and-error-handling)
9. [The business logic, explained](#9-the-business-logic)
10. [How the tests work](#10-how-the-tests-work)
11. [The React client](#11-the-react-client)
12. [12 interview questions about this project (with answers)](#12-interview-questions)
13. [Glossary](#13-glossary)

---

## 1. C# in 10 minutes

C# is statically typed like TypeScript, but the types are **real at runtime** (TypeScript types disappear after
compiling; C# types don't). The compiler (`dotnet build`) catches mistakes before you run anything.

| Concept | JavaScript / TypeScript | C# |
|---|---|---|
| Variable | `const total = 5;` | `var total = 5;` (type inferred as `int`) |
| Number types | `number` | `int`, `decimal` (money!), `double` |
| Nullable | `string \| null` | `string?` |
| Object shape | `interface User { id: number }` | `class User { public int Id { get; set; } }` |
| Immutable data | `Object.freeze({...})` | `record LoginRequest(string Username, string Password);` |
| Arrow function | `x => x * 2` | `x => x * 2` (same!) |
| Array methods | `items.filter(i => i.low).map(i => i.name)` | `items.Where(i => i.Low).Select(i => i.Name)` (LINQ) |
| Async | `async function f(): Promise<T>` / `await` | `async Task<T> F()` / `await` |
| Modules | `import { x } from './x'` | `using ShiftOps.Api.Services;` (namespaces) |
| Throw | `throw new Error("x")` | `throw new ConflictException("x");` |
| String template | `` `Hi ${name}` `` | `$"Hi {name}"` |
| Package manager | npm / `package.json` | NuGet / `.csproj` |
| Run | `node index.js` | `dotnet run` |

Things that will look strange at first:

- **Properties** — `public decimal ParLevel { get; set; }` is a field with an automatic getter/setter.
  A get-only *computed* property: `public bool IsLowStock => CurrentCount < ParLevel;` (`Domain/InventoryItem.cs`).
- **`decimal` for money** — `0.1 + 0.2 == 0.3` is `true` with `decimal`, unlike JS numbers. Every price, cost and
  cash amount in ShiftOps is `decimal`.
- **Primary constructors** — `public class WasteService(ShiftOpsDbContext db, ICurrentUser currentUser) { ... }`
  declares constructor parameters that the whole class can use (like closing over variables in a JS factory function).
- **Records** — `public record LoginRequest(string Username, string Password);` is a one-line immutable class with
  value equality. All our DTOs are records.
- **Attributes** — `[HttpPost]`, `[Authorize(Roles = "Manager")]` are like decorators in TypeScript/NestJS.
  They add metadata the framework reads.
- **Interfaces** — `IWasteService` describes *what* a service does; `WasteService` is *how*. Code depends on the
  interface so tests (or another implementation) can be swapped in.
- **`Task`** is C#'s `Promise`. `Task<WasteEntryDto>` = `Promise<WasteEntryDto>`.
- **`CancellationToken ct`** is passed to async database calls so if the browser disconnects, the query is cancelled
  (like an `AbortSignal`).

## 2. ASP.NET Core vs. Express

| Express | ASP.NET Core (this project) |
|---|---|
| `const app = express()` | `var builder = WebApplication.CreateBuilder(args);` in `Program.cs` |
| `app.use(cors())`, `app.use(express.json())` | `app.UseAuthentication(); app.UseAuthorization();` — the **middleware pipeline** |
| `app.get('/api/items', handler)` | A **controller** method with `[HttpGet("items")]` |
| `req.params.id`, `req.query.x`, `req.body` | Method parameters: `GetItem(int id)`, `[FromQuery] DateOnly? from`, `CreateWasteEntryRequest request` (body auto-parsed) |
| `res.status(201).json(x)` | `return CreatedAtAction(..., x);` or `return Ok(x);` |
| `require('./db')` singletons | **Dependency injection** (section 4) |
| `.env` + `dotenv` | `appsettings.json` + environment variables + **user-secrets** (merged automatically) |
| `swagger-jsdoc` | Swashbuckle generates OpenAPI from controllers + XML comments |
| error middleware `(err, req, res, next)` | `GlobalExceptionHandler` (`IExceptionHandler`) |

`Program.cs` is the equivalent of your `index.js`. It has three parts:
1. **Register services** (`builder.Services.Add...`) — "here's how to create a DbContext, a WasteService, …".
2. **Build the pipeline** (`app.Use...`) — order matters exactly like Express middleware.
3. **Run** — apply migrations, seed demo data, `app.Run()`.

Configuration is layered: `appsettings.json` → `appsettings.Development.json` → user-secrets (Development only) →
environment variables. Later sources win. Environment variables use `__` for nesting: `Jwt__Key` sets `Jwt:Key`.

## 3. How a request flows

Take **"a crew member logs 12 overcooked patties"** — `POST /api/waste`:

```
Browser (React)                fetch('/api/waste', { body, headers: { Authorization: 'Bearer <jwt>' } })
  │
  ▼
Middleware pipeline           UseExceptionHandler → UseAuthentication (validates JWT, builds User)
  │                           → UseAuthorization (checks [Authorize(Roles = ...)])
  ▼
ValidationFilter              runs CreateWasteEntryRequestValidator; invalid → 400, stop
  │
  ▼
WasteController.Log           thin: calls the service, returns 201
  │
  ▼
WasteService.LogAsync         business logic: find item, check active, cost = qty × unit cost,
  │                           reduce stock, set who/when
  ▼
ShiftOpsDbContext             db.WasteEntries.Add(entry); await db.SaveChangesAsync();
  │                           → EF Core generates INSERT + UPDATE in one transaction
  ▼
SQL Server / SQLite
```

Why split it like this?

- **Controllers** (`Controllers/WasteController.cs`) only translate HTTP ⇄ C#. No `if` statements about business rules.
- **Services** (`Services/WasteService.cs`) hold the rules. They don't know about HTTP, so a unit test can call
  `LogAsync(...)` directly.
- **DTOs** (`DTOs/WasteDtos.cs`) are the public API shapes. We never return entities: an entity like `User` has
  `PasswordHash`, and the database shape would leak into the API contract.
- **Domain rules** (`Domain/Rules/*.cs`) are plain static functions for the money math — the most important code
  has zero dependencies, so it's the easiest to test.

Services report problems by **throwing typed exceptions** (`NotFoundException`, `ConflictException`,
`BusinessRuleException`). `Middleware/GlobalExceptionHandler.cs` maps each to a status code, so controllers never need
`try/catch`.

## 4. Dependency injection

In Express you'd `require('./db')` and get a module-level singleton. In ASP.NET Core you **ask for what you need in
the constructor**, and the framework builds it for you:

```csharp
// Program.cs — "when someone asks for IWasteService, give them a WasteService"
builder.Services.AddScoped<IWasteService, WasteService>();

// WasteController.cs — the framework sees this constructor and passes a WasteService in
public class WasteController(IWasteService waste) : ControllerBase { ... }

// WasteService.cs — which itself needs a DbContext, the current user and the clock
public class WasteService(ShiftOpsDbContext db, ICurrentUser currentUser, BusinessClock clock) : IWasteService
```

**Lifetimes:**
- `AddSingleton` — one instance for the whole app (`BusinessClock`, `TokenService`, the password hasher).
- `AddScoped` — one instance **per HTTP request** (services, `DbContext`). Each request gets a fresh DbContext, so
  two users' requests never share tracked entities.
- `AddTransient` — a new one every time it's asked for (not used here).

**Why bother?** Testability. `WasteServiceTests` creates `new WasteService(testDb, fakeUser, frozenClock)` — a fake
user and a clock frozen at a fixed date — with no web server at all.

## 5. Entity Framework Core

EF Core is an ORM — think **Prisma or Sequelize**.

### DbContext = the database

`Data/ShiftOpsDbContext.cs`:

```csharp
public DbSet<WasteEntry> WasteEntries => Set<WasteEntry>();   // a table
```

- `DbSet<T>` is a table you can query with LINQ.
- `OnModelCreating` configures things attributes can't: unique indexes, decimal precision, foreign key delete rules.
- `ConfigureConventions` sets rules for *all* properties: every `decimal` is `decimal(18,2)`, every enum is stored as
  its name (`"Manager"` instead of `2`, so the data is readable and re-ordering the enum can't corrupt rows).

### LINQ = queries written in C#

LINQ looks like JS array methods but, on a `DbSet`, it is **translated to SQL** and runs in the database:

```csharp
// Services/WasteService.cs — top wasted items
var topItems = await db.WasteEntries
    .Where(w => w.BusinessDate >= start && w.BusinessDate <= end)
    .GroupBy(w => new { w.InventoryItemId, w.InventoryItem!.Name })
    .Select(g => new TopWastedItemDto(g.Key.InventoryItemId, g.Key.Name, g.Sum(w => w.Quantity), g.Sum(w => w.TotalCost)))
    .ToListAsync(ct);
```

becomes roughly:

```sql
SELECT w.InventoryItemId, i.Name, SUM(w.Quantity), SUM(w.TotalCost)
FROM WasteEntries w JOIN InventoryItems i ON i.Id = w.InventoryItemId
WHERE w.BusinessDate >= @start AND w.BusinessDate <= @end
GROUP BY w.InventoryItemId, i.Name
```

Key ideas:
- **Nothing runs until** `ToListAsync`, `FirstOrDefaultAsync`, `CountAsync`, … Until then it's an `IQueryable` you can
  keep adding `.Where(...)` to — see how `InventoryService.GetItemsAsync` adds filters conditionally.
- **Only translatable code works inside the query.** `i.IsLowStock` is a C# property EF can't see into, so the query
  uses `i.CurrentCount < i.ParLevel` instead (comment in `InventoryService`).
- **`Include(...)`** loads related rows (like a SQL JOIN / Prisma `include`). **`AsSplitQuery()`** loads
  one-to-many children in a separate query to avoid a huge cartesian result.
- **`AsNoTracking()`** for read-only queries: EF skips change tracking, which is faster.
- **Change tracking:** load an entity, change a property, call `SaveChangesAsync()` — EF works out the `UPDATE`.
  Everything changed before one `SaveChangesAsync` is saved in **one transaction** (e.g. a stock count and all the
  item stock updates succeed or fail together).

### Migrations = version control for the schema

Like Prisma Migrate or Knex migrations:

1. Change an entity class (e.g. add `public string? Supplier { get; set; }` to `InventoryItem`).
2. Generate a migration (one per provider, see section 6):
   ```powershell
   dotnet ef migrations add AddSupplier -p src/ShiftOps.Api -c SqlServerShiftOpsDbContext -o Data/Migrations/SqlServer
   dotnet ef migrations add AddSupplier -p src/ShiftOps.Api -c SqliteShiftOpsDbContext -o Data/Migrations/Sqlite
   ```
   EF compares your classes to the last snapshot and writes C# code with `Up()` (apply) and `Down()` (undo).
3. On startup `DbInitializer` calls `Database.MigrateAsync()`, which applies any migration not yet listed in the
   `__EFMigrationsHistory` table. Safe to run every time.

CI runs `dotnet ef migrations has-pending-model-changes` to fail the build if someone changes an entity but forgets
the migration.

## 6. Two databases

SQL Server is the "real" database; SQLite lets the app run on any laptop with nothing installed.
The problem: SQL Server and SQLite use different column types (`decimal(18,2)` vs `TEXT`/`REAL`), so one set of
migrations can't serve both. The solution (`Data/ProviderDbContexts.cs`):

```csharp
public abstract class ShiftOpsDbContext : DbContext { /* all tables and config */ }
public class SqlServerShiftOpsDbContext : ShiftOpsDbContext { }  // migrations in Data/Migrations/SqlServer
public class SqliteShiftOpsDbContext : ShiftOpsDbContext { }     // migrations in Data/Migrations/Sqlite
```

`Data/DatabaseServiceCollectionExtensions.cs` reads `Database:Provider` and registers the matching subclass **as**
`ShiftOpsDbContext`. Services only ever ask for `ShiftOpsDbContext`, so they don't know or care which database it is.

One SQLite quirk: it has no decimal type and EF Core refuses to `SUM` decimals there, so the SQLite subclass stores
decimals as `REAL`. At restaurant-money scale that's fine, and SQL Server keeps true decimals.

## 7. Authentication & roles with JWT

**Login** (`Services/AuthService.cs`):
1. Find the user by (lower-cased) username.
2. Verify the password with ASP.NET Core Identity's `PasswordHasher` (PBKDF2 with a salt — never store plain text,
   never use a plain SHA hash).
3. Same error for "no such user" and "wrong password" so attackers can't discover usernames.
4. `TokenService` creates a JWT containing `sub` (user id), `unique_name`, `name` and **`role`**, signed with HMAC-SHA256
   using `Jwt:Key`.

**Every later request** sends `Authorization: Bearer <token>`. The JWT middleware (configured in `Program.cs`) checks
the signature, issuer, audience and expiry, then builds `HttpContext.User` from the claims. No database lookup is
needed — the role is *inside* the signed token, and changing it would break the signature
(`A_tampered_token_is_rejected` test).

**Enforcing roles** — attributes on controllers and actions:

```csharp
[Authorize(Roles = Roles.SupervisorOrAbove)]       // "Manager,Supervisor" = either role
public class OrdersController : ControllerBase
{
    [HttpPost("suggest")]
    [Authorize(Roles = Roles.Manager)]              // AND manager only for this action
    public async Task<ActionResult<SupplyOrderDto>> Suggest(...)
```

⚠️ **Gotcha we hit:** multiple `[Authorize]` attributes are **AND-ed**. Our first `WasteController` had
`SupervisorOrAbove` on the class and `AllStaff` on the "log waste" action — so crew were still blocked. An integration
test (`Crew_can_view_tasks_and_items_and_log_waste`) caught it. Fix: put the *widest* role set on the class and narrow
per action.

**Secure by default:** `Program.cs` sets a `FallbackPolicy` that requires an authenticated user for any endpoint
without an attribute, so forgetting `[Authorize]` can't accidentally expose data. Only `/api/auth/login` and `/health`
are `[AllowAnonymous]`.

**401 vs 403:** 401 = "who are you?" (no/invalid token). 403 = "I know who you are, and you're not allowed."

**Secrets:** the signing key is never committed. Locally `setup.ps1` stores a random one with
`dotnet user-secrets` (saved in your user profile, outside the repo); Docker/CI pass `Jwt__Key` as an environment
variable. In Development with no key, the API generates a temporary one so a fresh clone still starts.

The React client hides buttons based on role, but that's **only for convenience** — the API is the real gatekeeper.

## 8. Validation and error handling

**Validation** — `Validators/Validators.cs` uses FluentValidation:

```csharp
RuleFor(x => x.CashSales).GreaterThanOrEqualTo(0)
    .LessThanOrEqualTo(x => x.SalesTotal).WithMessage("Cash sales cannot exceed total sales.");
```

`Middleware/ValidationFilter.cs` runs before every controller action: for each argument it looks up an
`IValidator<T>`, runs it, and returns **400** with a field-by-field `errors` object. Like `zod` + an Express middleware.

**Validation vs. business rules:** a validator checks the input *on its own* ("quantity must be > 0"). A business
rule needs the *database or the clock* ("this shift already has a report" → 409, "date is in the future" → 422).
Those live in services.

**Errors** — `Middleware/GlobalExceptionHandler.cs` maps exceptions to RFC 7807 ProblemDetails:

| Exception | Status |
|---|---|
| `ValidationException` | 400 |
| `AuthenticationFailedException` | 401 |
| `NotFoundException` | 404 |
| `ConflictException`, `DbUpdateException` (e.g. unique index hit by a race) | 409 |
| `BusinessRuleException` | 422 |
| anything else | 500, with details hidden outside Development |

## 9. The business logic

### Order suggestion — `Domain/Rules/OrderSuggestionCalculator.cs`

What a supervisor does in their head on truck day, as code:

```
onHand    = max(0, currentCount) + onOrder        // onOrder = submitted, not yet received
shortfall = parLevel − onHand
if shortfall <= 0 → order nothing
cases     = ceiling(shortfall / caseSize)
suggest   = cases × caseSize
```

Example: Beef patties, par 600, on hand 307, case of 120 → short 293 → 2.44 cases → **3 cases = 360 patties**.

Why each piece:
- **Round up to cases** — suppliers don't ship 293 patties, they ship cases of 120.
- **Subtract on-order stock** — without this, two orders a day apart would both "fix" the same shortage.
- **Negative counts treated as 0** — bad data shouldn't produce a smaller order.
- **Bad case size → 1** — the order screen shouldn't crash on one misconfigured item.

`OrderService.GenerateSuggestedOrderAsync` runs this for every active item, sums on-order quantities with a
`GROUP BY` query, and saves a **Draft**. The manager can edit it (`SuggestedQuantity` is kept, so you can later see how
often the manager overrides the system), then **Submit**. Receiving adds `ReceivedQuantity` (defaults to the full
order; short shipments can be entered) to stock. Status rules: only Drafts are edited/deleted (409 otherwise), only
Submitted orders are received, and only one Draft may exist at a time.

### Cash reconciliation — `Domain/Rules/CashReconciliation.cs`

```
expected   = openingFloat + cashSales − payouts
overShort  = counted − expected          (positive = over, negative = short)
status     = |overShort| ≤ $5  → Balanced
             overShort > 0     → Over
             otherwise         → Short
```

Example: float $300 + cash sales $712.50 − $12.50 paid out for supplies = **$1,000 expected**. Counted $985 → **short
$15**.

- The **tolerance** ($5, configurable as `Store:CashVarianceTolerance`) exists because nobody counts coins perfectly at
  midnight; tests check the boundary is inclusive (exactly −$5.00 is still balanced).
- The **server recalculates and stores** `ExpectedCash`/`OverShort` on submit; the UI's live preview
  (`client/src/lib/cash.ts`) is only a convenience. Never trust totals sent by a client.
- Values are stored rather than recomputed so a historical report never changes if the formula does.

### Labour % and waste %

```
labourCost   = labourHours × hourlyRate        (store default $17.60, Ontario minimum wage)
labour %     = labourCost / sales × 100
waste %      = wasteCost  / sales × 100
```

`CostMetrics.PercentOfSales` returns **0 when sales are 0** instead of dividing by zero. The dashboard groups shift
reports and waste by `BusinessDate` in SQL, fills days with no data with zeros (so charts don't skip dates), and
computes the percentages per day and for the 7/30-day period.

### "Today" is a store-local date

At 11:30 pm in Mississauga it's already tomorrow in UTC. `Common/BusinessClock.cs` converts the current UTC time to
`America/Toronto` to get the **business date**, so the closing shift is filed on the right day. It's built on .NET's
`TimeProvider`, which tests replace with a frozen clock.

### Waste cost snapshot

`WasteEntry.UnitCost` copies the item's cost at the moment of logging. If buns go up 10% next month, last month's waste
report doesn't change. Same idea for `SupplyOrderLine.UnitCost`.

## 10. How the tests work

```
tests/
├── ShiftOps.UnitTests/          84 tests — no web server
│   ├── Rules/                   pure functions: order suggestion, cash, cost metrics
│   ├── Services/                services against a real in-memory SQLite DB
│   └── Validators/              FluentValidation rules
└── ShiftOps.IntegrationTests/   46 tests — the real API over HTTP (in memory)
```

**xUnit basics** (vs. Jest):

| Jest | xUnit |
|---|---|
| `test('...', () => {})` | `[Fact] public void Name() { }` |
| `test.each([[1,2],[3,4]])` | `[Theory] [InlineData(1, 2)] [InlineData(3, 4)]` |
| `expect(x).toBe(5)` | `x.Should().Be(5);` (FluentAssertions) |
| `await expect(p).rejects.toThrow()` | `await act.Should().ThrowAsync<ConflictException>();` |
| `beforeEach` | the test class **constructor** (xUnit creates a new instance per test) |
| `afterEach` | `Dispose()` |
| `beforeAll` shared setup | `IClassFixture<T>` |

**Unit tests with a real database** — `Helpers/TestDb.cs` opens a SQLite database **in memory**, runs the real
migrations, and freezes the clock at Monday 15 June 2026. We deliberately don't use EF's "InMemory" provider: it isn't
relational (ignores unique indexes and foreign keys), so tests could pass while production fails.

**Integration tests** — `ShiftOpsApiFactory` extends `WebApplicationFactory<Program>`. It boots the **entire app**
(same `Program.cs`, middleware, JWT, validation, database) in memory and gives you an `HttpClient`, like `supertest`
for Express. Each test class gets its own private database with the seed data, and helpers log in as each demo role:

```csharp
var crew = await factory.CrewAsync();
var response = await crew.PostAsync("/api/orders/suggest", null);
response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
```

Set `TEST_SQLSERVER_CONNECTION` and the same tests run against **SQL Server** instead (CI does this with a SQL Server
service container), proving the SQL Server migrations and LINQ translations work too. `DatabaseProviderTests` asserts
which provider actually ran, so the CI job can't silently fall back to SQLite.

**What's tested and why it matters:**
- Order suggestions: rounding, at-par, on-order stock, negative counts.
- Cash: formula, over vs. short, the tolerance boundary.
- Waste cost: rounding, snapshot, stock never below zero, delete restores stock.
- Labour %: formula, zero sales.
- Role permissions: every role × sensitive endpoint returns 401/403 correctly.
- Validation: bad input → 400 with field names; business conflicts → 409/422.

**Frontend (Vitest)** — `client/src/test/`: Vitest has the same API as Jest. Testing Library renders components in a
fake DOM (`jsdom`) and finds elements the way a user would (`getByLabelText('Username')`). The login test replaces
`fetch` with `vi.fn()` so no server is needed.

## 11. The React client

- `src/api/client.ts` — a tiny `fetch` wrapper that adds the JWT, parses JSON and throws `ApiError` with the server's
  ProblemDetails message.
- `src/auth/AuthContext.tsx` — stores the user and token, exposes `login`, `logout` and `hasRole`.
- `src/components/ProtectedRoute.tsx` — redirects signed-out users to `/login` and crew away from manager pages.
- `src/lib/useApi.ts` — a small "fetch on mount + reload" hook.
- Vite's dev server **proxies `/api` to the .NET API** (`vite.config.ts`), and nginx does the same in Docker, so there
  is no CORS configuration at all.
- **In production (Render) there is only one server.** The root `Dockerfile` builds the React app and copies
  `dist/` into the API's `wwwroot`. `Program.cs` then calls `UseStaticFiles()` for the JS/CSS and
  `MapFallbackToFile("index.html")` so deep links like `/shift-reports` still load the app after a refresh. A
  separate `/api/{**rest}` route makes a mistyped API URL return a real 404 instead of the HTML page. This is the
  .NET version of Express's `app.use(express.static('dist'))` plus `app.get('*', sendIndexHtml)`.
- Charts use Recharts; each chart shows one series (no legend needed) and labour % and waste $ are separate charts
  because they have different scales.

## 12. Interview questions

**1. Walk me through what happens when a supervisor submits a shift report.**
> The React form POSTs JSON to `/api/shift-reports` with a bearer token. The JWT middleware validates the token and
> builds the user; `[Authorize(Roles = "Manager,Supervisor")]` checks the role. A validation filter runs the
> FluentValidation rules (cash sales ≤ total sales, no negative hours) and returns 400 if they fail. The controller
> calls `ShiftReportService.SubmitAsync`, which rejects future dates (422) and duplicates for the same shift and day
> (409), calculates expected cash, over/short and labour cost on the server, copies the checklist, and saves
> everything with one `SaveChangesAsync`, which is a single transaction. The controller returns 201 Created with a
> Location header. A unique index on (BusinessDate, Shift) backs up the duplicate check if two requests race.

**2. Why did you split controllers, services and the DbContext? Isn't that over-engineering?**
> Each layer has one job. Controllers translate HTTP, services hold business rules, and the DbContext handles
> persistence. Because of that I can unit test the rules without a web server, and the money math has no dependencies
> at all. I didn't add a separate repository layer over EF Core: `DbSet` is already a repository and `SaveChanges` is a
> unit of work, so wrapping them would add code without adding value at this size. If I needed to swap EF out or mock
> queries heavily, I'd add one.

**3. How does the order suggestion work, and what edge cases did you handle?**
> Suggested quantity = par − (on hand + already on order), rounded up to whole cases. For example, par 600, on hand
> 307, case 120 gives a shortfall of 293, so 3 cases (360). I subtract stock on submitted orders so we don't double
> order, treat negative counts as zero, fall back to single units if a case size is invalid, and return nothing when
> the item is at or above par. Each of these has a unit test. The manager can still edit the draft, and I keep the
> original suggestion on the line to see how often it's overridden.

**4. How are roles enforced? What's the difference between 401 and 403?**
> The JWT contains a role claim signed with a server secret. ASP.NET Core validates the signature and expiry on every
> request, and `[Authorize(Roles = ...)]` attributes check the role. A fallback policy makes every endpoint require
> login unless it's explicitly anonymous. 401 means not authenticated (no token, a bad one or an expired one). 403
> means authenticated but not allowed, for example crew calling the dashboard. I have integration tests for each role
> against sensitive endpoints, and they caught a real bug: `[Authorize]` attributes are AND-ed, which blocked crew
> from logging waste.

**5. How do EF Core migrations work, and how do you support two databases?**
> When I change an entity, `dotnet ef migrations add` compares the model to the last snapshot and generates `Up`/`Down`
> code. On startup `Database.Migrate()` applies anything not recorded in `__EFMigrationsHistory`. Because SQL Server
> and SQLite need different column types, I have an abstract `ShiftOpsDbContext` with one subclass per provider, each
> with its own migrations folder. A config switch registers the right one as `ShiftOpsDbContext`. CI also fails if the
> model has changes without a migration.

**6. Why `decimal` for money? Anything special about SQLite?**
> `double` can't represent values like 0.1 exactly, so sums drift. `decimal` is base-10 and exact for currency. In SQL
> Server it maps to `decimal(18,2)`, with 4 places for unit costs. SQLite has no decimal type and EF can't aggregate
> decimals there, so the SQLite context stores them as REAL. That's acceptable for a local dev database, and
> production uses SQL Server.

**7. How do you handle errors consistently?**
> Services throw typed exceptions like `NotFoundException`, `ConflictException` and `BusinessRuleException`. One
> global `IExceptionHandler` maps them to RFC 7807 ProblemDetails with the right status code (404, 409, 422 and so
> on). Validation failures return 400 with a per-field `errors` object. Unexpected exceptions are logged and return a
> generic 500 so stack traces or SQL never reach the client. The React client reads `detail` or the first validation
> error and shows it.

**8. How did you test this? What's the difference between your unit and integration tests?**
> Unit tests call services and pure functions directly. Services run against an in-memory SQLite database built from
> the real migrations, with a frozen clock and a fake current user. That's more realistic than EF's InMemory provider,
> which ignores constraints. Integration tests use `WebApplicationFactory` to boot the whole API in memory and test
> through HTTP: auth, role rules, validation, status codes and full workflows. In CI the same integration tests also
> run against a real SQL Server container, plus Windows and Linux runs. That's 130 backend tests and 15 frontend tests.

**9. Why is "today" calculated with a time zone? What is `TimeProvider`?**
> A closing shift that ends at 11:30 pm in Mississauga is already the next day in UTC, so using `DateTime.UtcNow.Date`
> would file it on the wrong business day. `BusinessClock` converts UTC to the store's time zone. It depends on .NET's
> `TimeProvider` rather than calling `DateTime.Now` directly, so tests can freeze time and the 30-day seed data and
> date logic are deterministic.

**10. How do you keep secrets out of the repository?**
> `appsettings.json` contains no secrets. Locally, the JWT key and any SQL Server connection string go in
> `dotnet user-secrets`, which lives in the user profile outside the repo. `setup.ps1` generates a random key. Docker
> Compose reads them from a git-ignored `.env`, and CI uses environment variables. The app refuses to start outside
> Development without a 32+ byte key. The only passwords in the repo are clearly marked demo seed accounts and a
> CI-only throwaway SQL Server container password.

**11. What would you change to run this for 200 stores?**
> I'd add a `Store` entity and scope every query by store, ideally with an EF global query filter. I'd add an
> area-manager role, refresh tokens with HttpOnly cookies, pagination on list endpoints and caching for the dashboard.
> I'd add optimistic concurrency (`rowversion`) on orders and an audit log, import sales from the POS instead of typing
> them, and host on Azure App Service with Azure SQL using infrastructure as code. Heavier reporting could move to
> read-optimised views or a background job.

**12. Tell me about a bug you found and how.**
> My integration test "crew can log waste" failed with 403. The waste controller had `[Authorize(Roles = "Manager,Supervisor")]`
> on the class and `[Authorize(Roles = "Manager,Supervisor,Crew")]` on the POST action. I assumed the action attribute
> overrides the class one, but ASP.NET Core requires all of them to pass, so it's an AND. I put the widest role set on
> the class and narrowed each read endpoint instead, and added a comment explaining why. Without the end-to-end test,
> that bug would only have shown up when a crew member tried to log waste in the store.

## 13. Glossary

| Term | Meaning |
|---|---|
| **Par level** | The target amount of an item to have on hand after a delivery |
| **Case size** | How many units the supplier ships per case |
| **Variance** | Counted − system quantity in a stock count; negative means unexplained loss |
| **Over/short** | Counted cash − expected cash in the drawer |
| **Float** | The cash put in the drawer at the start of a shift to make change |
| **Payout** | Cash taken out of the drawer for a store expense |
| **Labour %** | Labour cost ÷ sales; QSRs usually target roughly 20–25% |
| **QSR** | Quick-service restaurant (fast food) |
| **DTO** | Data transfer object: the JSON shape of a request/response |
| **DbContext** | EF Core's connection + unit of work + change tracker |
| **Migration** | A versioned, code-generated schema change |
| **LINQ** | Language-Integrated Query: C#'s query syntax, translated to SQL by EF Core |
| **DI** | Dependency injection: the framework constructs objects and passes in their dependencies |
| **JWT** | JSON Web Token: a signed token carrying user id and role |
| **ProblemDetails** | Standard JSON error format (RFC 7807 / 9457) |
