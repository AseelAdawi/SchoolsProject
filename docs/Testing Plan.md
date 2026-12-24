# مدرستي Testing Plan

Status: current coverage and next-step plan
Version: 0.1
Date: 2026-12-20

## Testing objective

Tests must protect the two highest-risk contracts: a user sees only permitted school data, and each client can complete its supported workflow when the API returns valid or invalid input. Every new feature should add the smallest useful test at the correct layer and at least one authorization/isolation case.

The security-specific execution order, test purpose, and release gates are maintained in Security Execution Plan.md.

## Current test assets

### Backend

Schools.Tests uses WebApplicationFactory and a real PostgreSQL test database. The suite currently covers:

- School row isolation and anonymous visibility.
- New-row school assignment and rejection of foreign-school writes.
- Dashboard authentication behavior.
- App login and JWT school claim.
- Teacher, administrator, and guardian application flows.
- Guardian child scoping.
- Notification creation/read behavior and meeting reminder behavior.
- Dashboard page access with seeded data.

The local test database is expected at 127.0.0.1:5544 with database schools_test and user schools. CI starts PostgreSQL as a GitHub Actions service.

### Mobile

Flutter tests cover:

- Wrong-password behavior.
- Teacher timetable and teacher workflows.
- Administrator summary/teacher workflow.
- Guardian weekly, tasks, marks, events, and announcements.
- Notification polling, read state, local alert deduplication, and meeting scheduling.

Flutter analyze runs in CI before flutter test.

### CI

GitHub Actions runs:

- Backend dotnet test on push and pull request, with PostgreSQL 18.
- Mobile flutter pub get, flutter analyze, and flutter test.

## Test pyramid

| Layer | What it proves | Expected use |
|---|---|---|
| Domain/unit | Pure rules, date calculations, mapping, validation | Fast tests for stable logic |
| Infrastructure | EF mappings, indexes, query filters, migrations | Every schema or tenancy change |
| API integration | Auth, role, ownership, status codes, response contracts | Every new endpoint and security rule |
| Web integration | Route access and key dashboard workflows | Every dashboard feature with authorization or persistence |
| Flutter widget | Role screens, loading/error states, interaction | Every visible mobile workflow |
| End-to-end | Browser/mobile against deployed environment | Release smoke tests, not every CI run |

## Required cases for every feature

1. Happy path for the authorized role.
2. Validation failure with an understandable error.
3. Anonymous or wrong-role access.
4. School A versus School B access.
5. Not-found behavior for a hidden object.
6. Duplicate or retry behavior when the request is repeated.
7. Persistence and migration behavior if the feature changes data.
8. Mobile offline or API failure behavior when the feature is mobile-facing.

## Planned coverage

### Backend

- Add tests for every new school CRUD operation, especially update/delete and bulk operations.
- Add API contract tests for exact response fields and error payloads.
- Add tests for inactive users and expired/revoked token policy once defined.
- Add migration smoke testing against an existing pre-feature database.
- Add tests for timetable swap/move conflict rules and current academic year boundaries.
- Add tests for data retention/export behavior once the policy exists.

### Web

- Add browser automation for login, school setup, student/guardian creation, subject assignment, and timetable editing.
- Test Arabic RTL rendering at narrow viewport widths.
- Test server-rejected forms reopening with the submitted values and visible error.
- Test destructive actions and authorization redirects.

### Mobile

- Test token restoration and sign-out cleanup.
- Test secure token storage after replacing SharedPreferences.
- Test notification polling backoff and a server outage.
- Test time-zone and daylight-saving behavior for scheduled reminders.
- Run Android release build validation in CI.

## Test data policy

- Use deterministic test data with clearly fake names and email addresses.
- Never use production data in tests or demo seeds.
- Each integration test fixture should start from a known database state.
- Do not use a shared mutable production-like database for parallel tests unless isolation is explicit.

## Quality gates

Pull requests must pass:

1. Formatting and static analysis.
2. Backend build and integration tests.
3. Flutter analysis and tests.
4. Migration/model review for schema changes.
5. Security review for new roles, endpoints, identifiers, or personal data.

Release candidates additionally require:

- A staging smoke test.
- Database backup verification.
- A migration rehearsal and rollback decision.
- Mobile release build installation.
- Manual verification of login, tenant isolation, and the highest-value school workflow.

## Test environments

| Environment | Database | Purpose |
|---|---|---|
| Local development | schools_dev | Manual development and demo seed |
| Local tests | schools_test | Integration tests; reset by the test fixture |
| CI | Ephemeral PostgreSQL service | Repeatable pull-request validation |
| Staging | Separate managed PostgreSQL | Release rehearsal with safe synthetic data |
| Production | Managed PostgreSQL | Real data; never used for tests |

## Failure handling

When a test fails:

1. Classify it as product behavior, infrastructure/environment, flaky timing, or test defect.
2. Do not weaken an authorization or isolation assertion to make CI green.
3. Keep the smallest reproducing test.
4. Fix the root cause and record a regression case.
