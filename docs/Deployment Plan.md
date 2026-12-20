# Ghiras Deployment Plan

Status: initial deployment and operations plan
Version: 0.1
Date: 2026-12-20

## Deployment decision

Deploy the modular monolith as one ASP.NET Core process behind HTTPS, backed by PostgreSQL. Serve the Blazor dashboard and /api from the same origin when possible. Build the Flutter app separately with the production API base URL.

The exact cloud provider, domain, region, sizing, and uptime target are not chosen yet. This plan defines the required sequence and controls without assuming a provider.

## Environments

### Development

- .NET 10 SDK and PostgreSQL.
- Development connection string points to schools_dev.
- Development owner credentials and JWT key are local only.
- Optional demo seed creates a complete sample school.
- Flutter may use localhost or 127.0.0.1; Android has explicit local cleartext support for development.

### CI

- GitHub Actions runs backend tests with PostgreSQL 18.
- Mobile CI runs dependency restore, static analysis, and Flutter tests.
- CI must not receive production secrets.

### Staging

- Separate application and PostgreSQL resources.
- HTTPS with a staging domain.
- Synthetic or anonymized data only.
- Production-like migration, backup, logging, and alert configuration.
- Run smoke tests before approving production.

### Production

- One or more ASP.NET Core instances behind a reverse proxy/load balancer.
- Managed PostgreSQL on a private network where available.
- Secret manager for connection string, JWT key, owner bootstrap credentials, and certificates.
- Separate storage and accounts from staging.
- Flutter release builds point only to the production HTTPS API.

## Configuration

Required runtime configuration:

| Setting | Required behavior |
|---|---|
| ConnectionStrings:Default | PostgreSQL connection string; supplied externally |
| Jwt:Key | At least 32 characters; supplied externally and rotated by policy |
| Owner:Email | Initial owner bootstrap value, if bootstrap is enabled |
| Owner:Password | Initial owner bootstrap password; never use a sample password in production |
| Owner:Name | Initial owner display name |
| Allowed origins | Explicit production browser/mobile web origins |

Do not commit production configuration. Validate that the process fails fast when required configuration is missing or too weak.

## Build and release sequence

1. Create a version tag from a green main branch.
2. Run backend build and tests with PostgreSQL.
3. Run Flutter analysis and tests.
4. Build the ASP.NET Core publish output.
5. Build the Flutter web/Android artifacts with the production API base URL.
6. Back up staging and run migrations in staging.
7. Run staging smoke tests.
8. Back up production and verify the backup is usable.
9. Run the application in migration mode with the release artifact.
10. Start the normal application process.
11. Verify health, login, tenant isolation, dashboard, API login, and mobile notification flow.
12. Publish the mobile artifact only after the API is backward-compatible with the app version.

## Database migration procedure

Production schema updates are deliberate:

1. Review the migration and generated SQL.
2. Confirm whether it locks or rewrites large tables.
3. Take a fresh backup.
4. Run the release artifact with --migrate.
5. Check migration history and application logs.
6. Start the normal server.
7. Run smoke tests.

Never use automatic destructive schema recreation in production. A failed migration requires an approved recovery plan; do not manually edit migration history to hide it.

## Backup and recovery

Minimum requirements:

- Automated daily full backups and a defined point-in-time recovery option.
- Encrypted backups with access restricted to operators.
- Retention aligned with school and privacy policy.
- A restore rehearsal at least quarterly or after a major storage change.
- Documented recovery point objective and recovery time objective.

Recovery rehearsal must prove that a restored database can start the application, validate migrations, authenticate a user, and preserve school isolation.

## Operations and observability

Before production, add:

- Liveness and readiness endpoints.
- Application version and migration version in diagnostics.
- Structured logs with request correlation IDs.
- Metrics for request latency, 4xx/5xx rates, login failures, database connections, notification failures, and reminder job failures.
- Alerts for process restarts, database unavailability, backup failure, disk growth, and repeated authentication failures.
- A runbook for common incidents.

Logs must not contain passwords, bearer tokens, or sensitive student, salary, complaint, or evaluation content.

## Rollback

Application rollback:

1. Stop promotion.
2. Keep the database at the migrated version if the prior application is schema-compatible.
3. Deploy the last known-good application artifact.
4. If incompatible, follow the migration-specific recovery plan from the backup; do not guess at destructive down migrations.

Mobile rollback is slower because installed clients remain in the field. API changes must therefore be additive and backward-compatible until the supported app versions have been retired.

## Deployment checklist

- [ ] Domain and HTTPS certificate configured.
- [ ] Secrets are external and rotated.
- [ ] Production CORS/origin policy reviewed.
- [ ] Database is private and encrypted in transit where supported.
- [ ] Backups and restore test completed.
- [ ] Migrations reviewed and staged.
- [ ] Health checks and alerts active.
- [ ] Rate limiting and security headers enabled.
- [ ] Secure mobile token storage released.
- [ ] Smoke tests passed for every role.
- [ ] Rollback owner and procedure are known.

## Open deployment decisions

- Hosting provider and region.
- Container versus managed application service.
- Single instance versus multiple instances.
- PostgreSQL managed service and backup retention.
- Exact domain names and allowed origins.
- Operational ownership and on-call process.
- RPO, RTO, and uptime target.
