# مدرستي Requirements

Status: baseline for the current implementation
Version: 0.1
Date: 2026-12-20

## Purpose

Ghiras is a multi-school platform for daily school administration. One installation serves more than one school, while each school sees only its own operational data. The web dashboard is Arabic and right-to-left; the Flutter application serves teachers, school administrators, and guardians.

This document is the product baseline. A feature is not ready because it is mentioned here; it is ready when its acceptance criteria, API behavior, data rules, and tests are implemented.

## Product goals

1. Give a school administrator one reliable place to manage the school year, classes, subjects, teachers, students, timetable, tasks, announcements, events, meetings, salaries, supplies, and reports.
2. Give teachers a focused mobile workflow for timetable, assignments, exams, marks, evaluations, radio, meetings, and school events.
3. Give guardians a safe view of their own children, including weekly evaluation, tasks, marks, announcements, events, and notifications.
4. Keep schools isolated by design so a user cannot read or write another school’s rows.
5. Prefer simple, auditable workflows over a large feature surface.

## Actors and permissions

| Actor | Main responsibilities | Data scope |
|---|---|---|
| Platform owner | Creates and manages schools and the first school administrators | All schools |
| School administrator | Configures one school and manages its operational data and accounts | One school |
| Teacher | Records teaching work, marks, evaluations, radio topics, and meeting requests | Assigned classes and own meetings |
| Guardian | Reads the children linked to the account | Linked children and their school content |

There is currently no separate student login role. Attendance exists in the domain model but has no user-facing workflow.

## Functional requirements

### Identity and tenancy

- FR-01: Users must sign in with an email and password.
- FR-02: The web dashboard must use a secure session cookie.
- FR-03: Mobile clients must use a bearer token issued by the API.
- FR-04: Every school-owned row must carry a SchoolId.
- FR-05: A school user must see and modify only rows belonging to that school.
- FR-06: The platform owner may see all schools, but is not a school tenant.
- FR-07: Creating a school account, teacher account, or guardian account must not expose another school’s data.

### School setup

- FR-10: The platform owner can create schools and school administrators.
- FR-11: A school administrator can create the current academic year.
- FR-12: A school administrator can manage grade levels and sections.
- FR-13: A school administrator can assign a homeroom teacher to a section.
- FR-14: A school administrator can create subjects and assign each subject to a section and, optionally, a teacher.
- FR-15: A subject may have a stable display color.

### People and learning

- FR-20: A school administrator can manage teachers, active status, salary base, specialty, and teaching assignments.
- FR-21: A school administrator can manage students, enrollment, and guardian details.
- FR-22: A school administrator can create teacher and guardian app accounts from the dashboard.
- FR-23: A teacher can see their current timetable and teaching assignments.
- FR-24: A teacher can create and delete daily or weekly assignments for an assigned class subject.
- FR-25: A teacher can create exams, enter marks, and revise marks for students in the assigned class.
- FR-26: A teacher can submit one weekly evaluation per student and subject; resubmission updates the existing evaluation.
- FR-27: A guardian can see only linked children and their current classes, tasks, marks, and evaluations.

### Operations and communication

- FR-30: A school administrator can create announcements targeted to the whole school, teachers, guardians, students, or a class.
- FR-31: A school administrator can create school events and meetings.
- FR-32: A teacher can request a meeting; the administrator can confirm or remove it.
- FR-33: Users can read their notifications; the API reports unread count and supports marking them read.
- FR-34: Upcoming confirmed meetings can produce a half-hour reminder.
- FR-35: A school administrator can manage radio topics, complaints, salaries, supplies, and reports through the dashboard.
- FR-36: The timetable must prevent two lessons from occupying the same class, day, and period.

### Reliability and usability

- FR-40: Validation errors must be returned in a form the web and mobile clients can display.
- FR-41: Destructive operations must require an explicit action and must preserve referential integrity.
- FR-42: The dashboard must remain usable on narrow screens and support Arabic RTL layout.
- FR-43: Offline or failed notification polling must not sign the user out or lose the current notification list.

## Non-functional requirements

These are target constraints for production. Numbers marked “to be confirmed” are intentionally not invented.

| Area | Requirement |
|---|---|
| Security | HTTPS in production, no production secrets in source control, least-privilege authorization, tenant isolation tested at API and database boundaries |
| Availability | Database backups and a tested restore procedure; exact uptime target to be confirmed |
| Performance | Common dashboard/API reads should complete within 500 ms at the expected school size; expected school and user counts are to be confirmed |
| Privacy | Store only school data needed for the product; define retention for marks, complaints, salary records, and notifications |
| Accessibility | Keyboard-friendly forms, readable contrast, semantic labels, and mobile screen-reader labels for key actions |
| Observability | Structured application logs, health checks, migration visibility, and alerting for repeated failures |
| Compatibility | .NET 10 backend, PostgreSQL, Flutter stable channel, Android and web app support |

## Out of scope for the current baseline

- Payroll accounting, bank transfers, or government payroll integration.
- Student self-service accounts.
- Real-time chat or live classroom video.
- Attendance screens and attendance reporting.
- File/document uploads and media storage.
- Multiple campuses inside one school unless the data model is explicitly extended.
- Push notifications through FCM/APNs; the current mobile design uses API polling and local notifications.

## Acceptance gates for each feature

Before a feature is considered complete:

1. The requirement and role permissions are written down.
2. The domain model and migration are updated if data changes.
3. API and dashboard/mobile behavior are consistent.
4. Cross-school access is covered by a test.
5. Validation, authorization, and failure behavior are covered.
6. The CI build and applicable tests pass.
7. The user-facing documentation is updated.

## Recommended delivery phases

1. **Foundation:** requirements, architecture, database rules, security baseline, CI, environment configuration.
2. **School setup:** schools, academic years, grades, sections, subjects, teachers, students, guardian links.
3. **Teaching loop:** timetable, assignments, exams, marks, weekly evaluations.
4. **Communication:** announcements, events, meetings, notifications, local reminders.
5. **Operations:** salaries, supplies, reports, attendance.
6. **Production readiness:** backups, monitoring, rate limiting, secure mobile storage, release and rollback rehearsal.

## Decisions still needed

- Expected number of schools, users, students, and peak concurrent users.
- Required uptime, recovery point objective, and recovery time objective.
- Data retention and deletion rules.
- Whether guardians need access to attendance in the first production release.
- Whether mobile push delivery is required or polling is sufficient.
- Whether a school can have more than one current academic year.
