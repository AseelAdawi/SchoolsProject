import 'package:flutter/material.dart';

import 'shared.dart';
import 'shell.dart';
import 'teacher.dart';
import 'ui.dart';

/// The headmistress's screens: the school at a glance, how each teacher's work
/// is going, the school radio and the meetings.
class AdminHome extends StatelessWidget {
  const AdminHome({super.key});

  @override
  Widget build(BuildContext context) => Shell(
        tabs: [
          TabSpec(label: 'الرئيسية', title: 'مدرستي', icon: Icons.home_rounded, builder: (_) => const _SummaryTab()),
          TabSpec(label: 'المعلمون', title: 'سير عمل المعلمين', icon: Icons.co_present_rounded, builder: (_) => const _TeachersTab()),
          TabSpec(label: 'الإذاعة', title: 'الإذاعة المدرسية', icon: Icons.mic_rounded, builder: (_) => const RadioView(canEdit: true)),
          TabSpec(label: 'الاجتماعات', title: 'الاجتماعات', icon: Icons.groups_rounded, builder: (_) => const MeetingsView(isAdmin: true)),
          TabSpec(label: 'الأحداث', title: 'الأحداث والإعلانات', icon: Icons.celebration_rounded, builder: (_) => const EventsView()),
        ],
      );
}

class _SummaryTab extends StatelessWidget {
  const _SummaryTab();

  @override
  Widget build(BuildContext context) => Loader<Json>(
        load: () async => await context.api.get('/admin/summary') as Json,
        builder: (context, summary, _) => PageList(
          children: [
            HeroCard(title: 'أهلاً ${context.session.name}', subtitle: showDay(isoDay(today())), art: 'garden'),
            TileGrid(
              children: [
                Tile(icon: Icons.school_rounded, label: 'الطلاب', value: '${summary['students']}'),
                Tile(icon: Icons.co_present_rounded, label: 'المعلمون', value: '${summary['teachers']}', color: sky),
                Tile(icon: Icons.meeting_room_rounded, label: 'الشعب', value: '${summary['classes']}', color: plum),
                Tile(icon: Icons.assignment_rounded, label: 'مهام هذا الأسبوع', value: '${summary['tasksThisWeek']}', color: leaf),
                Tile(icon: Icons.report_rounded, label: 'شكاوى مفتوحة', value: '${summary['openComplaints']}', color: coral),
                Tile(icon: Icons.groups_rounded, label: 'طلبات اجتماع تنتظرك', value: '${summary['meetingsToConfirm']}', color: amber),
              ],
            ),
            const SizedBox(height: 8),
            Text(
              'الصفوف والمواد والرواتب والمستلزمات والتقارير تُدار من لوحة الويب.',
              textAlign: TextAlign.center,
              style: TextStyle(color: Colors.blueGrey.shade500, fontSize: 13),
            ),
          ],
        ),
      );
}

/// One word for a teacher's week, from what they did in it.
(String, Color) teacherWeek(Json teacher) {
  if ((teacher['subjects'] as int) == 0) return ('بلا مواد', Colors.blueGrey);
  if ((teacher['examsWaitingMarks'] as int) > 0) return ('علامات متأخرة', coral);
  if ((teacher['tasksThisWeek'] as int) + (teacher['evaluationsThisWeek'] as int) > 0) return ('نشِط', brand);
  return ('لا نشاط هذا الأسبوع', amber);
}

class _TeachersTab extends StatelessWidget {
  const _TeachersTab();

  @override
  Widget build(BuildContext context) => Loader<List<Json>>(
        load: () async => rowsOf(await context.api.get('/admin/teachers')),
        builder: (context, teachers, _) => PageList(
          children: [
            if (teachers.isEmpty) const EmptyView('لا معلمون بعد. أضفهم من لوحة الويب.', art: 'classroom'),
            for (final teacher in teachers)
              Builder(builder: (context) {
                final (word, color) = teacherWeek(teacher);
                return InfoCard(
                  icon: Icons.person_rounded,
                  color: color,
                  title: teacher['name'] as String,
                  subtitle: [
                    if (teacher['specialty'] != null) teacher['specialty'] as String,
                    '${teacher['periods']} حصة في الأسبوع',
                    if (teacher['hasAccount'] != true) 'بلا حساب في التطبيق',
                  ].join(' · '),
                  trailing: const Icon(Icons.chevron_left_rounded),
                  footer: Wrap(
                    spacing: 14,
                    runSpacing: 6,
                    crossAxisAlignment: WrapCrossAlignment.center,
                    children: [
                      Pill(word, color: color),
                      _Count(Icons.assignment_rounded, '${teacher['tasksThisWeek']}', 'مهام الأسبوع'),
                      _Count(Icons.star_rounded, '${teacher['evaluationsThisWeek']}', 'تقييمات'),
                      _Count(Icons.grading_rounded, '${teacher['exams']}', 'امتحانات'),
                    ],
                  ),
                  onTap: () => SubPage.open(context, teacher['name'] as String, TeacherDetail(teacher['id'] as String)),
                );
              }),
          ],
        ),
      );
}

class _Count extends StatelessWidget {
  const _Count(this.icon, this.value, this.label);
  final IconData icon;
  final String value;
  final String label;

  @override
  Widget build(BuildContext context) => Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(icon, size: 17, color: Colors.blueGrey.shade400),
          const SizedBox(width: 4),
          Text(value, style: const TextStyle(fontWeight: FontWeight.w700)),
          const SizedBox(width: 4),
          Text(label, style: TextStyle(color: Colors.blueGrey.shade600, fontSize: 13)),
        ],
      );
}

/// One teacher's work: what they teach, their latest tasks and exams, their timetable.
class TeacherDetail extends StatelessWidget {
  const TeacherDetail(this.teacherId, {super.key});
  final String teacherId;

  @override
  Widget build(BuildContext context) => Loader<Json>(
        load: () async => await context.api.get('/admin/teachers/$teacherId') as Json,
        builder: (context, teacher, _) {
          final subjects = rowsOf(teacher['subjects']);
          final tasks = rowsOf(teacher['assignments']);
          final exams = rowsOf(teacher['exams']);
          final lessons = rowsOf(teacher['timetable']);
          return PageList(
            children: [
              HeroCard(
                title: teacher['name'] as String,
                subtitle: teacher['specialty'] as String?,
                color: sky,
                child: Wrap(
                  spacing: 8,
                  runSpacing: 6,
                  children: [
                    for (final subject in subjects)
                      Container(
                        padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                        decoration: BoxDecoration(color: Colors.white.withValues(alpha: .2), borderRadius: BorderRadius.circular(999)),
                        child: Text(subjectLabel(subject), style: const TextStyle(color: Colors.white, fontSize: 13)),
                      ),
                  ],
                ),
              ),
              const SectionTitle('آخر المهام'),
              if (tasks.isEmpty) const EmptyView('لم يكتب مهام بعد.', icon: Icons.assignment_rounded),
              for (final task in tasks)
                InfoCard(
                  icon: task['kind'] == 1 ? Icons.date_range_rounded : Icons.today_rounded,
                  title: task['title'] as String,
                  subtitle: '${task['subject']} · ${task['class']} · ${shortDay(task['assignedOn'] as String)}',
                  trailing: Pill(task['kind'] == 1 ? 'أسبوعية' : 'يومية'),
                ),
              const SectionTitle('الامتحانات'),
              if (exams.isEmpty) const EmptyView('لا امتحانات بعد.', icon: Icons.grading_rounded),
              for (final exam in exams)
                InfoCard(
                  icon: Icons.grading_rounded,
                  color: exam['marked'] == 0 ? amber : brand,
                  title: exam['title'] as String,
                  subtitle: '${exam['subject']} · ${exam['class']} · ${shortDay(exam['heldOn'] as String)}',
                  trailing: Pill('${exam['marked']} من ${exam['students']}', color: exam['marked'] == 0 ? amber : brand),
                ),
              const SectionTitle('جدول الحصص'),
              if (lessons.isEmpty) const EmptyView('لا حصص في الجدول بعد.', icon: Icons.calendar_month_rounded),
              for (final day in const [6, 0, 1, 2, 3, 4, 5])
                if (lessons.any((l) => l['day'] == day)) ...[
                  Padding(
                    padding: const EdgeInsets.fromLTRB(4, 6, 4, 6),
                    child: Text(weekdayName(day), style: TextStyle(color: Colors.blueGrey.shade700, fontWeight: FontWeight.w700)),
                  ),
                  for (final lesson in lessons.where((l) => l['day'] == day).toList()..sort((a, b) => (a['period'] as int).compareTo(b['period'] as int)))
                    LessonCard(lesson),
                ],
            ],
          );
        },
      );
}
