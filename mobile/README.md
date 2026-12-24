# مدرستي app

One Flutter app for the school's people; the account decides the screens:

- a teacher: today's lessons, tasks for students (by subject), exams and marks, the week's evaluation of each student, the school radio, meetings with the administration, events;
- the school administrator: the school at a glance, how each teacher's week is going, the school radio, meetings, events;
- a parent: how the child's week went in one word, the week's tasks, exams and marks, events and announcements.

Accounts are created in the web dashboard (Teachers and Students pages).

    flutter test
    flutter run -d chrome --dart-define=API_BASE_URL=http://localhost:5072
    flutter build apk --release --dart-define=API_BASE_URL=https://<the server>

`API_BASE_URL` is the server's address, without `/api`. A release build for
Android talks only to an `https` address.
