import 'package:flutter/material.dart';

import 'shared.dart';
import 'shell.dart';
import 'ui.dart';

/// The parent's screens, all about one child at a time: how the week went,
/// the tasks, the marks, and what is coming at the school.
class ParentHome extends StatefulWidget {
  const ParentHome({super.key});

  @override
  State<ParentHome> createState() => _ParentHomeState();
}

class _ParentHomeState extends State<ParentHome> {
  String? _childId;

  @override
  Widget build(BuildContext context) => Loader<List<Json>>(
        load: () async => rowsOf(await context.api.get('/guardian/children')),
        builder: (context, children, _) {
          if (children.isEmpty) {
            return Scaffold(
              appBar: AppBar(title: const Text('مدرستي'), actions: const [AccountButton(), SizedBox(width: 8)]),
              body: const Center(child: EmptyView('لم يُربط حسابك بأبنائك بعد. راجع إدارة المدرسة.', art: 'garden')),
            );
          }
          final child = children.firstWhere((c) => c['id'] == _childId, orElse: () => children.first);
          final id = child['id'] as String;
          return Shell(
            // Choosing another child shows the same tab for them.
            top: children.length < 2 ? null : _ChildPicker(children: children, selected: id, onChanged: (next) => setState(() => _childId = next)),
            tabs: [
              TabSpec(label: 'الأسبوع', title: 'أسبوع ${firstName(child)}', icon: Icons.emoji_events_rounded, builder: (_) => _WeekTab(child, key: ValueKey('week-$id'))),
              TabSpec(label: 'المهام', title: 'مهام ${firstName(child)}', icon: Icons.assignment_rounded, builder: (_) => _TasksTab(id, key: ValueKey('tasks-$id'))),
              TabSpec(label: 'العلامات', title: 'علامات ${firstName(child)}', icon: Icons.grading_rounded, builder: (_) => _MarksTab(id, key: ValueKey('marks-$id'))),
              TabSpec(label: 'الأحداث', title: 'أحداث المدرسة', icon: Icons.celebration_rounded, builder: (_) => const EventsView()),
            ],
          );
        },
      );
}

String firstName(Json child) => (child['name'] as String).split(' ').first;

String classOf(Json child) {
  final classes = rowsOf(child['classes']);
  return classes.isEmpty ? '' : '${classes.first['grade']} - ${classes.first['name']}';
}

class _ChildPicker extends StatelessWidget {
  const _ChildPicker({required this.children, required this.selected, required this.onChanged});
  final List<Json> children;
  final String selected;
  final ValueChanged<String> onChanged;

  @override
  Widget build(BuildContext context) => SizedBox(
        height: 52,
        child: ListView(
          scrollDirection: Axis.horizontal,
          padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 6),
          children: [
            for (final child in children)
              Padding(
                padding: const EdgeInsetsDirectional.only(end: 8),
                child: ChoiceChip(
                  avatar: const Icon(Icons.face_rounded, size: 18),
                  label: Text(firstName(child)),
                  selected: child['id'] == selected,
                  onSelected: (_) => onChanged(child['id'] as String),
                ),
              ),
          ],
        ),
      );
}

Future<Json> _loadWeek(BuildContext context, String childId) async => await context.api.get('/guardian/children/$childId/week') as Json;

/// "How was my child this week?" answered in one word, then the details.
class _WeekTab extends StatelessWidget {
  const _WeekTab(this.child, {super.key});
  final Json child;

  @override
  Widget build(BuildContext context) => Loader<Json>(
        load: () => _loadWeek(context, child['id'] as String),
        builder: (context, week, _) {
          final rating = week['rating'] as num?;
          final evaluations = rowsOf(week['evaluations']);
          final complaints = rowsOf(week['complaints']);
          final tasks = rowsOf(week['tasks']);
          return PageList(
            children: [
              Container(
                margin: const EdgeInsets.only(bottom: 16),
                clipBehavior: Clip.antiAlias,
                decoration: BoxDecoration(
                  borderRadius: BorderRadius.circular(24),
                  gradient: LinearGradient(
                    begin: Alignment.topRight,
                    end: Alignment.bottomLeft,
                    colors: [ratingColor(rating), Color.lerp(ratingColor(rating), Colors.black, .3)!],
                  ),
                ),
                child: Column(
                  children: [
                    Padding(
                      padding: const EdgeInsets.fromLTRB(20, 20, 20, 0),
                      child: Column(
                        children: [
                          Text('كيف كان أسبوع ${firstName(child)}؟', style: TextStyle(color: Colors.white.withValues(alpha: .9), fontSize: 15)),
                          const SizedBox(height: 6),
                          Text(
                            week['word'] as String,
                            textAlign: TextAlign.center,
                            style: const TextStyle(color: Colors.white, fontSize: 44, fontWeight: FontWeight.w700, height: 1.25),
                          ),
                          if (rating != null) Stars(rating, size: 28),
                          const SizedBox(height: 6),
                          Text(
                            [classOf(child), 'من ${shortDay(week['weekStart'] as String)} إلى ${shortDay(week['weekEnd'] as String)}'].where((s) => s.isNotEmpty).join(' · '),
                            textAlign: TextAlign.center,
                            style: TextStyle(color: Colors.white.withValues(alpha: .85), fontSize: 13),
                          ),
                        ],
                      ),
                    ),
                    const Art('garden', height: 96),
                  ],
                ),
              ),
              Row(
                children: [
                  Expanded(child: _Fact(Icons.assignment_rounded, '${tasks.length}', 'مهام هذا الأسبوع', brand)),
                  const SizedBox(width: 8),
                  Expanded(child: _Fact(Icons.rate_review_rounded, '${evaluations.length}', 'تقييمات المعلمين', sky)),
                ],
              ),
              const SectionTitle('ماذا قال المعلمون'),
              if (evaluations.isEmpty) const EmptyView('لم يكتب المعلمون تقييم هذا الأسبوع بعد.', icon: Icons.rate_review_rounded),
              for (final evaluation in evaluations)
                InfoCard(
                  icon: Icons.menu_book_rounded,
                  color: ratingColor(evaluation['rating'] as num?),
                  title: (evaluation['subject'] as String?) ?? 'تقييم عام',
                  subtitle: showDay(evaluation['day'] as String),
                  body: evaluation['comment'] as String?,
                  trailing: evaluation['rating'] == null
                      ? null
                      : Pill(ratingWord(evaluation['rating'] as num), color: ratingColor(evaluation['rating'] as num)),
                  footer: evaluation['rating'] == null ? null : Stars(evaluation['rating'] as num, size: 20),
                ),
              if (complaints.isNotEmpty) ...[
                const SectionTitle('ملاحظات على السلوك'),
                for (final complaint in complaints)
                  InfoCard(
                    icon: Icons.report_rounded,
                    color: coral,
                    title: complaint['title'] as String,
                    subtitle: showDay(complaint['day'] as String),
                    trailing: complaint['resolved'] == true ? const Pill('عولجت') : const Pill('قيد المتابعة', color: coral),
                  ),
              ],
            ],
          );
        },
      );
}

class _Fact extends StatelessWidget {
  const _Fact(this.icon, this.value, this.label, this.color);
  final IconData icon;
  final String value;
  final String label;
  final Color color;

  @override
  Widget build(BuildContext context) => Card(
        child: Padding(
          padding: const EdgeInsets.all(12),
          child: Row(
            children: [
              IconBadge(icon, color: color, size: 40),
              const SizedBox(width: 10),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(value, style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w700, height: 1.1)),
                    Text(label, style: TextStyle(color: Colors.blueGrey.shade600, fontSize: 12.5)),
                  ],
                ),
              ),
            ],
          ),
        ),
      );
}

/// The week's tasks: what is due today first, then what is coming, then what has passed.
class _TasksTab extends StatelessWidget {
  const _TasksTab(this.childId, {super.key});
  final String childId;

  @override
  Widget build(BuildContext context) => Loader<Json>(
        load: () => _loadWeek(context, childId),
        builder: (context, week, _) {
          final now = isoDay(today());
          final tasks = rowsOf(week['tasks']);
          int byDue(Json a, Json b) => (a['dueOn'] as String).compareTo(b['dueOn'] as String);
          final open = tasks.where((t) => (t['dueOn'] as String).compareTo(now) >= 0).toList()..sort(byDue);
          final passed = tasks.where((t) => (t['dueOn'] as String).compareTo(now) < 0).toList()..sort((a, b) => byDue(b, a));
          return PageList(
            children: [
              HeroCard(
                title: open.isEmpty ? 'لا مهام مطلوبة الآن' : '${open.length} ${open.length == 1 ? 'مهمة مطلوبة' : 'مهام مطلوبة'}',
                subtitle: 'مهام الأسبوع من ${shortDay(week['weekStart'] as String)} إلى ${shortDay(week['weekEnd'] as String)}',
                art: 'classroom',
              ),
              if (tasks.isEmpty) const EmptyView('لا مهام هذا الأسبوع.', icon: Icons.assignment_turned_in_rounded),
              for (final task in [...open, ...passed])
                Builder(builder: (context) {
                  final due = task['dueOn'] as String;
                  final (label, color) = due == now
                      ? ('تُسلَّم اليوم', coral)
                      : due.compareTo(now) > 0
                          ? ('قادمة', brand)
                          : ('انتهى موعدها', Colors.blueGrey);
                  return InfoCard(
                    icon: task['kind'] == 1 ? Icons.date_range_rounded : Icons.today_rounded,
                    color: color,
                    title: task['title'] as String,
                    subtitle: [task['subject'] as String, if (task['teacher'] != null) task['teacher'] as String].join(' · '),
                    body: task['details'] as String?,
                    // The day moves to its own line on a narrow phone.
                    footer: Wrap(
                      spacing: 8,
                      runSpacing: 6,
                      crossAxisAlignment: WrapCrossAlignment.center,
                      children: [
                        Pill(label, color: color),
                        Pill(task['kind'] == 1 ? 'أسبوعية' : 'يومية', color: Colors.blueGrey),
                        Text('التسليم ${showDay(due)}', style: const TextStyle(fontSize: 13)),
                      ],
                    ),
                  );
                }),
            ],
          );
        },
      );
}

/// The child's exams and the mark in each, with the average on top.
class _MarksTab extends StatelessWidget {
  const _MarksTab(this.childId, {super.key});
  final String childId;

  /// A mark as a 1 to 5 rating, to colour and word it like the week.
  static num _asRating(num percent) => percent >= 90
      ? 5
      : percent >= 80
          ? 4
          : percent >= 65
              ? 3
              : percent >= 50
                  ? 2
                  : 1;

  @override
  Widget build(BuildContext context) => Loader<Json>(
        load: () async => await context.api.get('/guardian/children/$childId/marks') as Json,
        builder: (context, report, _) {
          final average = report['average'] as num?;
          final exams = rowsOf(report['exams']);
          return PageList(
            children: [
              HeroCard(
                title: average == null ? 'لا علامات بعد' : 'المعدل ${showNumber(average)}%',
                subtitle: average == null ? 'تظهر العلامات هنا حين يرصدها المعلمون' : 'في ${exams.where((e) => e['mark'] != null).length} امتحانات',
                color: average == null ? Colors.blueGrey : ratingColor(_asRating(average)),
                art: 'garden',
              ),
              if (exams.isEmpty) const EmptyView('لا امتحانات هذا العام بعد.', icon: Icons.grading_rounded),
              for (final exam in exams)
                Builder(builder: (context) {
                  final mark = exam['mark'] as num?;
                  final max = exam['maxMark'] as num;
                  final color = mark == null ? Colors.blueGrey : ratingColor(_asRating(mark / max * 100));
                  return InfoCard(
                    icon: Icons.grading_rounded,
                    color: color,
                    title: exam['title'] as String,
                    subtitle: '${exam['subject']} · ${showDay(exam['heldOn'] as String)}',
                    body: exam['note'] as String?,
                    trailing: mark == null
                        ? const Pill('لم تُرصد بعد', color: Colors.blueGrey)
                        : Column(
                            children: [
                              Text(showNumber(mark), style: TextStyle(fontSize: 26, fontWeight: FontWeight.w700, color: color, height: 1.1)),
                              Text('من ${showNumber(max)}', style: TextStyle(color: Colors.blueGrey.shade600, fontSize: 12.5)),
                            ],
                          ),
                  );
                }),
            ],
          );
        },
      );
}
