# مدرستي Security Plan

Status: baseline and production hardening plan
Version: 0.1
Date: 2026-12-20

The actionable, test-by-test rollout is in Security Execution Plan.md. This document defines the security policy; that document defines the order of implementation and release gates.

## Security objective

Ghiras handles student identity and education data, guardian relationships, teacher evaluations, complaints, and salary information. The primary security objective is to prevent cross-school access and unauthorized role actions while keeping credentials and production data protected.

The security model is currently application-centric. It needs operational controls, secure mobile storage, monitoring, and a release checklist before production.

## Current controls

The dependency audit initially found vulnerable .NET packages in the resolved local graph. After restore, the project resolves the fixed .NET 10.0.16 line and an explicit Microsoft.Bcl.Cryptography 10.0.16 reference; the current audit reports no vulnerable packages. The audit must remain part of CI because a clean result is time-dependent.

### Authentication

- ASP.NET Identity stores users, password hashes, roles, lockout state, and email identity.
- Browser users authenticate with an application cookie.
- Mobile users authenticate through /api/auth/login and receive a signed JWT.
- Login failures use Identity lockout configuration.
- JWT issuer, audience, key, and lifetime are validated.
- Production requires a JWT key of at least 32 characters.

### Authorization

- Roles are PlatformOwner, SchoolAdmin, Teacher, and Guardian.
- Dashboard pages declare role authorization.
- API groups declare bearer policies.
- Teacher operations validate the teacher-to-subject relationship.
- Guardian operations validate the guardian-to-child relationship.
- Cross-school records are rejected by tenant query filters and write guards.

### Data protection

- School-owned records carry SchoolId.
- EF Core global filters restrict reads to the current tenant.
- GuardSchools rejects empty or foreign school ownership on writes.
- Foreign keys and restrictive delete behavior protect relationships.
- Production configuration files are excluded from source control.

### Transport and mobile

- Production mobile builds are expected to use HTTPS.
- Android cleartext traffic is explicitly limited to localhost and 127.0.0.1 for development.
- Android requests notification and boot permissions for local meeting reminders.

## Threats and controls

| Threat | Current control | Required follow-up |
|---|---|---|
| User reads another school’s rows | Global tenant filter and isolation tests | Add endpoint-level negative tests for every new endpoint |
| User writes another school’s rows | GuardSchools plus relationship checks | Review all bulk updates and deletes |
| Teacher acts on another teacher’s class | Teacher relationship queries | Add a centralized authorization policy/service for complex actions |
| Guardian reads another child | Guardian link query | Test removed links and inactive accounts |
| Stolen mobile token | 30-day JWT and sign-out cleanup | Move token from SharedPreferences to secure platform storage; consider refresh/revocation |
| Brute-force login | Identity lockout | Add rate limiting, audit logging, and alerting |
| CSRF on dashboard forms | ASP.NET antiforgery middleware | Keep API antiforgery disabled only because API uses bearer authentication |
| Misconfigured CORS | Development-only permissive policy | Use an explicit production allowlist or disable browser cross-origin access |
| Secret leakage | Production settings are external | Use a secret manager and scan commits/CI logs |
| Database exposure | PostgreSQL connection string configuration | Private network, firewall, TLS, least-privilege DB user |
| Sensitive data deletion | Restrictive FKs | Define retention, export, archive, and approved deletion procedures |
| Background-job duplication | Idempotent notification unique index | Add job metrics and failure alerting |

## Required production changes

Before production:

1. Set HTTPS and redirect HTTP to HTTPS.
2. Store ConnectionStrings:Default, Jwt:Key, Owner credentials, and any future provider keys in a secret manager.
3. Replace development CORS with an explicit origin list.
4. Move mobile tokens to flutter_secure_storage or an equivalent platform-backed store.
5. Add rate limiting to login and sensitive write endpoints.
6. Add security headers, including a reviewed Content-Security-Policy for the dashboard.
7. Add structured audit records for account creation, role changes, marks, complaints, salary records, and destructive actions.
8. Add health/readiness checks that do not disclose database credentials or internal exception details.
9. Configure PostgreSQL network access, TLS, backups, and least-privilege roles.
10. Run dependency, secret, and container scans in CI.
11. Review personal-data retention and incident-response obligations with the organization.

## Secrets policy

- Never commit production appsettings files, JWT keys, database passwords, certificates, or provider credentials.
- Development credentials may remain local only; they must not be reused in production.
- Rotate JWT keys and database credentials on a defined schedule and after suspected disclosure.
- Do not write access tokens, passwords, marks, complaints, or salary details to ordinary logs.
- Mask email addresses, user IDs, and school IDs in logs where full values are not needed.

## Security test plan

At minimum, automated tests must cover:

- Anonymous access to dashboard pages and APIs.
- Wrong-role access to every role-specific API group.
- School A cannot read School B data through list, detail, search, update, delete, or bulk operations.
- A teacher cannot modify an unassigned class subject, exam, student, or evaluation.
- A guardian cannot query an unlinked student by guessing its UUID.
- Inactive users cannot sign in or use an existing token according to the chosen policy.
- Repeated login failures trigger the expected lockout/rate-limit response.
- Notification reads and meeting reminders cannot cross user or school boundaries.

## Incident response minimum

1. Disable the affected account or rotate the affected credential.
2. Preserve relevant application, authentication, and database audit logs.
3. Identify schools, users, and data touched.
4. Contain the issue and deploy a tested fix.
5. Rotate tokens/secrets if exposure is possible.
6. Notify the organization and affected parties according to its policy.
7. Record the root cause and add a regression test.
