# مدرستي API Documentation

Status: current endpoint reference, not yet generated from OpenAPI
Version: 0.1
Date: 2026-12-20

## Base URL and authentication

The API is mounted under /api.

- Login: POST /api/auth/login with JSON credentials.
- Mobile requests: Authorization: Bearer <token>.
- The JWT issuer is schools and the audience is schools-apps.
- Token lifetime is currently 30 days.
- Browser dashboard requests use the Identity cookie and are not documented as mobile API clients.
- Successful empty operations return 204 where noted.

All date values are ISO date values. Time values are ISO time values. IDs are UUIDs.

## Common errors

| Status | Meaning |
|---|---|
| 200 | Successful response with a body |
| 204 | Successful operation without a body |
| 400 | Validation or business-rule error; response may contain { error: string } |
| 401 | Missing, invalid, or expired authentication |
| 403 | Authenticated user lacks the required role or object ownership |
| 404 | Requested object does not exist in the caller’s visible tenant scope |

Clients must not assume that a 404 reveals whether a hidden object exists.

## Identity endpoints

### POST /api/auth/login

Request:

    { "email": "teacher@example.com", "password": "password" }

Response:

    {
      "token": "...",
      "user": {
        "id": "uuid",
        "email": "teacher@example.com",
        "name": "...",
        "schoolId": "uuid",
        "roles": ["Teacher"]
      }
    }

### GET /api/me

Authorization: any valid bearer user. Returns the same user description used by login.

### GET /api/guardian/children

Authorization: Guardian. Returns the authenticated guardian’s linked children, their current class IDs, class names, and grade names.

## Teacher endpoints

All endpoints in this section require a Teacher bearer token.

| Method and path | Purpose |
|---|---|
| GET /api/teacher/timetable | Current-year lessons for the signed-in teacher; includes day, period, class, subject, and subject color |
| GET /api/teacher/subjects | Current teaching assignments used to select a class subject |
| GET /api/teacher/assignments | Current-year assignments for the signed-in teacher |
| POST /api/teacher/assignments | Create a daily or weekly assignment for an assigned class subject |
| DELETE /api/teacher/assignments/{id} | Delete an assignment owned by the teacher’s class subject |
| GET /api/teacher/exams | List the teacher’s current-year exams |
| POST /api/teacher/exams | Create an exam with subject, title, date, and maximum mark |
| GET /api/teacher/exams/{id} | Get an exam with its class, subject, students, and marks |
| PUT /api/teacher/exams/{id}/marks | Replace/update marks for students in the exam class |
| DELETE /api/teacher/exams/{id} | Delete an exam and its marks |
| GET /api/teacher/evaluations?classSubjectId={id} | Get this week’s evaluations for a class subject |
| POST /api/teacher/evaluations | Create or update a student’s weekly evaluation |

Typical input objects:

    NewAssignment:
    { "classSubjectId": "uuid", "kind": 0, "title": "...", "details": "...", "dueOn": "2026-12-20" }

    NewExam:
    { "classSubjectId": "uuid", "title": "...", "heldOn": "2026-12-20", "maxMark": 100 }

    NewEvaluation:
    { "studentId": "uuid", "classSubjectId": "uuid", "rating": 1, "comment": "..." }

## Staff and shared endpoints

These endpoints are available to authenticated app users where the role rules allow them. Staff means the school administrator or teacher.

| Method and path | Purpose |
|---|---|
| GET /api/radio | List radio topics visible to staff |
| POST /api/radio | Create a radio topic; staff input is validated against available class/teacher choices |
| DELETE /api/radio/{id} | Delete a visible radio topic |
| GET /api/meetings | Teacher’s own/all-teacher meetings or the administrator’s school meetings |
| POST /api/meetings | Administrator creates a meeting; teacher creates a request for themselves |
| POST /api/meetings/{id}/confirm | Administrator confirms a meeting request |
| DELETE /api/meetings/{id} | Administrator removes a meeting; teacher can remove their own unconfirmed request |
| GET /api/notifications | Latest notifications for the authenticated user, plus unread count |
| POST /api/notifications/read | Mark the authenticated user’s unread notifications as read |
| GET /api/events | Events visible to the user; guardians are limited by child classes |
| GET /api/announcements | Announcements visible to the user’s role and child classes |

Notification response shape:

    {
      "unread": 2,
      "items": [
        {
          "id": "uuid",
          "kind": 2,
          "sourceId": "uuid",
          "title": "...",
          "body": "...",
          "createdAt": "2026-12-20T10:00:00Z",
          "read": false
        }
      ]
    }

NotificationKind values are Announcement 0, Event 1, Meeting 2, MeetingReminder 3, and MeetingRequest 4.

## School administrator endpoints

All endpoints in this section require a SchoolAdmin bearer token.

| Method and path | Purpose |
|---|---|
| GET /api/admin/summary | Counts and pending operational indicators |
| GET /api/admin/teachers | Teacher list with teaching, timetable, evaluation, and exam indicators |
| GET /api/admin/teachers/{id} | Teacher detail, timetable, assignments, exams, and evaluations |
| GET /api/admin/choices | Classes, teachers, and other choices needed for meeting/radio forms |

The larger school CRUD workflow currently lives in Blazor dashboard pages and uses the server-side DbContext directly rather than public JSON endpoints. New mobile consumers should receive explicit API endpoints instead of depending on page internals.

## Guardian child endpoints

The child ID is part of the URL and the server verifies the guardian link.

| Method and path | Purpose |
|---|---|
| GET /api/guardian/children/{studentId}/week | Weekly evaluations and one-word weekly result |
| GET /api/guardian/children/{studentId}/marks | Exams and marks for the child’s current classes |

## Authorization contract

- Never trust a UUID from the client as proof of ownership.
- The route role is necessary but not sufficient; the endpoint must validate school, teacher assignment, or guardian link.
- Hidden objects should return 404 or an empty scoped result rather than another school’s data.
- Bulk update and delete endpoints must apply the same ownership conditions as detail endpoints.

## Versioning and documentation work

The API has no formal version prefix and no generated OpenAPI document yet. Before external integrations:

1. Add an OpenAPI document generated from endpoint contracts.
2. Define stable DTOs and error schemas.
3. Choose a version strategy, such as /api/v1.
4. Add contract tests for the mobile client.
5. Document pagination, filtering, sorting, and rate limits before lists grow.
6. Do not expose EF entity shapes as a long-term public contract.
