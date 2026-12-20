# Ghiras Database Design

Status: baseline for the current EF Core model
Version: 0.1
Date: 2026-12-20

## Design principles

- PostgreSQL is the source of truth.
- Entity identifiers are UUIDs generated as Version 7 by the domain base entity.
- All school-owned operational rows inherit from SchoolEntity and include SchoolId.
- Identity users are stored by ASP.NET Identity and may belong to one school; the platform owner has no school.
- Foreign-key deletes are restrictive by default so school history is not silently removed.
- Schema changes are represented by committed EF Core migrations.

## Core relationship model

    School
      ├── AcademicYear
      │     └── GradeLevel
      │            └── ClassRoom
      │                 ├── Enrollment ── Student ── StudentGuardian ── Guardian
      │                 ├── ClassSubject ── Subject
      │                 │                  └── Teacher
      │                 └── TimetableSlot
      ├── Teacher ── SalaryPayment
      ├── Student ── StudentComplaint
      ├── SupplyItem ── SupplyMovement
      ├── Announcement
      ├── SchoolEvent
      ├── RadioTopic
      ├── StaffMeeting
      └── Notification ── AppUser

Assignments, exams, exam marks, evaluations, attendance, and timetable slots hang off the current class/subject/student relationships.

## Table and entity catalog

| Entity/table | Purpose | Tenant-owned |
|---|---|---|
| School | School tenant and school-level lesson-time defaults | No |
| AcademicYear | School year and current-year flag | Yes |
| GradeLevel | Ordered grade, optional capacity | Yes |
| ClassRoom | Section in a grade and academic year | Yes |
| Subject | School subject and optional color index | Yes |
| Teacher | Teacher profile and optional Identity account | Yes |
| ClassSubject | Subject taught in a class by an optional teacher | Yes |
| Student | Student profile | Yes |
| Enrollment | Student membership in a section/year | Yes |
| Guardian | Parent/guardian profile and optional Identity account | Yes |
| StudentGuardian | Student-to-guardian relationship and relation label | Yes |
| Assignment | Daily or weekly work for a class subject | Yes |
| AssignmentResult | Per-student assignment state and note | Yes |
| Exam | Exam definition for a class subject | Yes |
| ExamMark | Per-student exam mark and note | Yes |
| StudentEvaluation | Teacher evaluation, rating, date, and comment | Yes |
| Attendance | Student state for a day and class | Yes |
| SalaryPayment | Monthly salary components and paid date | Yes |
| SupplyItem | Stock item and reorder threshold | Yes |
| SupplyMovement | Positive or negative stock movement | Yes |
| TimetableSlot | Subject/class in a weekly day and period | Yes |
| Announcement | Targeted school communication | Yes |
| StudentComplaint | Complaint, resolution, and dates | Yes |
| SchoolEvent | Activity, meeting, or holiday with optional time | Yes |
| RadioTopic | Daily or whole-week radio item | Yes |
| StaffMeeting | Administration/teacher meeting and confirmation state | Yes |
| Notification | Materialized user notification and read state | Yes |
| AspNetUsers and Identity tables | Authentication, roles, claims, and login state | AppUser has optional school |

## Important constraints and indexes

The following constraints are part of the data contract:

- Enrollment(StudentId, ClassRoomId) is unique.
- StudentGuardian(StudentId, GuardianId) is unique.
- ClassSubject(ClassRoomId, SubjectId) is unique.
- ExamMark(ExamId, StudentId) is unique.
- AssignmentResult(AssignmentId, StudentId) is unique.
- Attendance(StudentId, Day) is unique.
- SalaryPayment(TeacherId, Year, Month) is unique.
- TimetableSlot(ClassRoomId, Day, Period) is unique.
- Notification(UserId, Kind, SourceId) is unique.
- SchoolId is indexed on every school-owned table.
- Notification.UserId references AppUser with cascade delete; school relationships are restrictive.

The application also validates:

- An exam mark is within the exam maximum.
- A teacher may modify only their class subjects and students.
- A guardian may query only linked children.
- A timetable move cannot create a duplicate class/day/period slot.

## Tenant isolation

The tenant filter is built into SchoolsDbContext for every entity implementing ISchoolOwned. The filter is based on ICurrentTenant:

- School user: SchoolId equals the claim school.
- Platform owner: SeesAllSchools is true.
- Anonymous or unknown tenant: no school rows match.

SaveChanges and SaveChangesAsync call GuardSchools. New rows inherit the current school if their SchoolId is empty. Rows with another school ID and any attempted SchoolId mutation are rejected.

This is an application-enforced boundary backed by foreign keys. It is not PostgreSQL row-level security yet. Production hardening should decide whether database-level RLS is required for the deployment threat model.

## Migration policy

Committed migrations currently include:

1. Initial schema.
2. School life entities.
3. App support.
4. Notifications and event/meeting reminder fields.
5. Grade capacity.
6. Subject color.
7. School lesson times.

Rules:

- Never edit an applied migration.
- Add a new migration for every schema change.
- Review generated SQL for destructive operations.
- Run migrations deliberately in production using the application’s --migrate mode.
- Back up before production migrations.
- Keep the model snapshot in the same commit as its migration.

## Data lifecycle and open decisions

The current model does not define deletion or retention policy. Before production, decide:

- How long marks, evaluations, complaints, salary records, and notifications are retained.
- Whether inactive students and teachers are soft-deactivated or eventually anonymized.
- Whether a student can have multiple active enrollments in the same academic year.
- Whether more than one academic year may be marked current.
- Whether attendance uniqueness should include ClassRoomId in addition to StudentId and Day.
- Whether notification materialization is sufficient at scale or should be replaced by event delivery.

## Schema review checklist

For every new entity:

1. Decide whether it is tenant-owned.
2. Add the entity and DbSet.
3. Add relationships, delete behavior, precision, and indexes.
4. Confirm the global filter includes it.
5. Add migration and snapshot.
6. Add cross-school read and write tests.
7. Document retention and sensitive fields.
