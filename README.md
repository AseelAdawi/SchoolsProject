# Ghiras (غِراس)

A platform for running schools: classes, teachers and their salaries, students,
homework, exams and marks, supplies and reports, with a web dashboard for the
school and mobile apps for staff and for parents. One installation serves many
schools; each school sees only its own data.

## Layout

- `backend/` - .NET 10 solution (`Schools.slnx`)
  - `src/Schools.Domain` - the data model
  - `src/Schools.Infrastructure` - PostgreSQL through EF Core, migrations, per-school isolation
  - `src/Schools.Web` - the dashboard (Blazor, Arabic, right-to-left) and the `/api` used by the apps
  - `tests/Schools.Tests` - tests that run the real application against a test database
- `mobile/` - the Flutter app for teachers, the administration and parents (see its README)

## Running it locally

Needs the .NET 10 SDK and PostgreSQL. The development settings expect a server
on `127.0.0.1:5544` with user `schools` (no password) and the databases
`schools_dev` and `schools_test`; change `appsettings.Development.json` to
match your own.

    cd backend/src/Schools.Web
    dotnet run

Open http://localhost:5072 and sign in as the platform owner from the
development settings. The owner adds schools; each school gets an administrator
who adds its classes, teachers and students.

The school administrator's dashboard has: classes, subjects (and which teacher
teaches which subject to which class), teachers, students, the weekly
timetable, daily and weekly tasks, announcements, events, complaints about
students, the school radio, meetings with teachers, salaries, supplies and
reports; it also gives teachers and parents their app accounts. Exams, marks
and weekly evaluations are entered by teachers in the app. Attendance is in
the data model but has no screens yet.

    cd backend
    dotnet test

## Production

`ConnectionStrings:Default` and `Jwt:Key` (32+ characters) must be supplied by
the environment, never committed. The first platform owner is created from
`Owner:Email` and `Owner:Password`. The schema is updated deliberately with
`dotnet Schools.Web.dll --migrate`.
