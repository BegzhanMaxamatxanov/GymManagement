# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

APEX Gym Management System: an ASP.NET Core (.NET 10) REST API on PostgreSQL 16 with a vanilla-JS SPA served from the same process. The README, user-facing messages (validation and `ServiceResult` errors) and many code comments are in Russian; keep new user-facing text consistent with the surrounding code.

## Commands

```bash
# Build
dotnet build GymManagement.sln

# Whole stack in Docker: UI http://localhost:5100, Swagger /swagger
docker compose up -d --build

# Local development: Postgres in Docker (host port 5438), API on the host at http://localhost:5144
docker compose up -d postgres
dotnet run --project src/GymManagement.Api
```

There are no test projects and no configured linter, so a clean build plus exercising the endpoints (Swagger, or `src/GymManagement.Api/GymManagementApi.http`, which targets the Docker port 5100) is the available verification.

`appsettings.json` points at Postgres on 5432, `appsettings.Development.json` and `docker-compose.yml` use 5438.

OTP emails need an SMTP app password in `EmailSmtp:Password`: use `dotnet user-secrets` on the API project locally, or the `EMAIL_SMTP_PASSWORD` environment variable with Docker Compose. Do not put it in `appsettings*.json`.

Seeded accounts (2FA disabled): `admin@gym.com` / `Admin123!`, `trainer@gym.com` / `Trainer123!`, `user@gym.com` / `User123!`.

## Architecture

Projects under `src/`:

- `GymManagement.Domain`: entities and enums, no dependencies.
- `GymManagement.Application`: services, DTOs, FluentValidation validators, and the **repository interfaces**.
- `GymManagement.Persistence`: `AppDbContext`, `DataSeeder`, repository implementations. References Application and Domain.
- `GymManagement.Api`: controllers, `Program.cs` (DI, middleware, startup schema work), `wwwroot/`.

**Namespaces do not match project or folder names.** Everything is rooted at `GymManagementApi`: entities are `GymManagementApi.Models`, all DTOs share the flat `GymManagementApi.DTOs`, and `AppDbContext` / `DataSeeder` sit in `GymManagementApi`.

### Request flow

Controller → service → repository. Services return `ServiceResult<T>` for expected failures (status code, message, validation errors) rather than throwing; controllers translate a failure into `ErrorResponse`. Validators are discovered by assembly scan but invoked explicitly inside services (`ValidateAsync`). `UsersController` is an exception to the layering: it uses repositories directly and holds business logic.

New repositories and services must be registered by hand in `Program.cs`. The global exception middleware there maps Postgres unique violations (`23505`) to 409, with a special message for the `UX_SessionBookings_ActiveSlot` constraint.

### Database schema: no EF migrations

Startup runs `EnsureCreatedAsync()`, which only creates the schema in an empty database, followed by a large idempotent raw SQL block in `Program.cs` that upgrades existing databases. A schema change therefore has to be made in all of:

1. the entity in Domain,
2. the mapping in `AppDbContext.OnModelCreating` (enums are stored as strings),
3. the SQL block in `Program.cs` (`ADD COLUMN IF NOT EXISTS`, `CREATE TABLE IF NOT EXISTS`, ...).

Some constraints exist only in that SQL, such as the partial unique index preventing double-booking a trainer slot. Startup migration and seeding errors are caught and logged as warnings, so the app still starts with a broken schema: check the logs after changing it.

### Concurrency

Money, membership, registration and OTP flows run inside `IUserRepository.ExecuteInTransactionAsync(action, shouldCommit)` (pass `r => r.IsSuccess` to roll back failed results) and lock rows with `...ForUpdateAsync` repository methods (`SELECT ... FOR UPDATE`). Repository methods guard raw SQL with `Database.IsRelational()` and fall back to LINQ for non-relational providers.

### Auth

JWT bearer with roles `User`, `Trainer`, `Admin`. Registration is a three-step email OTP flow (start → verify email → complete), and login can require a second OTP step; `AuthService` owns both. `EmailVerificationService` performs live DNS MX and SMTP mailbox checks, so registration depends on outbound network access and rejects reserved or disposable domains such as `example.com` and `test.com`. Trainer accounts come from staff invite codes, admin creation, or a trainer request an admin approves; a `Trainer` profile card is linked to its account through the nullable `Trainer.UserId`.

### Dates and time

`Program.cs` enables `Npgsql.EnableLegacyTimestampBehavior`. Booking `SessionDate` and `TimeSlot` are strings (`yyyy-MM-dd`, `HH:mm`).

### Frontend

The entire SPA (markup, CSS and JS) is the single file `src/GymManagement.Api/wwwroot/index.html`, over 15,000 lines: search it rather than reading it whole. There is no frontend build step. API calls mostly go through its `api(path, method, data)` helper. Enums are serialized as strings. `MediaController` writes uploaded images to `wwwroot/uploads/`.
