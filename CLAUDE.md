# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

APEX Gym Management System: an ASP.NET Core (.NET 10) REST API on PostgreSQL 16 with a vanilla-JS SPA served from the same process. The README, user-facing messages (validation and `ServiceResult` errors) and many code comments are in Russian; keep new user-facing text consistent with the surrounding code.

Defects, their status and what is still open are tracked in `BACKLOG.md` (Russian); keep it current when fixing items.

## Commands

```bash
# Build (CI treats warnings as errors)
dotnet build GymManagement.sln

# Local development: Postgres in Docker (host port 5438), API on the host at http://localhost:5144, Swagger /swagger
docker compose up -d postgres
dotnet run --project src/GymManagement.Api

# Whole stack in Docker (Production by default, needs .env, see .env.example): http://localhost:5100
docker compose up -d --build

# Integration tests: need a reachable PostgreSQL; each test database is created and dropped automatically
TEST_DATABASE="Host=127.0.0.1;Port=5438;Username=postgres;Password=postgres" dotnet test tests/GymManagement.Tests
# A single test
TEST_DATABASE="..." dotnet test tests/GymManagement.Tests --filter "FullyQualifiedName~BookingTests"

# Frontend syntax check (there is no build step)
for f in src/GymManagement.Api/wwwroot/js/*.js; do node --check "$f"; done

# Migrations (local tool)
dotnet tool restore
dotnet ef migrations add <Name> -p src/GymManagement.Persistence -s src/GymManagement.Api -o Migrations
```

Development seeds demo accounts (`admin@gym.com` / `Admin123!`, `trainer@gym.com` / `Trainer123!`, `user@gym.com` / `User123!`), generates throwaway signing keys, and logs e-mails (including OTP codes) when SMTP is not configured. SMTP settings go to `dotnet user-secrets` (`EmailSmtp:Username`, `EmailSmtp:FromEmail`, `EmailSmtp:Password`), never into `appsettings*.json`.

Outside Development `Jwt:Key` and `Otp:Key` are mandatory (32+ characters, different), there is no demo data, and the first administrator comes from `Bootstrap:AdminEmail` / `Bootstrap:AdminPassword`.

## Architecture

- `src/GymManagement.Domain`: entities and enums, no dependencies.
- `src/GymManagement.Application`: services, DTOs, FluentValidation validators, options, and the **repository interfaces**.
- `src/GymManagement.Persistence`: `AppDbContext`, migrations, `DataSeeder`, `DatabaseInitializer`, repository implementations.
- `src/GymManagement.Api`: controllers, `Infrastructure/` (DI registration, auth, rate limits, error handling, security headers, media storage), `wwwroot/`.
- `tests/GymManagement.Tests`: `WebApplicationFactory` tests against real PostgreSQL, with fake e-mail sender and verifier (`ClubApp.cs`).

**Namespaces do not match project or folder names.** Everything is rooted at `GymManagementApi`: entities are `GymManagementApi.Models`, DTOs share the flat `GymManagementApi.DTOs`, and `AppDbContext` / `DataSeeder` sit in `GymManagementApi`.

### Request flow

Controller (derives from `ApiController`) → service → repository. Services return `ServiceResult` / `ServiceResult<T>` for expected failures; `FromResult` / `FromMessage` turn them into responses. Lists are paged (`PagedQuery`, total in the `X-Total-Count` header). Validators are discovered by assembly scan but invoked explicitly inside services. New repositories and services are registered by hand in `Infrastructure/ServiceRegistration.cs`. The error middleware maps Postgres unique violations to 409 with messages per constraint name.

### Database

EF Core migrations, applied at startup; a failure stops the application. Databases created before migrations existed are adopted by `DatabaseInitializer` using `LegacySchema.cs` (do not extend that script: add a migration). CI fails if the model has changes without a migration. Enums are stored as strings.

### Business rules that span files

- Money, membership, booking, registration and OTP flows run inside `IUserRepository.ExecuteInTransactionAsync(action, shouldCommit)` and lock rows with `...ForUpdateAsync` methods.
- `Payment` is the revenue record (wallet, reception, refunds); `WalletTransaction` only tracks wallet movement. Membership pricing, queueing and refunds go through `MembershipLedger`.
- Wallets are topped up only by an administrator; there is no online payment.
- Bookings use `DateOnly` / `TimeOnly` in the club's time zone (`IClubClock`, `Club` options); sessions require a membership; double booking is also prevented by partial unique indexes.
- Cancelling bookings as a side effect (blocking, role change, trainer archive) goes through `BookingCancellation`, which also notifies.
- A coach specialization must come from the `Specializations` table (`ISpecializationService.ResolveAsync`); cards store the name, so a card may keep a value later removed from the list. The starting list lives in the `Specializations` and `MoreSpecializations` migrations; extend it from the admin panel, not with an enum.
- Trainers are archived, not deleted. Accounts are anonymised, not deleted (`AccountCleanupService`).
- Security-relevant actions are written with `IAuditService.StageAsync` inside the same transaction.

### Auth

JWT in the HttpOnly `apex_auth` cookie (a Bearer header also works), roles `User`, `Trainer`, `Admin`. Tokens are revoked via `User.RevokeTokens()`. Registration is a three-step e-mail OTP flow (`RegistrationService`); `AuthService` handles sign-in with optional second factor, lockout, password reset and profile changes. Auth endpoints are rate limited per IP (`RateLimits:AuthPerMinute`).

### Frontend

No build step: `wwwroot/index.html` (markup), `css/app.css`, `js/i18n.js` (ru/en dictionaries; every `data-i18n` key must exist in both), `js/features.js` and `js/app.js` (global-scope scripts, inline `onclick` handlers). `app.js` is large: search it rather than reading it whole. API calls go through `api(path, method, data)`; `apiPage` also returns the total. The CSP in `Infrastructure/SecurityHeaders.cs` limits external hosts. Do not hardcode figures the server does not provide (prices, hours, ratings, counts): club settings come from `/api/club` and `/api/tariffs`. `MediaController` writes uploads to `wwwroot/uploads/` (a Docker volume).
