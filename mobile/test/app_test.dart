import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:ghiras/api.dart';
import 'package:ghiras/main.dart';
import 'package:ghiras/ui.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:shared_preferences/shared_preferences.dart';

// The app against a pretend server, on a phone-sized screen: every screen of
// every kind of account opens, shows what the server sent, and sends back
// what the user entered.

String day(int fromToday) {
  final d = DateTime.now().add(Duration(days: fromToday));
  return '${d.year.toString().padLeft(4, '0')}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';
}

final todayWeekday = DateTime.now().weekday % 7;

const subjects = [
  {
    'id': 'link-1',
    'classId': 'class-1',
    'class': 'الصف الأول - أ',
    'subject': 'الرياضيات',
    'students': [
      {'id': 'student-1', 'name': 'ليان أحمد'},
      {'id': 'student-2', 'name': 'كريم ناصر'},
    ],
  },
];

/// Answers like the server does, and remembers what was sent to it.
class PretendServer {
  PretendServer(this.role);
  final String role;
  final sent = <String, dynamic>{};

  late final client = MockClient((request) async {
    final path = request.url.path.replaceFirst('/api', '');
    final key = '${request.method} $path';
    if (request.body.isNotEmpty) sent[key] = jsonDecode(request.body);
    final answer = _answer(key, request);
    if (answer == null) return http.Response('', 404);
    return http.Response.bytes(utf8.encode(jsonEncode(answer)), 200, headers: {'content-type': 'application/json; charset=utf-8'});
  });

  Object? _answer(String key, http.Request request) => switch (key) {
        'POST /auth/login' => jsonDecode(request.body)['password'] == 'right-password'
            ? {
                'token': 'token-1',
                'user': {
                  'id': 'user-1',
                  'name': 'منى سالم',
                  'roles': [role],
                },
              }
            : null,
        'GET /teacher/timetable' => [
            {'day': todayWeekday, 'period': 2, 'class': 'الصف الأول - أ', 'subject': 'الرياضيات'},
            {'day': todayWeekday, 'period': 1, 'class': 'الصف الأول - ب', 'subject': 'الرياضيات'},
            {'day': (todayWeekday + 1) % 7, 'period': 4, 'class': 'الصف الأول - أ', 'subject': 'الرياضيات'},
          ],
        'GET /radio' => [
            {'id': 'radio-1', 'day': day(0), 'wholeWeek': false, 'title': 'النظافة', 'details': 'فقرة وحديث', 'class': 'الصف الأول - أ', 'teacher': 'منى سالم'},
          ],
        'GET /meetings' => [
            {'id': 'meeting-1', 'day': day(1), 'at': '10:30:00', 'topic': 'خطة الشهر', 'notes': null, 'teacher': 'منى سالم', 'requestedByTeacher': true, 'confirmed': false},
          ],
        'GET /teacher/subjects' => subjects,
        'GET /teacher/assignments' => [
            {'id': 'task-1', 'kind': 1, 'title': 'مشروع الأشكال', 'details': 'ارسم خمسة أشكال', 'assignedOn': day(0), 'dueOn': day(3), 'class': 'الصف الأول - أ', 'subject': 'الرياضيات'},
          ],
        'POST /teacher/assignments' => {'id': 'task-2'},
        'GET /teacher/exams' => [
            {'id': 'exam-1', 'title': 'اختبار الشهر', 'heldOn': day(-1), 'maxMark': 20, 'class': 'الصف الأول - أ', 'subject': 'الرياضيات', 'students': 2, 'marked': 1},
          ],
        'GET /teacher/exams/exam-1' => {
            'id': 'exam-1',
            'title': 'اختبار الشهر',
            'heldOn': day(-1),
            'maxMark': 20,
            'class': 'الصف الأول - أ',
            'subject': 'الرياضيات',
            'students': [
              {'id': 'student-1', 'name': 'ليان أحمد', 'mark': 18, 'note': null},
              {'id': 'student-2', 'name': 'كريم ناصر', 'mark': null, 'note': null},
            ],
          },
        'PUT /teacher/exams/exam-1/marks' => {},
        'GET /teacher/evaluations' => [
            {'studentId': 'student-1', 'rating': 4, 'comment': 'مجتهدة'},
          ],
        'POST /teacher/evaluations' => {},
        'GET /events' => [
            {'id': 'event-1', 'kind': 1, 'title': 'اجتماع أولياء الأمور', 'details': null, 'location': 'القاعة', 'startsOn': day(2), 'endsOn': null, 'class': null},
            {'id': 'event-2', 'kind': 2, 'title': 'عطلة الشتاء', 'details': null, 'location': null, 'startsOn': day(10), 'endsOn': day(20), 'class': null},
          ],
        'GET /announcements' => [
            {'id': 'notice-1', 'title': 'الزي المدرسي', 'body': 'يبدأ الزي الشتوي الأحد.', 'audience': 0, 'publishedOn': day(-1), 'class': null},
          ],
        'GET /admin/summary' => {'students': 120, 'teachers': 9, 'classes': 6, 'tasksThisWeek': 14, 'openComplaints': 2, 'meetingsToConfirm': 1},
        'GET /admin/teachers' => [
            {'id': 'teacher-1', 'name': 'منى سالم', 'specialty': 'رياضيات', 'hasAccount': true, 'subjects': 2, 'periods': 12, 'tasksThisWeek': 3, 'evaluationsThisWeek': 20, 'exams': 2, 'examsWaitingMarks': 0},
            {'id': 'teacher-2', 'name': 'رنا عودة', 'specialty': 'لغة عربية', 'hasAccount': false, 'subjects': 1, 'periods': 8, 'tasksThisWeek': 0, 'evaluationsThisWeek': 0, 'exams': 1, 'examsWaitingMarks': 1},
          ],
        'GET /admin/teachers/teacher-1' => {
            'name': 'منى سالم',
            'specialty': 'رياضيات',
            'subjects': [
              {'class': 'الصف الأول - أ', 'subject': 'الرياضيات'},
            ],
            'timetable': [
              {'day': 0, 'period': 1, 'class': 'الصف الأول - أ', 'subject': 'الرياضيات'},
            ],
            'assignments': [
              {'kind': 0, 'title': 'تمارين صفحة 24', 'assignedOn': day(0), 'dueOn': day(1), 'class': 'الصف الأول - أ', 'subject': 'الرياضيات'},
            ],
            'exams': [
              {'title': 'اختبار الشهر', 'heldOn': day(-1), 'class': 'الصف الأول - أ', 'subject': 'الرياضيات', 'students': 2, 'marked': 1},
            ],
          },
        'GET /admin/choices' => {
            'teachers': [
              {'id': 'teacher-1', 'name': 'منى سالم'},
            ],
            'classes': [
              {'id': 'class-1', 'name': 'الصف الأول - أ'},
            ],
          },
        'POST /meetings/meeting-1/confirm' => {},
        'GET /guardian/children' => [
            {
              'id': 'student-1',
              'name': 'ليان أحمد',
              'relation': 'الأم',
              'classes': [
                {'id': 'class-1', 'name': 'أ', 'grade': 'الصف الأول'},
              ],
            },
            {'id': 'student-2', 'name': 'كريم ناصر', 'relation': 'الأم', 'classes': []},
          ],
        'GET /guardian/children/student-1/week' => {
            'weekStart': day(-2),
            'weekEnd': day(4),
            'word': 'متميز',
            'rating': 4.0,
            'evaluations': [
              {'subject': 'الرياضيات', 'rating': 4, 'comment': 'مجتهدة وتشارك في الحصة', 'day': day(0)},
            ],
            'tasks': [
              {'kind': 1, 'title': 'مشروع الأشكال', 'details': 'ارسم خمسة أشكال', 'dueOn': day(3), 'subject': 'الرياضيات', 'teacher': 'منى سالم'},
              {'kind': 0, 'title': 'تمارين صفحة 24', 'details': null, 'dueOn': day(0), 'subject': 'الرياضيات', 'teacher': 'منى سالم'},
              {'kind': 0, 'title': 'حفظ جدول الضرب', 'details': null, 'dueOn': day(-1), 'subject': 'الرياضيات', 'teacher': null},
            ],
            'complaints': [
              {'title': 'تأخر صباحي', 'day': day(-1), 'resolved': false},
            ],
          },
        'GET /guardian/children/student-2/week' => {
            'weekStart': day(-2),
            'weekEnd': day(4),
            'word': 'لم يُقيَّم بعد',
            'rating': null,
            'evaluations': [],
            'tasks': [],
            'complaints': [],
          },
        'GET /guardian/children/student-1/marks' => {
            'average': 90.0,
            'exams': [
              {'title': 'اختبار الشهر', 'subject': 'الرياضيات', 'heldOn': day(-1), 'maxMark': 20, 'mark': 18, 'note': 'أحسنتِ'},
              {'title': 'إملاء', 'subject': 'اللغة العربية', 'heldOn': day(-3), 'maxMark': 10, 'mark': null, 'note': null},
            ],
          },
        _ => null,
      };
}

/// Starts the app on a phone-sized screen and signs in through the sign-in screen.
Future<PretendServer> signIn(WidgetTester tester, String role) async {
  tester.view.physicalSize = const Size(390, 844);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  SharedPreferences.setMockInitialValues({});
  final server = PretendServer(role);
  await tester.pumpWidget(GhirasApp(session: Session(Api(client: server.client), await SharedPreferences.getInstance())));
  await tester.enterText(find.byType(TextField).at(0), 'someone@example.com');
  await tester.enterText(find.byType(TextField).at(1), 'right-password');
  await tester.tap(find.text('دخول'));
  await tester.pumpAndSettle();
  return server;
}

/// Scrolls the screen's list down until the thing is on screen.
Future<void> scrollTo(WidgetTester tester, Finder finder) async {
  await tester.dragUntilVisible(finder, find.byType(PageList), const Offset(0, -200));
  await tester.pumpAndSettle();
}

Future<void> openTab(WidgetTester tester, String label) async {
  await tester.tap(find.descendant(of: find.byType(NavigationBar), matching: find.text(label)));
  await tester.pumpAndSettle();
}

void main() {
  // The app's own font, so that text takes the room it takes on a phone.
  setUpAll(() async {
    TestWidgetsFlutterBinding.ensureInitialized();
    final font = FontLoader('Tajawal');
    for (final weight in ['Regular', 'Medium', 'Bold']) {
      font.addFont(rootBundle.load('assets/fonts/Tajawal-$weight.ttf'));
    }
    await font.load();
  });

  testWidgets('a wrong password is refused in words, and nobody is signed in', (tester) async {
    SharedPreferences.setMockInitialValues({});
    final server = PretendServer('Teacher');
    final session = Session(Api(client: server.client), await SharedPreferences.getInstance());
    await tester.pumpWidget(GhirasApp(session: session));
    await tester.tap(find.text('دخول'));
    await tester.pump();
    expect(find.text('اكتب البريد الإلكتروني وكلمة المرور.'), findsOneWidget);

    await tester.enterText(find.byType(TextField).at(0), 'someone@example.com');
    await tester.enterText(find.byType(TextField).at(1), 'wrong');
    await tester.tap(find.text('دخول'));
    await tester.pumpAndSettle();
    expect(find.text('غير موجود.'), findsOneWidget);
    expect(session.signedIn, isFalse);
  });

  testWidgets('a teacher sees today, writes a task for a subject, enters marks and rates the week', (tester) async {
    final server = await signIn(tester, 'Teacher');

    // Today: both of today's lessons in order of period, the radio topic and the next meeting.
    expect(find.text('لك اليوم 2 حصص'), findsOneWidget);
    expect(tester.getTopLeft(find.text('الحصة 1')).dy, lessThan(tester.getTopLeft(find.text('الحصة 2')).dy));
    expect(find.text('الحصة 4'), findsNothing);
    await scrollTo(tester, find.text('خطة الشهر'));
    expect(find.text('النظافة'), findsOneWidget);
    expect(find.text('بانتظار التأكيد'), findsOneWidget);

    // A new task: the subject is the first thing asked for.
    await openTab(tester, 'المهام');
    expect(find.text('مشروع الأشكال'), findsOneWidget);
    await tester.tap(find.text('مهمة جديدة'));
    await tester.pumpAndSettle();
    expect(find.text('المادة والشعبة'), findsOneWidget);
    await tester.tap(find.text('أسبوعية').last);
    await tester.enterText(find.widgetWithText(TextField, 'عنوان المهمة'), 'تمارين صفحة 30');
    await tester.tap(find.text('إرسال المهمة للطلاب'));
    await tester.pumpAndSettle();
    expect(server.sent['POST /teacher/assignments'], containsPair('classSubjectId', 'link-1'));
    expect(server.sent['POST /teacher/assignments'], containsPair('kind', 1));
    expect(server.sent['POST /teacher/assignments'], containsPair('title', 'تمارين صفحة 30'));
    expect(server.sent['POST /teacher/assignments'], containsPair('dueOn', day(7)));

    // Marks: the saved mark is shown, a mark above the full mark is refused, a good one is sent.
    await openTab(tester, 'العلامات');
    expect(find.text('1 من 2'), findsOneWidget);
    await tester.tap(find.text('اختبار الشهر'));
    await tester.pumpAndSettle();
    expect(find.widgetWithText(TextField, '18'), findsOneWidget);
    await tester.enterText(find.byType(TextField).at(1), '25');
    await tester.tap(find.text('حفظ العلامات'));
    await tester.pump();
    expect(find.text('علامة كريم ناصر تكون بين 0 و20.'), findsOneWidget);
    expect(server.sent.containsKey('PUT /teacher/exams/exam-1/marks'), isFalse);
    await tester.enterText(find.byType(TextField).at(1), '15.5');
    await tester.tap(find.text('حفظ العلامات'));
    await tester.pumpAndSettle();
    expect(server.sent['PUT /teacher/exams/exam-1/marks'], [
      {'studentId': 'student-1', 'mark': 18},
      {'studentId': 'student-2', 'mark': 15.5},
    ]);

    // The week's evaluation: the saved one shows its word; tapping a star sends the rating.
    await openTab(tester, 'التقييم');
    expect(find.text('متميز'), findsOneWidget);
    expect(find.text('مجتهدة'), findsOneWidget);
    await tester.tap(find.bySemanticsLabel('5 من 5').last);
    await tester.pumpAndSettle();
    expect(server.sent['POST /teacher/evaluations'], {'studentId': 'student-2', 'classSubjectId': 'link-1', 'rating': 5, 'comment': ''});
    expect(find.text('ممتاز'), findsOneWidget);

    // More: the week's timetable, the radio, the meetings, the events.
    await openTab(tester, 'المزيد');
    await tester.tap(find.text('جدول الأسبوع'));
    await tester.pumpAndSettle();
    expect(find.text('الحصة 4'), findsOneWidget);
    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    await tester.tap(find.text('اجتماعاتي مع الإدارة'));
    await tester.pumpAndSettle();
    expect(find.text('بانتظار تأكيد الإدارة'), findsOneWidget);
    expect(find.text('طلب اجتماع'), findsOneWidget);
    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    await tester.tap(find.text('الأحداث والإعلانات'));
    await tester.pumpAndSettle();
    expect(find.text('اجتماع أولياء الأمور'), findsOneWidget);
  });

  testWidgets('the headmistress sees the school, each teacher\'s week, the radio and the meetings', (tester) async {
    final server = await signIn(tester, 'SchoolAdmin');
    expect(find.text('120'), findsOneWidget);
    expect(find.text('طلبات اجتماع تنتظرك'), findsOneWidget);

    await openTab(tester, 'المعلمون');
    expect(find.text('نشِط'), findsOneWidget);
    expect(find.text('علامات متأخرة'), findsOneWidget);
    await tester.tap(find.text('منى سالم'));
    await tester.pumpAndSettle();
    expect(find.text('تمارين صفحة 24'), findsOneWidget);
    expect(find.text('1 من 2'), findsOneWidget);
    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();

    await openTab(tester, 'الإذاعة');
    expect(find.text('النظافة'), findsOneWidget);
    expect(find.text('موضوع جديد'), findsOneWidget);

    await openTab(tester, 'الاجتماعات');
    expect(find.text('طلب من المعلم'), findsOneWidget);
    await tester.tap(find.text('تأكيد'));
    await tester.pumpAndSettle();
    expect(server.sent.keys, isNot(contains('DELETE /meetings/meeting-1')));

    await openTab(tester, 'الأحداث');
    expect(find.text('عطلة'), findsOneWidget);
    expect(find.text('الزي المدرسي'), findsOneWidget);
  });

  testWidgets('a parent reads the child\'s week in one word, then tasks, marks and events', (tester) async {
    await signIn(tester, 'Guardian');
    expect(find.text('كيف كان أسبوع ليان؟'), findsOneWidget);
    expect(find.text('متميز'), findsWidgets);
    await scrollTo(tester, find.text('تأخر صباحي'));
    expect(find.text('مجتهدة وتشارك في الحصة'), findsOneWidget);

    // Tasks: what is due today, then what is coming, then what has passed.
    await openTab(tester, 'المهام');
    expect(find.text('2 مهام مطلوبة'), findsOneWidget);
    final dueToday = tester.getTopLeft(find.text('تمارين صفحة 24')).dy;
    expect(dueToday, lessThan(tester.getTopLeft(find.text('مشروع الأشكال')).dy));
    await scrollTo(tester, find.text('انتهى موعدها'));

    await openTab(tester, 'العلامات');
    expect(find.text('المعدل 90%'), findsOneWidget);
    expect(find.text('18'), findsOneWidget);
    expect(find.text('لم تُرصد بعد'), findsOneWidget);

    await openTab(tester, 'الأحداث');
    expect(find.text('اجتماع أولياء الأمور'), findsOneWidget);

    // The other child: the same screens, for them.
    await openTab(tester, 'الأسبوع');
    await tester.tap(find.widgetWithText(ChoiceChip, 'كريم'));
    await tester.pumpAndSettle();
    expect(find.text('كيف كان أسبوع كريم؟'), findsOneWidget);
    expect(find.text('لم يُقيَّم بعد'), findsOneWidget);
  });
}
