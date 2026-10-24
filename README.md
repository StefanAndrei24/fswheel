# Release Name Wheel

Internal application for proposing and drawing release names. The MVP uses Flutter Web for the frontend and ASP.NET Core on .NET 10 for the backend.

## Repository

```text
API/src/            ASP.NET Core production projects
API/tests/          Backend unit and integration tests
FE/wheel/           Flutter application
docs/               Product, architecture and execution plans
```

The target architecture and the implementation order are documented in:

- `docs/plan-tehnic-implementare.md`;
- `docs/plan-executie-implementare.md`;
- `docs/implementation-status.md`.

The active target is internal web hosting with SQL-backed email/password accounts, Member/Manager sign up, administrator account management, explicit invitation acceptance, and REST polling. Start with `docs/accounts-and-access.md`; deployment remains deferred. See `docs/internal-hosting.md` for packaging, account setup and installation, and ADR 0003 for the simplified scope. The earlier Azure/realtime roadmap is historical.

## Prerequisites

- .NET SDK 10.0.400 or a compatible .NET 10 feature band;
- Flutter 3.44 or newer compatible stable release;
- Chrome or Edge for Flutter Web development.
- Docker Desktop/Engine for the shared SQL Server runtime, or SQL Server LocalDB on Windows.

Docker is the portable team default. LocalDB is a supported Windows fallback and is used automatically by integration tests when `FSWHEEL_ACCOUNTS_TEST_SQL_CONNECTION_STRING` is not set.

## Local database

### Option A: Docker

Copy `.env.example` to `.env`, replace the placeholder with a strong local password, then run:

```powershell
docker compose up -d
$env:FSWHEEL_SQL_PASSWORD = '<same-password-as-.env>'
$env:ConnectionStrings__Wheel = "Server=localhost,14333;Database=FSWheel;User Id=sa;Password=$env:FSWHEEL_SQL_PASSWORD;Encrypt=True;TrustServerCertificate=True"
$env:FSWHEEL_ACCOUNTS_TEST_SQL_CONNECTION_STRING = "Server=localhost,14333;Database=FSWheel_IntegrationTests;User Id=sa;Password=$env:FSWHEEL_SQL_PASSWORD;Encrypt=True;TrustServerCertificate=True"
```

Use `docker compose down` to stop SQL Server without deleting its named data volume.

### Option B: SQL Server LocalDB on Windows

```powershell
sqllocaldb start MSSQLLocalDB
$env:ConnectionStrings__Wheel = 'Server=(localdb)\MSSQLLocalDB;Database=FSWheel;Integrated Security=True;TrustServerCertificate=True;ConnectRetryCount=0'
```

Do not commit `.env`, passwords or personal connection strings.

### Apply migrations

From the repository root, with `ConnectionStrings__Wheel` configured:

```powershell
dotnet tool restore
dotnet tool run dotnet-ef database update --project API/src/FS.Wheel.Infrastructure/FS.Wheel.Infrastructure.csproj --startup-project API/src/FS.Wheel.Infrastructure/FS.Wheel.Infrastructure.csproj --context WheelDbContext
```

The same project arguments must be used with `dotnet tool run dotnet-ef migrations add <Name> --output-dir Persistence/Migrations` when the model changes.

## Backend

```powershell
dotnet restore API/FS.Wheel.slnx
dotnet build API/FS.Wheel.slnx
dotnet run --project API/src/FS.Wheel.Api/FS.Wheel.Api.csproj
```

Run these commands in the same shell in which `ConnectionStrings__Wheel` was set. Technical endpoints are available at `/health/live`, `/health/ready` and `/api/v1/version`; readiness checks the real SQL Server connection. The authenticated profile endpoint is available at `/api/v1/me`.

## Accounts and local testing

Run `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Start-AccountsTest.ps1` from the repository root. It prompts for the initial administrator password, applies migrations to the separate `FSWheel_AccountsV2` LocalDB database and serves the web application at `https://localhost:7464`.

`BootstrapAdmin__Email` and `BootstrapAdmin__Password` configure the unique initial administrator. Its first login requires a password change. Existing administrator credentials are never overwritten at startup. Users register through **Create account** using their full name, `@foundationsoft.com` email, chosen password and Member/Manager role. Login uses email, without a separate username.

Account creation, password changes, administrator resets and access management now happen in the UI. File-based login accounts and the old `--add-user` command are replaced. See `docs/accounts-and-access.md` for the full workflow and current contracts.

## Product Spaces API

Authenticated users can list and read only Product Spaces for which they have an active membership; `SystemAdmin` can access all Product Spaces. Managers can create and manage only their own Product Spaces. Active project managers can rename or archive their own Product Spaces.

```text
GET    /api/v1/projects
POST   /api/v1/projects
GET    /api/v1/projects/{projectId}
PATCH  /api/v1/projects/{projectId}
```

The API generates a stable slug at creation. `PATCH` requires the latest opaque ETag in the `If-Match` header and returns `409 project.concurrency_conflict` when the resource changed. Administrative operations are written to `AuditEvents` in the same database save as the Product Space change.

## Memberships API

Project managers and `SystemAdmin` can prepare the reusable participant list through project-scoped endpoints:

```text
GET     /api/v1/projects/{projectId}/members
POST    /api/v1/projects/{projectId}/members
DELETE  /api/v1/projects/{projectId}/members/{membershipId}
```

Invitations remain Pending until a Member explicitly accepts or declines them on Home. Registration and login never accept invitations automatically. The durable identity remains `TenantId + EntraObjectId`. Invitations grant Member participation only. Global Member/Manager roles are managed by the application administrator; project ownership determines manager access. Revocation preserves the historical row, while active or pending duplicate identities and email addresses return `409 membership.duplicate`.

## Release rounds API

Project members can read the current round, while project managers and `SystemAdmin` can create and move it through `Draft -> Open -> Locked` or cancel it:

```text
GET    /api/v1/projects/{projectId}/rounds/current
POST   /api/v1/projects/{projectId}/rounds
GET    /api/v1/rounds/{roundId}/state
PATCH  /api/v1/rounds/{roundId}
POST   /api/v1/rounds/{roundId}/open
POST   /api/v1/rounds/{roundId}/lock
POST   /api/v1/rounds/{roundId}/cancel
```

All updates and transitions require the latest opaque ETag through `If-Match`. Stale versions return `409 round.concurrency_conflict`, while illegal transitions return `409 round.invalid_state`. SQL Server guarantees one active round per Product Space. The next-letter suggestion advances through `A`-`Z` and intentionally becomes empty after `Z`, requiring an explicit manager decision.

Integration tests use SQL Server, never EF InMemory. On Windows they default to LocalDB; on other platforms or when using Docker, configure `FSWHEEL_ACCOUNTS_TEST_SQL_CONNECTION_STRING` as shown above.

## Submissions API

Active project members can read, create, edit, and soft-delete only their own proposal while a round is `Open`. Project managers can read participation status and counts, but that contract never includes proposal text.

```text
GET     /api/v1/rounds/{roundId}/submission
PUT     /api/v1/rounds/{roundId}/submission
DELETE  /api/v1/rounds/{roundId}/submission
GET     /api/v1/rounds/{roundId}/participation
```

Names are normalized server-side, must contain 2-40 graphemes, use only Unicode letters/digits, spaces, hyphens or apostrophes, and start with the round's required letter. The `PUT` body includes `existingSubmissionId` for edits; omitting it means create and prevents two concurrent create requests from being mistaken for an edit. Duplicate normalized names return `409 submission.duplicate_name`.

## Draw API

Project managers and `SystemAdmin` can start an authoritative server-side draw for an `Open` or `Locked` round with at least two active submissions:

```text
POST /api/v1/rounds/{roundId}/draw
```

The request requires both the latest opaque ETag in `If-Match` and an `Idempotency-Key`. Candidates are ordered stably, selected with a cryptographically secure random index, and the selected submission plus `DrawAudit` and idempotency result are persisted in one serializable transaction before the response is returned. Replaying the same key returns the original result; a stale ETag or a second draw with another key returns a conflict.

The selected name stays private while the round is `Spinning`. A Development worker completes due draws, while round read endpoints also reconcile an expired spin defensively. Only a `Completed` snapshot exposes `winningName`, and that result remains available after refresh or process restart.

## Authoritative state and history

The full state endpoint is the REST source of truth used for refresh, polling, and the later SignalR merge:

```text
GET /api/v1/rounds/{roundId}/state
GET /api/v1/projects/{projectId}/history?page=1&pageSize=20
```

The state response includes a monotonically increasing `stateVersion`, counts, the caller's own proposal, and calculated capabilities. It never exposes `SelectedSubmissionId` or another member's proposal, and `winningName` remains available only after completion. Submission and membership changes advance the round version atomically so stale client snapshots can be ignored.

History contains completed rounds only, is ordered newest first, and uses page/pageSize pagination with a maximum page size of 100. Each item exposes the persistent winner and audited candidate count without the losing proposals or draw internals. The OpenAPI document is available at `/openapi/v1.json` in Development and Testing and is covered by an integration contract test.

## Frontend

```powershell
Push-Location FE/wheel
flutter pub get
flutter analyze
flutter test
flutter run -d chrome --dart-define=API_BASE_URL=http://localhost:5020
Pop-Location
```

`API_BASE_URL` overrides the backend origin for local development. When it is omitted, the client uses the browser origin so the production frontend and API can be served together.

## Realtime development probe

Start the backend and Flutter Web in separate shells after configuring `ConnectionStrings__Wheel`:

```powershell
dotnet run --project API/src/FS.Wheel.Api/FS.Wheel.Api.csproj --launch-profile http
```

```powershell
Push-Location FE/wheel
flutter run -d chrome --dart-define=API_BASE_URL=http://localhost:5020
Pop-Location
```

Open `http://localhost:<flutter-port>/development/realtime` in two tabs. Both tabs should show `Status: connected`; selecting `Publish probe` in either tab must increment `Received` in both. Refresh a tab, disconnect/reconnect it and restart the backend within the reconnect window to complete the browser checklist from `docs/adr/0002-flutter-signalr-client.md`.

The development hub and publish endpoint are not mapped in Production. They carry only a synthetic probe contract, not round or draw events.

## Baseline verification

```powershell
dotnet format API/FS.Wheel.slnx --verify-no-changes
dotnet build API/FS.Wheel.slnx -c Release
dotnet test --solution API/FS.Wheel.slnx --configuration Release --no-build

Push-Location FE/wheel
dart format --output=none --set-exit-if-changed .
flutter analyze
flutter test
flutter build web --release
Pop-Location
```

Do not commit credentials, local connection strings, generated build output or IDE state.
