# Ghiras System Architecture

Status: baseline for the current implementation
Version: 0.1
Date: 2026-12-20

## Architectural decision

Ghiras uses a modular monolith: one .NET web process contains the Blazor dashboard, the mobile API, authentication, background reminders, and the EF Core data access layer. PostgreSQL is the system of record. This is the right level of separation for the current product because school workflows share the same domain and transaction boundaries.

Do not split the system into microservices until scale, team ownership, or independent deployment is a demonstrated need. A split would make tenant isolation, identity, and transactional school workflows harder to reason about.

## Context

    Platform owner / school administrator
                    |
                    v
    Browser ----> Schools.Web <---- Flutter app
                    |
                    v
       Schools.Infrastructure / EF Core / Npgsql
                    |
                    v
                PostgreSQL

The browser uses the dashboard and cookie authentication. The Flutter app uses JSON endpoints under /api and bearer JWT authentication. The same process runs a reminder background service.

## Solution structure

| Component | Responsibility | Current technology |
|---|---|---|
| Schools.Domain | Entities, enums, role names, tenant contracts | .NET 10 class library |
| Schools.Infrastructure | EF Core context, Identity store, query filters, migrations | PostgreSQL, EF Core, Npgsql, ASP.NET Identity |
| Schools.Web | Blazor pages, API endpoints, auth setup, demo seed, notifications | ASP.NET Core, Blazor, JWT bearer, cookie auth |
| Schools.Tests | Real application tests and school-isolation checks | xUnit, WebApplicationFactory, PostgreSQL |
| mobile | Role-based teacher/admin/guardian client | Flutter/Dart |
| .github/workflows/tests.yml | Backend and mobile CI | GitHub Actions |

## Request flows

### Browser request

1. The user signs in at /login.
2. ASP.NET Identity issues a session cookie containing role and school claims.
3. Blazor pages use the scoped SchoolsDbContext.
4. The context reads the current tenant from HttpTenant.
5. EF Core query filters restrict every ISchoolOwned entity to the school claim, except for the platform owner.
6. SaveChanges checks that a new or modified row cannot be assigned to another school.

### Mobile request

1. The app posts credentials to /api/auth/login.
2. The server validates the Identity password and returns a 30-day JWT.
3. The token carries identity, role, full name, and school claims.
4. The app sends Authorization: Bearer on later /api requests.
5. endpoint groups enforce role policies, then use the same tenant-filtered DbContext.
6. The app polls notifications while signed in and schedules meeting reminders locally.

### Notification flow

1. An announcement, event, or meeting is created or confirmed.
2. Notifications are materialized for the relevant users and stored in PostgreSQL.
3. The mobile app reads the latest 50 items and unread count.
4. New items are shown once on the device.
5. Confirmed meetings and meeting events are scheduled as local reminders 30 minutes before start.
6. ReminderService checks all schools every 30 seconds and writes server-side reminder records when required.

## Tenancy model

The tenant boundary is enforced in three places:

1. Domain convention: school-owned entities implement ISchoolOwned and carry SchoolId.
2. Query boundary: SchoolsDbContext installs a global query filter based on ICurrentTenant.
3. Write boundary: GuardSchools assigns the current school to new rows and rejects cross-school changes.

The platform owner is the only all-school context. Background work that intentionally processes every school uses FixedTenant.Platform. New background jobs must make this choice explicit.

The database has SchoolId foreign keys and indexes on school-owned tables. Application code must still validate relationships because a valid row ID from the same database is not automatically valid for the current user’s school.

## Authentication and authorization boundary

- Browser authentication uses ASP.NET Identity cookies.
- Mobile authentication uses JWT bearer tokens.
- Dashboard pages use role attributes and navigation visibility.
- API route groups use Bearer policies for Teacher, SchoolAdmin, Guardian, or any authenticated app user.
- User-to-school membership is represented by AppUser.SchoolId.
- Teacher and guardian domain records link back to the Identity user with UserId.

Authentication proves who the user is. Authorization must still prove that the user may act on the requested school row, class, student, or meeting.

## Data and transaction boundary

The DbContext is the transaction boundary for a normal request. A migration changes the schema deliberately. The application currently runs migrations automatically in Development and Testing, while production requires the explicit --migrate argument.

Do not add a second data-access path that bypasses SchoolsDbContext without documenting how it preserves tenant filters and write guards.

## Current strengths

- Clear modular-monolith boundary.
- Shared domain rules for dashboard and mobile API.
- Database-backed tenant isolation with tests.
- Explicit role policies.
- Migrations committed with schema changes.
- CI runs backend and mobile checks on push and pull request.

## Current architectural gaps

- No health endpoint or readiness check is defined.
- No external distributed job queue; ReminderService is process-local.
- The mobile token is persisted through SharedPreferences rather than a platform secure store.
- Development CORS is permissive; production origin policy is not yet described in configuration.
- No versioned API namespace or OpenAPI publication.
- No centralized structured audit log for sensitive changes.
- No documented backup, restore, or disaster-recovery environment.

## Architecture rules for future work

1. Preserve the modular monolith unless a measurable need justifies a boundary change.
2. Every new school-owned entity implements ISchoolOwned and gets a migration, index, query-filter coverage, and isolation test.
3. Every new endpoint states its role policy and validates object ownership.
4. Keep UI behavior out of domain and infrastructure projects.
5. Keep API DTOs separate from EF entities when a response or input is not a direct domain representation.
6. Keep background jobs idempotent and safe to run again.
7. Record an ADR when a decision changes tenancy, authentication, deployment, or data retention.
