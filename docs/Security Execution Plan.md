# مدرستي Security Execution Plan

Status: staged implementation checklist
Version: 0.1
Date: 2026-12-20

## How to use this plan

Security work is part of every feature, not a final task before release. Each phase has four parts:

- **Action:** what we change.
- **Reason:** what risk it reduces.
- **Test:** how we prove the change works.
- **Done when:** the release gate for that phase.

The phases are ordered by risk. Phase 0 is immediate. Later phases can follow normal product development, but no production release should skip the gates.

## Current security assessment

| Area | Current state | Priority |
|---|---|---|
| Password storage | ASP.NET Identity hashes passwords; current implementation uses the framework default, not a custom Argon2id/bcrypt hasher | Decide and test before changing |
| Login lockout | Identity lockout is configured and login uses lockout-on-failure | Strengthen with API rate limiting and monitoring |
| Password recovery | No complete forgot/reset-password user flow is implemented | Implement before real users depend on the system |
| Server authorization | Role policies, tenant filters, write guards, and relationship checks exist | Expand negative tests for every new endpoint |
| Input validation | Several endpoints validate business rules; no single validation standard covers all inputs | Make validation explicit and consistent |
| API protection | JWT bearer authentication exists; development CORS is permissive; no rate limiter is configured | Immediate before public exposure |
| Mobile token storage | Token is persisted with SharedPreferences | Replace with platform secure storage |
| HTTPS and cookies | Production is expected to use HTTPS, but secure cookie settings are not explicitly hardened in code | Harden before staging |
| Secrets | Production settings are excluded, but development/demo passwords are present in source | Move local secrets to user secrets and keep demo credentials isolated |
| Dependencies | The first audit found .NET vulnerabilities; the current restore now reports none after pinning Microsoft.Bcl.Cryptography 10.0.16 | Keep audit in CI |
| File uploads | No upload feature exists | Design before adding uploads |
| Backups | Plan exists, no verified operational backup yet | Required before production |
| Logging | No sensitive-data logging was found in the current feature set; no audit log exists | Add security events without secrets |
| Penetration testing | Not performed | Required before production |

## Phase 0: secure the development baseline now

### 0.1 Keep dependencies free of known vulnerabilities

**Action:** Run dotnet list package --vulnerable --include-transitive for the solution and Flutter dependency review on every release. Keep the explicit Microsoft.Bcl.Cryptography security pin until the dependency graph no longer needs it.

**Reason:** A vulnerability in a transitive package is still part of the application’s attack surface. The project initially resolved Microsoft.Bcl.Cryptography 10.0.2 and the audit reported a High advisory. The current restore resolves the fixed .NET 10.0.16 line and reports no vulnerable packages.

**Test:** CI fails or blocks release when a high/critical package advisory is unresolved. Review moderate findings instead of silently ignoring them.

**Done when:** A clean audit is captured in CI and package updates have a repeatable owner/process.

### 0.2 Remove real secrets from source

**Action:** Move owner passwords, JWT keys, database passwords, and provider credentials to user-secrets locally and a secret manager in staging/production. Keep only clearly fake demo/test credentials in test-only code.

**Reason:** A repository clone, log, or artifact must not reveal a credential that works against a real installation.

**Test:** Secret scanning, repository history scan, and a startup test that production fails when secrets are missing or weak. Rotate any secret that was ever real and committed.

**Done when:** No production credential exists in tracked files or CI output.

### 0.3 Harden browser transport and cookies

**Action:** Require HTTPS in staging/production. Configure the Identity cookie with SecurePolicy Always, HttpOnly, a deliberate SameSite value, a bounded lifetime, and an explicit sliding-session decision. Keep antiforgery enabled for dashboard forms.

**Reason:** HTTPS protects credentials and session identifiers in transit. Secure and HttpOnly cookies reduce theft through transport and browser script access. SameSite and antiforgery reduce cross-site request attacks.

**Test:** An automated response-header test checks Secure, HttpOnly, SameSite, HSTS in production, and no accidental HTTP login. Test login, logout, expiry, and access after logout.

**Done when:** A staging scan shows no plaintext authentication path and session cookies meet the chosen policy.

### 0.4 Add rate limiting before public exposure

**Action:** Add ASP.NET Core rate limiting with separate policies:

- Login and password recovery: strict per IP plus a user/email key, with 429 and Retry-After.
- Anonymous API: conservative per IP.
- Authenticated reads: fair per user and school.
- Expensive writes and exports: lower limits and concurrency limits.

Use a shared gateway or distributed counter when multiple application instances are deployed; an in-memory limiter is per instance.

**Reason:** Identity lockout protects an account, while rate limiting protects the service and reduces password guessing, scraping, and denial-of-service pressure.

**Test:** Send repeated requests and verify 429, Retry-After, and recovery after the window. Test that one user cannot starve another. Load-test the chosen limits before production.

**Done when:** Login and public API limits are active, observable, and do not block normal school work.

### 0.5 Establish server-side authorization tests

**Action:** For each route, document the required role and object scope. Keep authorization checks on the server even if the UI hides a button.

**Reason:** UI visibility is not a security boundary. A caller can construct an HTTP request manually.

**Test:** For each endpoint, test anonymous, wrong role, same-school allowed, other-school denied, and guessed-ID denied cases. Include update, delete, and bulk operations.

**Done when:** A route cannot be approved without its negative authorization tests.

### 0.6 Establish input-validation rules

**Action:** Validate every request on the backend: required fields, length, allowed enum values, ranges, dates, ownership, and relationship consistency. Reject unexpected or oversized input. Use safe parameterized EF queries and never concatenate SQL.

**Reason:** Client-side validation can be bypassed. Input validation prevents invalid state, abuse, and many injection-style failures.

**Test:** Boundary tests for empty, too long, wrong type, invalid enum, invalid date, negative amount, duplicate relation, foreign-school ID, and oversized JSON body.

**Done when:** Every write endpoint has a validation test matrix and returns a safe, stable error shape.

### 0.7 Define safe logging

**Action:** Log security events such as login success/failure, lockout, authorization denial, token validation failure, account changes, and sensitive record changes. Never log passwords, raw bearer tokens, reset tokens, session IDs, or student/complaint/salary content.

**Reason:** Logs are necessary for investigation, but a log leak must not become a credential or privacy leak.

**Test:** Automated log-capture tests submit credentials and sensitive records and assert that the values do not appear. Review exception middleware and provider logs.

**Done when:** Security events are searchable with correlation IDs, while secrets and sensitive payloads are excluded.

## Phase 1: identity and account recovery

### 1.1 Password hashing decision

**Action:** Do not encrypt passwords and do not double-hash them. ASP.NET Identity already uses an adaptive password hash, and OWASP recognizes PBKDF2, bcrypt, and Argon2id as acceptable families. For this project, choose one:

- Keep the framework PBKDF2 implementation and tune its work factor; this is the lower-risk option because it preserves Identity behavior.
- Move to Argon2id through a well-maintained, reviewed package and a custom IPasswordHasher implementation.

Argon2id is the preferred choice when the deployment can support its memory cost. bcrypt is a fallback/legacy choice and has a 72-byte input limitation in many implementations.

**Migration rule:** Existing hashes cannot be converted to Argon2id without the user’s password. Use a versioned hash format and rehash after a successful login, plus a forced reset path for dormant users. Never delete all existing hashes or silently compare a new algorithm against an old hash.

**Test:** Create users, verify correct and wrong passwords, verify old hashes during migration, verify rehash-on-success, verify no plaintext/hash logging, and benchmark login under expected concurrency.

**Done when:** The selected algorithm, parameters, migration path, and performance budget are recorded in an ADR and covered by tests.

### 1.2 Login protection

**Action:** Keep generic login errors, lockout-on-failure, strong password length, email normalization, and rate limits. Prefer passphrases over arbitrary composition rules. Add optional MFA for platform owners and school administrators before production.

**Test:** Wrong-password sequences, unknown-email sequences, lockout expiry, concurrent attempts, timing behavior, MFA recovery, and audit events.

**Done when:** Brute-force and account-enumeration tests pass without locking out unrelated users.

### 1.3 Password recovery and change

**Action:** Add forgot-password, reset-password, and authenticated change-password flows using Identity reset tokens. Return the same response for an existing and non-existing email. Use short-lived, single-use reset links delivered through a real email provider; do not place passwords in URLs or logs. Revoke or rotate active sessions after a successful reset.

**Test:** Existing email, unknown email, expired token, reused token, tampered token, weak new password, successful reset, old password rejection, and session invalidation.

**Done when:** A user can recover without help-desk access and no endpoint reveals whether an email exists.

## Phase 2: authorization and tenant isolation

### 2.1 Centralize ownership checks

**Action:** Keep the EF query filter and GuardSchools, then add reusable authorization/query methods for teacher assignment, guardian-child link, current academic year, and school ownership. Do not rely on a route role alone.

**Test:** A matrix of all route groups against all roles, schools, object IDs, and operation types. Add regression tests whenever a new entity is added.

### 2.2 Protect sensitive operations

**Action:** Require re-authentication or MFA for platform owner actions, role changes, account creation, salary changes, mark changes, exports, and destructive operations. Add an audit trail with actor, school, action, target type/id, timestamp, result, and correlation ID.

**Test:** Verify a normal session cannot perform elevated actions, audit entries are written, and audit entries omit secrets and sensitive payloads.

## Phase 3: mobile/API security

### 3.1 Token lifecycle

**Action:** Move the mobile token from SharedPreferences to platform secure storage. Prefer short-lived access tokens plus refresh-token rotation and server-side revocation. Until then, keep the 30-day token as a temporary risk accepted only for development.

**Test:** Device restart, sign-out, 401 response, password reset, token theft simulation, refresh rotation reuse, and revoked-token rejection.

### 3.2 API boundary

**Action:** Keep bearer authentication on API routes, explicit role policies, object ownership checks, content-type limits, request-size limits, CORS allowlists, and consistent error responses. Add an API version strategy before external clients depend on the current routes.

**Test:** Missing token, malformed token, wrong issuer/audience, expired token, wrong role, CORS origin checks, oversized body, invalid JSON, and 429 behavior.

## Phase 4: file uploads, when the feature is introduced

There is no upload feature in the current project. Do not add one casually.

When uploads are required:

1. Define an allowlist of business-required types and maximum sizes.
2. Validate extension, MIME type, and file signature; never trust Content-Type alone.
3. Generate the server filename; never use the user filename as a path.
4. Store outside the web root or in a separate object store.
5. Scan or sandbox risky files before making them available.
6. Authorize both upload and download by school and object ownership.
7. Prevent executable content and unsafe inline rendering.
8. Add tests for spoofed types, double extensions, path traversal, oversized files, decompression bombs, and cross-school downloads.

## Phase 5: operations and release assurance

### 5.1 Backups

**Action:** Configure encrypted automated backups, retention, point-in-time recovery where available, and a written restore procedure.

**Test:** Restore to an isolated environment, start the app, run migrations, authenticate, and verify school isolation and representative records.

**Done when:** A restore rehearsal has a measured recovery time and an owner.

### 5.2 Dependency and vulnerability monitoring

**Action:** Run NuGet vulnerability audit, Flutter dependency review, secret scanning, static analysis, and Dependabot/Renovate or an equivalent update process. Pin resolved security-sensitive packages and review every update.

**Test:** Introduce a known vulnerable test dependency in a branch and confirm CI blocks it; then remove it.

### 5.3 Penetration testing

**Action:** Before production, perform an authenticated and unauthenticated test against staging. Cover tenant escape, IDOR, login abuse, reset flow, CSRF, XSS, CORS, JWT validation, rate limits, and sensitive-data exposure.

**Done when:** High and critical findings are fixed or explicitly accepted by the project owner, with regression tests.

### 5.4 Post-release monitoring

**Action:** Monitor login failures, lockouts, 401/403/429 rates, unusual school/user access, error spikes, database health, backup status, dependency advisories, and reminder failures.

**Action after an alert:** Contain, preserve evidence, rotate affected secrets, identify affected users/data, deploy a fix, and add a regression test.

## Release security gate

Do not release to real schools until:

- No unresolved High/Critical dependency vulnerability exists.
- Password recovery, lockout, rate limits, secure cookies, HTTPS, and secret management are verified.
- Tenant and object-level authorization tests pass.
- Sensitive logging tests pass.
- Backups have been restored successfully.
- Staging penetration/security review has no unaccepted High/Critical findings.
- A rollback and incident-response owner is known.

## References

- OWASP Password Storage Cheat Sheet: https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html
- OWASP Authentication Cheat Sheet: https://cheatsheetseries.owasp.org/cheatsheets/Authentication_Cheat_Sheet.html
- OWASP File Upload Cheat Sheet: https://cheatsheetseries.owasp.org/cheatsheets/File_Upload_Cheat_Sheet.html
- OWASP Logging Cheat Sheet: https://cheatsheetseries.owasp.org/cheatsheets/Logging_Cheat_Sheet.html
- Microsoft ASP.NET Core rate limiting: https://learn.microsoft.com/aspnet/core/performance/rate-limit
- Microsoft NuGet vulnerability auditing: https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages
