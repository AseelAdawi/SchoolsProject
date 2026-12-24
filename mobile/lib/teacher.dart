import 'package:flutter/material.dart';

import 'shared.dart';
import 'shell.dart';
import 'timetable.dart';
import 'ui.dart';

/// The teacher's screens: today, tasks, marks, the week's evaluation, and more.
class TeacherHome extends StatelessWidget {
  const TeacherHome({super.key});

  @override
  Widget build(BuildContext context) => Shell(
    tabs: [
      TabSpec(
        label: 'الرئيسية',
        title: 'بوابة المعلم',
        icon: Icons.home_rounded,
        builder: (_) => const _TodayTab(),
      ),
      TabSpec(
        label: 'المهام',
        title: 'واجبات الطلاب',
        icon: Icons.assignment_rounded,
        builder: (_) => const _TasksTab(),
      ),
      TabSpec(
        label: 'العلامات',
        title: 'الامتحانات والعلامات',
        icon: Icons.grading_rounded,
        builder: (_) => const _ExamsTab(),
      ),
      TabSpec(
        label: 'التقييم',
        title: 'الطلاب والتقييم',
        icon: Icons.groups_rounded,
        builder: (_) => const _EvaluateTab(),
      ),
      TabSpec(
        label: 'المزيد',
        title: 'المزيد',
        icon: Icons.apps_rounded,
        builder: (_) => const _MoreTab(),
      ),
    ],
  );
}

/// "Maths · Grade 1 - A" for a subject the teacher teaches to a class.
String subjectLabel(Json subject) =>
    '${subject['subject']} · ${subject['class']}';

class _TodayTab extends StatelessWidget {
  const _TodayTab();

  @override
  Widget build(BuildContext context) => Loader<List<dynamic>>(
    load: () => Future.wait([
      context.api.get('/teacher/timetable'),
      context.api.get('/radio'),
      context.api.get('/meetings'),
    ]),
    builder: (context, data, _) {
      final now = today();
      final nowIso = isoDay(now);
      final lessons = rowsOf(data[0]);
      final mine = lessons.where((l) => l['day'] == weekdayOf(now)).toList()
        ..sort((a, b) => (a['period'] as int).compareTo(b['period'] as int));
      // Today's own topic comes before the topic of the whole week.
      final topics =
          rowsOf(data[1]).where((t) {
            final first = parseDay(t['day'] as String);
            return t['wholeWeek'] == true
                ? !now.isBefore(first) && now.difference(first).inDays <= 6
                : t['day'] == nowIso;
          }).toList()..sort(
            (a, b) => (a['wholeWeek'] == true ? 1 : 0).compareTo(
              b['wholeWeek'] == true ? 1 : 0,
            ),
          );
      final meetings =
          rowsOf(data[2])
              .where((m) => (m['day'] as String).compareTo(nowIso) >= 0)
              .toList()
            ..sort(
              (a, b) => (a['day'] as String).compareTo(b['day'] as String),
            );
      return PageList(
        children: [
          HeroCard(
            title: 'أهلاً ${context.session.name}',
            subtitle: showDay(nowIso),
            art: 'classroom',
            child: Text(
              mine.isEmpty
                  ? 'لا حصص لك اليوم'
                  : 'لك اليوم ${mine.length} ${mine.length == 1 ? 'حصة' : 'حصص'}',
              style: const TextStyle(
                color: Colors.white,
                fontSize: 17,
                fontWeight: FontWeight.w700,
              ),
            ),
          ),
          SectionTitle(
            'حصص اليوم',
            trailing: TextButton(
              onPressed: () =>
                  SubPage.open(context, 'جدول الأسبوع', WeekTimetable(lessons)),
              child: const Text('جدول الأسبوع'),
            ),
          ),
          if (mine.isEmpty)
            const EmptyView('يوم بلا حصص.', icon: Icons.free_breakfast_rounded),
          for (final lesson in mine) LessonCard(lesson),
          if (topics.isNotEmpty) ...[
            const SectionTitle('الإذاعة المدرسية'),
            for (final topic in topics)
              InfoCard(
                icon: Icons.mic_rounded,
                color: plum,
                title: topic['title'] as String,
                subtitle: topic['wholeWeek'] == true
                    ? 'موضوع هذا الأسبوع'
                    : 'موضوع اليوم',
                body: topic['details'] as String?,
              ),
          ],
          if (meetings.isNotEmpty) ...[
            const SectionTitle('اجتماعك القادم'),
            InfoCard(
              icon: Icons.groups_rounded,
              color: sky,
              title: meetings.first['topic'] as String,
              subtitle: [
                showDay(meetings.first['day'] as String),
                if (showTime(meetings.first['at'] as String?) != null)
                  'الساعة ${showTime(meetings.first['at'] as String?)}',
              ].join(' · '),
              trailing: meetings.first['confirmed'] == true
                  ? const Pill('مؤكد')
                  : const Pill('بانتظار التأكيد', color: amber),
            ),
          ],
        ],
      );
    },
  );
}

class LessonCard extends StatelessWidget {
  const LessonCard(this.lesson, {super.key});
  final Json lesson;

  @override
  Widget build(BuildContext context) => Card(
    child: Padding(
      padding: const EdgeInsets.all(14),
      child: Row(
        children: [
          Container(
            width: 46,
            height: 46,
            alignment: Alignment.center,
            decoration: BoxDecoration(
              color: subjectColor(lesson),
              borderRadius: BorderRadius.circular(15),
            ),
            child: Text(
              '${lesson['period']}',
              style: const TextStyle(
                color: Colors.white,
                fontSize: 20,
                fontWeight: FontWeight.w700,
              ),
            ),
          ),
          const SizedBox(width: 12),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  lesson['subject'] as String,
                  style: const TextStyle(
                    fontSize: 16,
                    fontWeight: FontWeight.w700,
                  ),
                ),
                Text(
                  lesson['class'] as String,
                  style: TextStyle(
                    color: Colors.blueGrey.shade600,
                    fontSize: 13.5,
                  ),
                ),
              ],
            ),
          ),
          Text(
            'الحصة ${lesson['period']}',
            style: TextStyle(color: Colors.blueGrey.shade500, fontSize: 13),
          ),
        ],
      ),
    ),
  );
}

/// A teacher's lessons through the week, as a table of days and periods.
class WeekTimetable extends StatelessWidget {
  const WeekTimetable(this.lessons, {super.key});
  final List<Json> lessons;

  @override
  Widget build(BuildContext context) =>
      PageList(children: [TimetableGrid(lessons)]);
}

class _TasksTab extends StatelessWidget {
  const _TasksTab();

  @override
  Widget build(BuildContext context) => Loader<List<dynamic>>(
    load: () => Future.wait([
      context.api.get('/teacher/assignments'),
      context.api.get('/teacher/subjects'),
    ]),
    builder: (context, data, reload) {
      final tasks = rowsOf(data[0]);
      final subjects = rowsOf(data[1]);
      final now = isoDay(today());
      return Scaffold(
        backgroundColor: Colors.transparent,
        floatingActionButton: subjects.isEmpty
            ? null
            : FloatingActionButton.extended(
                icon: const Icon(Icons.add_rounded),
                label: const Text('مهمة جديدة'),
                onPressed: () async {
                  if (await showFormSheet(
                    context,
                    title: 'مهمة جديدة',
                    builder: (_) => _TaskForm(subjects),
                  )) {
                    reload();
                  }
                },
              ),
        body: PageList(
          children: [
            if (subjects.isEmpty)
              const EmptyView(
                'لم تُسنَد إليك مواد بعد. الإدارة توزّع المواد على المعلمين من لوحة الويب.',
                art: 'classroom',
              )
            else if (tasks.isEmpty)
              const EmptyView(
                'لا مهام بعد. اكتب أول مهمة لطلابك من الزر في الأسفل.',
                art: 'classroom',
              ),
            for (final task in tasks)
              InfoCard(
                icon: task['kind'] == 1
                    ? Icons.date_range_rounded
                    : Icons.today_rounded,
                color: task['kind'] == 1 ? sky : brand,
                title: task['title'] as String,
                subtitle: '${task['subject']} · ${task['class']}',
                body: task['details'] as String?,
                footer: Row(
                  children: [
                    Pill(
                      task['kind'] == 1 ? 'أسبوعية' : 'يومية',
                      color: task['kind'] == 1 ? sky : brand,
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Text(
                        'التسليم ${showDay(task['dueOn'] as String)}',
                        style: TextStyle(
                          fontSize: 13,
                          color: (task['dueOn'] as String).compareTo(now) < 0
                              ? Colors.blueGrey
                              : brandDark,
                        ),
                      ),
                    ),
                    IconButton(
                      tooltip: 'حذف',
                      visualDensity: VisualDensity.compact,
                      icon: const Icon(Icons.delete_outline_rounded),
                      onPressed: () async {
                        if (!await confirm(context, 'حذف هذه المهمة؟') ||
                            !context.mounted) {
                          return;
                        }
                        try {
                          await context.api.delete(
                            '/teacher/assignments/${task['id']}',
                          );
                          reload();
                        } catch (e) {
                          if (context.mounted) showMessage(context, e);
                        }
                      },
                    ),
                  ],
                ),
              ),
          ],
        ),
      );
    },
  );
}

/// The subject comes first: a task is always for one subject in one class.
class SubjectField extends StatelessWidget {
  const SubjectField({
    super.key,
    required this.subjects,
    required this.value,
    required this.onChanged,
  });
  final List<Json> subjects;
  final String? value;
  final ValueChanged<String?> onChanged;

  @override
  Widget build(BuildContext context) => DropdownButtonFormField<String>(
    initialValue: value,
    isExpanded: true,
    decoration: const InputDecoration(
      labelText: 'المادة والشعبة',
      prefixIcon: Icon(Icons.menu_book_rounded),
    ),
    items: [
      for (final subject in subjects)
        DropdownMenuItem(
          value: subject['id'] as String,
          child: Text(subjectLabel(subject), overflow: TextOverflow.ellipsis),
        ),
    ],
    onChanged: onChanged,
  );
}

class _TaskForm extends StatefulWidget {
  const _TaskForm(this.subjects);
  final List<Json> subjects;

  @override
  State<_TaskForm> createState() => _TaskFormState();
}

class _TaskFormState extends State<_TaskForm> {
  final _title = TextEditingController();
  final _details = TextEditingController();
  late String? _subjectId = widget.subjects.length == 1
      ? widget.subjects.first['id'] as String
      : null;
  int _kind = 0;
  DateTime _due = today().add(const Duration(days: 1));

  @override
  void dispose() {
    _title.dispose();
    _details.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      SubjectField(
        subjects: widget.subjects,
        value: _subjectId,
        onChanged: (id) => _subjectId = id,
      ),
      const SizedBox(height: 12),
      SegmentedButton<int>(
        segments: const [
          ButtonSegment(
            value: 0,
            label: Text('يومية'),
            icon: Icon(Icons.today_rounded),
          ),
          ButtonSegment(
            value: 1,
            label: Text('أسبوعية'),
            icon: Icon(Icons.date_range_rounded),
          ),
        ],
        selected: {_kind},
        onSelectionChanged: (selection) => setState(() {
          _kind = selection.first;
          // A weekly task is usually due in a week, a daily one tomorrow.
          _due = today().add(Duration(days: _kind == 1 ? 7 : 1));
        }),
      ),
      const SizedBox(height: 12),
      TextField(
        controller: _title,
        decoration: const InputDecoration(
          labelText: 'عنوان المهمة',
          prefixIcon: Icon(Icons.edit_rounded),
        ),
      ),
      const SizedBox(height: 12),
      TextField(
        controller: _details,
        maxLines: 3,
        decoration: const InputDecoration(labelText: 'التفاصيل (اختياري)'),
      ),
      const SizedBox(height: 12),
      DayField(
        label: 'موعد التسليم',
        day: _due,
        onChanged: (day) => setState(() => _due = day),
      ),
      const SizedBox(height: 16),
      SaveButton(
        label: 'إرسال المهمة للطلاب',
        onSave: () async {
          if (_subjectId == null) throw 'اختر المادة أولاً.';
          await context.api.post('/teacher/assignments', {
            'classSubjectId': _subjectId,
            'kind': _kind,
            'title': _title.text,
            'details': _details.text,
            'dueOn': isoDay(_due),
          });
        },
      ),
    ],
  );
}

class _ExamsTab extends StatelessWidget {
  const _ExamsTab();

  @override
  Widget build(BuildContext context) => Loader<List<dynamic>>(
    load: () => Future.wait([
      context.api.get('/teacher/exams'),
      context.api.get('/teacher/subjects'),
    ]),
    builder: (context, data, reload) {
      final exams = rowsOf(data[0]);
      final subjects = rowsOf(data[1]);
      return Scaffold(
        backgroundColor: Colors.transparent,
        floatingActionButton: subjects.isEmpty
            ? null
            : FloatingActionButton.extended(
                icon: const Icon(Icons.add_rounded),
                label: const Text('امتحان جديد'),
                onPressed: () async {
                  if (await showFormSheet(
                    context,
                    title: 'امتحان جديد',
                    builder: (_) => _ExamForm(subjects),
                  )) {
                    reload();
                  }
                },
              ),
        body: PageList(
          children: [
            if (subjects.isEmpty)
              const EmptyView('لم تُسنَد إليك مواد بعد.', art: 'classroom')
            else if (exams.isEmpty)
              const EmptyView(
                'لا امتحانات بعد. أضف امتحاناً ثم أدخل علامات طلابك.',
                art: 'classroom',
              ),
            for (final exam in exams)
              InfoCard(
                icon: Icons.grading_rounded,
                color: exam['marked'] == 0 ? amber : brand,
                title: exam['title'] as String,
                subtitle:
                    '${exam['subject']} · ${exam['class']} · ${showDay(exam['heldOn'] as String)}',
                footer: Row(
                  children: [
                    Expanded(
                      child: ClipRRect(
                        borderRadius: BorderRadius.circular(6),
                        child: LinearProgressIndicator(
                          minHeight: 8,
                          value: exam['students'] == 0
                              ? 0
                              : (exam['marked'] as int) /
                                    (exam['students'] as int),
                          backgroundColor: Colors.blueGrey.shade50,
                        ),
                      ),
                    ),
                    const SizedBox(width: 10),
                    Text(
                      '${exam['marked']} من ${exam['students']}',
                      style: const TextStyle(
                        fontSize: 13,
                        fontWeight: FontWeight.w700,
                      ),
                    ),
                  ],
                ),
                trailing: const Icon(Icons.chevron_left_rounded),
                onTap: () async {
                  await Navigator.push(
                    context,
                    MaterialPageRoute(
                      builder: (_) => MarksPage(examId: exam['id'] as String),
                    ),
                  );
                  reload();
                },
              ),
          ],
        ),
      );
    },
  );
}

class _ExamForm extends StatefulWidget {
  const _ExamForm(this.subjects);
  final List<Json> subjects;

  @override
  State<_ExamForm> createState() => _ExamFormState();
}

class _ExamFormState extends State<_ExamForm> {
  final _title = TextEditingController();
  final _max = TextEditingController(text: '100');
  late String? _subjectId = widget.subjects.length == 1
      ? widget.subjects.first['id'] as String
      : null;
  DateTime _day = today();

  @override
  void dispose() {
    _title.dispose();
    _max.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      SubjectField(
        subjects: widget.subjects,
        value: _subjectId,
        onChanged: (id) => _subjectId = id,
      ),
      const SizedBox(height: 12),
      TextField(
        controller: _title,
        decoration: const InputDecoration(
          labelText: 'اسم الامتحان',
          hintText: 'اختبار الشهر الأول',
          prefixIcon: Icon(Icons.edit_rounded),
        ),
      ),
      const SizedBox(height: 12),
      DayField(
        label: 'تاريخ الامتحان',
        day: _day,
        pastAllowed: true,
        onChanged: (day) => setState(() => _day = day),
      ),
      const SizedBox(height: 12),
      TextField(
        controller: _max,
        keyboardType: const TextInputType.numberWithOptions(decimal: true),
        textDirection: TextDirection.ltr,
        decoration: const InputDecoration(
          labelText: 'العلامة الكاملة',
          prefixIcon: Icon(Icons.flag_rounded),
        ),
      ),
      const SizedBox(height: 16),
      SaveButton(
        label: 'إضافة الامتحان',
        onSave: () async {
          if (_subjectId == null) throw 'اختر المادة أولاً.';
          await context.api.post('/teacher/exams', {
            'classSubjectId': _subjectId,
            'title': _title.text,
            'heldOn': isoDay(_day),
            'maxMark': num.tryParse(_max.text.trim()),
          });
        },
      ),
    ],
  );
}

/// The students of an exam's class, each with a box for the mark.
class MarksPage extends StatelessWidget {
  const MarksPage({super.key, required this.examId});
  final String examId;

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: const Text('إدخال العلامات'),
      actions: [
        IconButton(
          tooltip: 'حذف الامتحان',
          icon: const Icon(Icons.delete_outline_rounded),
          onPressed: () async {
            if (!await confirm(context, 'حذف الامتحان مع علاماته؟') ||
                !context.mounted) {
              return;
            }
            try {
              await context.api.delete('/teacher/exams/$examId');
              if (context.mounted) Navigator.pop(context);
            } catch (e) {
              if (context.mounted) showMessage(context, e);
            }
          },
        ),
      ],
    ),
    body: Loader<Json>(
      load: () async => await context.api.get('/teacher/exams/$examId') as Json,
      builder: (context, exam, _) => _MarksForm(exam),
    ),
  );
}

class _MarksForm extends StatefulWidget {
  const _MarksForm(this.exam);
  final Json exam;

  @override
  State<_MarksForm> createState() => _MarksFormState();
}

class _MarksFormState extends State<_MarksForm> {
  late final List<Json> _students = rowsOf(widget.exam['students']);
  late final Map<String, TextEditingController> _marks = {
    for (final student in _students)
      student['id'] as String: TextEditingController(
        text: student['mark'] == null ? '' : showNumber(student['mark'] as num),
      ),
  };
  late final Map<String, TextEditingController> _notes = {
    for (final student in _students)
      student['id'] as String: TextEditingController(
        text: (student['note'] as String?) ?? '',
      ),
  };
  bool _saving = false;

  @override
  void dispose() {
    for (final controller in _marks.values) {
      controller.dispose();
    }
    for (final controller in _notes.values) {
      controller.dispose();
    }
    super.dispose();
  }

  Future<void> _save() async {
    final max = widget.exam['maxMark'] as num;
    final lines = <Json>[];
    for (final student in _students) {
      final text = _marks[student['id']]!.text.trim().replaceAll(',', '.');
      final mark = text.isEmpty ? null : num.tryParse(text);
      if (text.isNotEmpty && (mark == null || mark < 0 || mark > max)) {
        showMessage(
          context,
          'علامة ${student['name']} تكون بين 0 و${showNumber(max)}.',
        );
        return;
      }
      final line = <String, dynamic>{'studentId': student['id'], 'mark': mark};
      final note = _notes[student['id']]!.text.trim();
      if (note.isNotEmpty) line['note'] = note;
      lines.add(line);
    }
    setState(() => _saving = true);
    try {
      await context.api.put('/teacher/exams/${widget.exam['id']}/marks', lines);
      if (!mounted) return;
      showMessage(context, 'حُفظت العلامات.');
      Navigator.pop(context);
    } catch (e) {
      if (mounted) {
        setState(() => _saving = false);
        showMessage(context, e);
      }
    }
  }

  Future<void> _editNote(Json student) async {
    final id = student['id'] as String;
    final controller = TextEditingController(text: _notes[id]!.text);
    final note = await showDialog<String>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text('ملاحظة عن ${student['name']}'),
        content: TextField(
          controller: controller,
          autofocus: true,
          maxLines: 3,
          decoration: const InputDecoration(labelText: 'ملاحظة اختيارية'),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context),
            child: const Text('إلغاء'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, controller.text.trim()),
            child: const Text('حفظ'),
          ),
        ],
      ),
    );
    controller.dispose();
    if (note != null && mounted) setState(() => _notes[id]!.text = note);
  }

  @override
  Widget build(BuildContext context) {
    final max = showNumber(widget.exam['maxMark'] as num);
    return Column(
      children: [
        Expanded(
          child: ListView(
            padding: const EdgeInsets.fromLTRB(16, 4, 16, 16),
            children: [
              HeroCard(
                title: widget.exam['title'] as String,
                subtitle: '${widget.exam['subject']} · ${widget.exam['class']}',
                color: sky,
                child: Text(
                  'العلامة الكاملة $max',
                  style: const TextStyle(
                    color: Colors.white,
                    fontWeight: FontWeight.w700,
                  ),
                ),
              ),
              if (_students.isEmpty)
                const EmptyView(
                  'لا طلاب في هذه الشعبة بعد.',
                  icon: Icons.groups_rounded,
                ),
              for (final student in _students)
                Card(
                  child: Padding(
                    padding: const EdgeInsets.symmetric(
                      horizontal: 14,
                      vertical: 10,
                    ),
                    child: Row(
                      children: [
                        const IconBadge(Icons.person_rounded, size: 40),
                        const SizedBox(width: 12),
                        Expanded(
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.start,
                            children: [
                              Text(
                                student['name'] as String,
                                style: const TextStyle(
                                  fontSize: 16,
                                  fontWeight: FontWeight.w500,
                                ),
                              ),
                              if (_notes[student['id']]!.text.isNotEmpty)
                                Text(
                                  _notes[student['id']]!.text,
                                  maxLines: 1,
                                  overflow: TextOverflow.ellipsis,
                                  style: TextStyle(
                                    fontSize: 12,
                                    color: Colors.blueGrey.shade600,
                                  ),
                                ),
                            ],
                          ),
                        ),
                        IconButton(
                          tooltip: 'ملاحظة',
                          icon: Icon(
                            Icons.notes_rounded,
                            color: _notes[student['id']]!.text.isEmpty
                                ? Colors.blueGrey
                                : brand,
                          ),
                          onPressed: () => _editNote(student),
                        ),
                        SizedBox(
                          width: 132,
                          child: TextField(
                            controller: _marks[student['id']],
                            keyboardType: const TextInputType.numberWithOptions(
                              decimal: true,
                            ),
                            textAlign: TextAlign.center,
                            textDirection: TextDirection.ltr,
                            textInputAction: TextInputAction.next,
                            style: const TextStyle(
                              fontSize: 17,
                              fontWeight: FontWeight.w700,
                            ),
                            decoration: InputDecoration(
                              hintText: '—',
                              suffixText: '/$max',
                              isDense: true,
                              fillColor: ground,
                            ),
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
            ],
          ),
        ),
        if (_students.isNotEmpty)
          SafeArea(
            top: false,
            child: Padding(
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 12),
              child: FilledButton(
                onPressed: _saving ? null : _save,
                child: _saving
                    ? const SizedBox(
                        width: 22,
                        height: 22,
                        child: CircularProgressIndicator(strokeWidth: 2.5),
                      )
                    : const Text('حفظ العلامات'),
              ),
            ),
          ),
      ],
    );
  }
}

/// How each student did this week, in stars; this is the word the parent reads.
class _EvaluateTab extends StatelessWidget {
  const _EvaluateTab();

  @override
  Widget build(BuildContext context) => Loader<List<Json>>(
    load: () async => rowsOf(await context.api.get('/teacher/subjects')),
    builder: (context, subjects, _) => subjects.isEmpty
        ? const PageList(
            children: [EmptyView('لم تُسنَد إليك مواد بعد.', art: 'classroom')],
          )
        : _EvaluateBody(subjects),
  );
}

class _EvaluateBody extends StatefulWidget {
  const _EvaluateBody(this.subjects);
  final List<Json> subjects;

  @override
  State<_EvaluateBody> createState() => _EvaluateBodyState();
}

class _EvaluateBodyState extends State<_EvaluateBody> {
  late Json _subject = widget.subjects.first;

  @override
  Widget build(BuildContext context) => Column(
    children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(16, 8, 16, 4),
        child: SubjectField(
          subjects: widget.subjects,
          value: _subject['id'] as String,
          onChanged: (id) => setState(
            () => _subject = widget.subjects.firstWhere((s) => s['id'] == id),
          ),
        ),
      ),
      Expanded(
        child: Loader<List<Json>>(
          key: ValueKey(_subject['id']),
          load: () async => rowsOf(
            await context.api.get(
              '/teacher/evaluations?classSubjectId=${_subject['id']}',
            ),
          ),
          builder: (context, saved, _) =>
              _EvaluationList(subject: _subject, saved: saved),
        ),
      ),
    ],
  );
}

class _EvaluationList extends StatefulWidget {
  const _EvaluationList({required this.subject, required this.saved});
  final Json subject;
  final List<Json> saved;

  @override
  State<_EvaluationList> createState() => _EvaluationListState();
}

class _EvaluationListState extends State<_EvaluationList> {
  late final Map<String, int> _ratings = {
    for (final row in widget.saved)
      if (row['rating'] != null)
        row['studentId'] as String: row['rating'] as int,
  };
  late final Map<String, String> _comments = {
    for (final row in widget.saved)
      row['studentId'] as String: (row['comment'] as String?) ?? '',
  };

  Future<void> _rate(String studentId, int rating, [String? comment]) async {
    final before = _ratings[studentId];
    setState(() => _ratings[studentId] = rating);
    try {
      await context.api.post('/teacher/evaluations', {
        'studentId': studentId,
        'classSubjectId': widget.subject['id'],
        'rating': rating,
        'comment': comment ?? _comments[studentId] ?? '',
      });
      if (comment != null) setState(() => _comments[studentId] = comment);
    } catch (e) {
      if (!mounted) return;
      setState(
        () => before == null
            ? _ratings.remove(studentId)
            : _ratings[studentId] = before,
      );
      showMessage(context, e);
    }
  }

  Future<void> _writeNote(Json student) async {
    final id = student['id'] as String;
    final controller = TextEditingController(text: _comments[id] ?? '');
    final note = await showDialog<String>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text('ملاحظة عن ${student['name']}'),
        content: TextField(
          controller: controller,
          maxLines: 3,
          autofocus: true,
          decoration: const InputDecoration(hintText: 'يقرؤها ولي الأمر'),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context),
            child: const Text('إلغاء'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, controller.text.trim()),
            child: const Text('حفظ'),
          ),
        ],
      ),
    );
    if (note != null) await _rate(id, _ratings[id]!, note);
  }

  @override
  Widget build(BuildContext context) {
    final students = rowsOf(widget.subject['students']);
    return PageList(
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(4, 0, 4, 10),
          child: Text(
            'اضغط النجوم لتقييم أسبوع كل طالب. ولي الأمر يرى التقييم في كلمة واحدة.',
            style: TextStyle(color: Colors.blueGrey.shade600),
          ),
        ),
        if (students.isEmpty)
          const EmptyView(
            'لا طلاب في هذه الشعبة بعد.',
            icon: Icons.groups_rounded,
          ),
        for (final student in students)
          Card(
            // Reserve the rating badge, note action, and note line even before
            // a rating is selected. This keeps every card's size and position
            // stable while the stars are being changed.
            child: SizedBox(
              width: double.infinity,
              height: 126,
              child: Padding(
                padding: const EdgeInsets.fromLTRB(14, 12, 6, 10),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    SizedBox(
                      height: 32,
                      child: Row(
                        children: [
                          Expanded(
                            child: Text(
                              student['name'] as String,
                              maxLines: 1,
                              overflow: TextOverflow.ellipsis,
                              style: const TextStyle(
                                fontSize: 16,
                                fontWeight: FontWeight.w700,
                              ),
                            ),
                          ),
                          SizedBox(
                            width: 96,
                            height: 32,
                            child: _ratings[student['id']] != null
                                ? Align(
                                    alignment: AlignmentDirectional.centerEnd,
                                    child: Pill(
                                      ratingWord(_ratings[student['id']]!),
                                      color: ratingColor(
                                        _ratings[student['id']],
                                      ),
                                    ),
                                  )
                                : const SizedBox.shrink(),
                          ),
                        ],
                      ),
                    ),
                    SizedBox(
                      height: 48,
                      child: Row(
                        children: [
                          Stars(
                            _ratings[student['id']],
                            onChanged: (rating) =>
                                _rate(student['id'] as String, rating),
                          ),
                          const Spacer(),
                          SizedBox(
                            width: 132,
                            height: 48,
                            child: _ratings[student['id']] != null
                                ? Align(
                                    alignment: AlignmentDirectional.centerStart,
                                    child: TextButton.icon(
                                      onPressed: () => _writeNote(student),
                                      style: TextButton.styleFrom(
                                        padding: EdgeInsets.zero,
                                      ),
                                      icon: const Icon(Icons.edit_note_rounded),
                                      label: Text(
                                        (_comments[student['id']] ?? '').isEmpty
                                            ? 'ملاحظة'
                                            : 'تعديل الملاحظة',
                                      ),
                                    ),
                                  )
                                : const SizedBox.shrink(),
                          ),
                        ],
                      ),
                    ),
                    SizedBox(
                      height: 24,
                      child: Align(
                        alignment: AlignmentDirectional.centerEnd,
                        child: (_comments[student['id']] ?? '').isNotEmpty
                            ? Text(
                                _comments[student['id']]!,
                                maxLines: 1,
                                overflow: TextOverflow.ellipsis,
                                style: TextStyle(
                                  color: Colors.blueGrey.shade700,
                                ),
                              )
                            : const SizedBox.shrink(),
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ),
      ],
    );
  }
}

class _MoreTab extends StatelessWidget {
  const _MoreTab();

  @override
  Widget build(BuildContext context) => PageList(
    children: [
      InfoCard(
        icon: Icons.calendar_month_rounded,
        title: 'جدول الأسبوع',
        subtitle: 'كل حصصي يوماً بيوم',
        trailing: const Icon(Icons.chevron_left_rounded),
        onTap: () => SubPage.open(
          context,
          'جدول الأسبوع',
          Loader<List<Json>>(
            load: () async =>
                rowsOf(await context.api.get('/teacher/timetable')),
            builder: (context, lessons, _) => WeekTimetable(lessons),
          ),
        ),
      ),
      InfoCard(
        icon: Icons.mic_rounded,
        color: plum,
        title: 'الإذاعة المدرسية',
        subtitle: 'مواضيع الأيام والأسابيع',
        trailing: const Icon(Icons.chevron_left_rounded),
        onTap: () =>
            SubPage.open(context, 'الإذاعة المدرسية', const RadioView()),
      ),
      InfoCard(
        icon: Icons.groups_rounded,
        color: sky,
        title: 'اجتماعاتي مع الإدارة',
        subtitle: 'المواعيد وطلب اجتماع',
        trailing: const Icon(Icons.chevron_left_rounded),
        onTap: () => SubPage.open(
          context,
          'اجتماعاتي مع الإدارة',
          const MeetingsView(isAdmin: false),
        ),
      ),
      InfoCard(
        icon: Icons.celebration_rounded,
        color: coral,
        title: 'الأحداث والإعلانات',
        subtitle: 'الأنشطة والاجتماعات والعطل',
        trailing: const Icon(Icons.chevron_left_rounded),
        onTap: () =>
            SubPage.open(context, 'الأحداث والإعلانات', const EventsView()),
      ),
    ],
  );
}
