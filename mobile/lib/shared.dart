import 'package:flutter/material.dart';

import 'ui.dart';

// Screens that more than one kind of account sees: events and announcements,
// the school radio, and the meetings of the administration with teachers.

typedef Json = Map<String, dynamic>;

List<Json> rowsOf(dynamic list) => (list as List).cast<Json>();

(IconData, Color, String) eventLook(int kind) => switch (kind) {
      1 => (Icons.groups_rounded, sky, 'اجتماع'),
      2 => (Icons.beach_access_rounded, coral, 'عطلة'),
      _ => (Icons.celebration_rounded, plum, 'نشاط'),
    };

/// What is coming at the school, then what the school announced.
class EventsView extends StatelessWidget {
  const EventsView({super.key});

  @override
  Widget build(BuildContext context) => Loader<List<dynamic>>(
        load: () => Future.wait([context.api.get('/events'), context.api.get('/announcements')]),
        builder: (context, data, _) {
          final now = isoDay(today());
          final events = rowsOf(data[0]);
          final coming = events.where((e) => ((e['endsOn'] ?? e['startsOn']) as String).compareTo(now) >= 0).toList();
          final notices = rowsOf(data[1]);
          return PageList(
            children: [
              const SectionTitle('القادم في المدرسة'),
              if (coming.isEmpty) const EmptyView('لا أحداث قادمة.', icon: Icons.event_available_rounded),
              for (final event in coming) EventCard(event),
              const SectionTitle('إعلانات المدرسة'),
              if (notices.isEmpty) const EmptyView('لا إعلانات.', icon: Icons.campaign_rounded),
              for (final notice in notices)
                InfoCard(
                  icon: Icons.campaign_rounded,
                  color: amber,
                  title: notice['title'] as String,
                  subtitle: [showDay(notice['publishedOn'] as String), if (notice['class'] != null) notice['class'] as String].join(' · '),
                  body: notice['body'] as String,
                ),
            ],
          );
        },
      );
}

class EventCard extends StatelessWidget {
  const EventCard(this.event, {super.key});
  final Json event;

  @override
  Widget build(BuildContext context) {
    final (icon, color, kind) = eventLook(event['kind'] as int);
    final starts = event['startsOn'] as String;
    final ends = event['endsOn'] as String?;
    return InfoCard(
      icon: icon,
      color: color,
      title: event['title'] as String,
      subtitle: [
        ends == null ? showDay(starts) : 'من ${shortDay(starts)} إلى ${shortDay(ends)}',
        if (event['location'] != null) event['location'] as String,
        if (event['class'] != null) event['class'] as String,
      ].join(' · '),
      body: event['details'] as String?,
      trailing: Pill(kind, color: color),
    );
  }
}

/// The topics of the morning radio; the administration also adds and removes them.
class RadioView extends StatelessWidget {
  const RadioView({super.key, this.canEdit = false});
  final bool canEdit;

  @override
  Widget build(BuildContext context) => Loader<List<Json>>(
        load: () async => rowsOf(await context.api.get('/radio')),
        builder: (context, topics, reload) => Scaffold(
          backgroundColor: Colors.transparent,
          floatingActionButton: !canEdit
              ? null
              : FloatingActionButton.extended(
                  icon: const Icon(Icons.add_rounded),
                  label: const Text('موضوع جديد'),
                  onPressed: () async {
                    if (await showFormSheet(context, title: 'موضوع للإذاعة', builder: (_) => const _RadioForm())) reload();
                  },
                ),
          body: PageList(
            children: [
              const HeroCard(title: 'الإذاعة المدرسية', subtitle: 'موضوع كل يوم وكل أسبوع', art: 'classroom', color: plum),
              if (topics.isEmpty) const EmptyView('لم تُحدَّد مواضيع بعد.', icon: Icons.mic_none_rounded),
              for (final topic in topics)
                InfoCard(
                  icon: Icons.mic_rounded,
                  color: plum,
                  title: topic['title'] as String,
                  subtitle: [
                    topic['wholeWeek'] == true ? 'أسبوع ${shortDay(topic['day'] as String)}' : showDay(topic['day'] as String),
                    if (topic['class'] != null) topic['class'] as String,
                    if (topic['teacher'] != null) 'بإشراف ${topic['teacher']}',
                  ].join(' · '),
                  body: topic['details'] as String?,
                  trailing: !canEdit
                      ? (topic['wholeWeek'] == true ? const Pill('أسبوع', color: plum) : null)
                      : IconButton(
                          tooltip: 'حذف',
                          icon: const Icon(Icons.delete_outline_rounded),
                          onPressed: () async {
                            if (!await confirm(context, 'حذف هذا الموضوع؟') || !context.mounted) return;
                            try {
                              await context.api.delete('/radio/${topic['id']}');
                              reload();
                            } catch (e) {
                              if (context.mounted) showMessage(context, e);
                            }
                          },
                        ),
                ),
            ],
          ),
        ),
      );
}

class _RadioForm extends StatefulWidget {
  const _RadioForm();

  @override
  State<_RadioForm> createState() => _RadioFormState();
}

class _RadioFormState extends State<_RadioForm> {
  final _title = TextEditingController();
  final _details = TextEditingController();
  DateTime _day = today();
  bool _wholeWeek = false;
  String? _classId, _teacherId;
  late final Future<dynamic> _choices = context.api.get('/admin/choices');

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
          TextField(controller: _title, decoration: const InputDecoration(labelText: 'الموضوع', prefixIcon: Icon(Icons.mic_rounded))),
          const SizedBox(height: 12),
          DayField(label: 'اليوم', day: _day, onChanged: (day) => setState(() => _day = day)),
          SwitchListTile(
            contentPadding: EdgeInsets.zero,
            title: const Text('موضوع الأسبوع كله'),
            value: _wholeWeek,
            onChanged: (value) => setState(() => _wholeWeek = value),
          ),
          FutureBuilder(
            future: _choices,
            builder: (context, snapshot) {
              if (!snapshot.hasData) return const SizedBox(height: 8);
              final choices = snapshot.data as Json;
              return Column(
                children: [
                  ChoiceField(label: 'الشعبة التي تقدّمه', none: 'لم تُحدَّد', items: rowsOf(choices['classes']), value: _classId, onChanged: (id) => _classId = id),
                  const SizedBox(height: 12),
                  ChoiceField(label: 'المعلم المشرف', none: 'لم يُحدَّد', items: rowsOf(choices['teachers']), value: _teacherId, onChanged: (id) => _teacherId = id),
                  const SizedBox(height: 12),
                ],
              );
            },
          ),
          TextField(controller: _details, maxLines: 3, decoration: const InputDecoration(labelText: 'الفقرات والتفاصيل')),
          const SizedBox(height: 16),
          SaveButton(
            label: 'إضافة',
            onSave: () => context.api.post('/radio', {
              'title': _title.text,
              'details': _details.text,
              'day': isoDay(_day),
              'wholeWeek': _wholeWeek,
              'classRoomId': _classId,
              'teacherId': _teacherId,
            }),
          ),
        ],
      );
}

/// A drop-down of `{id, name}` choices, with an optional "none" first.
class ChoiceField extends StatelessWidget {
  const ChoiceField({super.key, required this.label, required this.items, required this.value, required this.onChanged, this.none, this.icon});
  final String label;
  final String? none;
  final IconData? icon;
  final List<Json> items;
  final String? value;
  final ValueChanged<String?> onChanged;

  @override
  Widget build(BuildContext context) => DropdownButtonFormField<String?>(
        initialValue: value,
        isExpanded: true,
        decoration: InputDecoration(labelText: label, prefixIcon: icon == null ? null : Icon(icon)),
        items: [
          if (none != null) DropdownMenuItem<String?>(value: null, child: Text(none!)),
          for (final item in items)
            DropdownMenuItem<String?>(value: item['id'] as String, child: Text(item['name'] as String, overflow: TextOverflow.ellipsis)),
        ],
        onChanged: onChanged,
      );
}

/// Meetings between the administration and teachers. A teacher asks for one;
/// the administration sets them and confirms what was asked for.
class MeetingsView extends StatelessWidget {
  const MeetingsView({super.key, required this.isAdmin});
  final bool isAdmin;

  @override
  Widget build(BuildContext context) => Loader<List<Json>>(
        load: () async => rowsOf(await context.api.get('/meetings')),
        builder: (context, meetings, reload) {
          final now = isoDay(today());
          Future<void> act(Future<dynamic> Function() action) async {
            try {
              await action();
              reload();
            } catch (e) {
              if (context.mounted) showMessage(context, e);
            }
          }

          return Scaffold(
            backgroundColor: Colors.transparent,
            floatingActionButton: FloatingActionButton.extended(
              icon: const Icon(Icons.add_rounded),
              label: Text(isAdmin ? 'اجتماع جديد' : 'طلب اجتماع'),
              onPressed: () async {
                final title = isAdmin ? 'اجتماع جديد' : 'طلب اجتماع مع الإدارة';
                if (await showFormSheet(context, title: title, builder: (_) => _MeetingForm(isAdmin: isAdmin))) reload();
              },
            ),
            body: PageList(
              children: [
                if (meetings.isEmpty)
                  EmptyView(isAdmin ? 'لا اجتماعات بعد.' : 'لا اجتماعات. اطلب اجتماعاً مع الإدارة من الزر في الأسفل.', icon: Icons.groups_rounded),
                for (final meeting in meetings)
                  InfoCard(
                    icon: Icons.groups_rounded,
                    color: (meeting['day'] as String).compareTo(now) < 0 ? Colors.blueGrey : sky,
                    title: meeting['topic'] as String,
                    subtitle: [
                      showDay(meeting['day'] as String),
                      if (showTime(meeting['at'] as String?) != null) 'الساعة ${showTime(meeting['at'] as String?)}',
                      if (isAdmin) (meeting['teacher'] as String?) ?? 'كل المعلمين' else if (meeting['teacher'] == null) 'لكل المعلمين',
                    ].join(' · '),
                    body: meeting['notes'] as String?,
                    footer: Row(
                      children: [
                        Expanded(
                          child: Align(
                            alignment: AlignmentDirectional.centerStart,
                            child: meeting['confirmed'] != true
                                ? Pill(isAdmin ? 'طلب من المعلم' : 'بانتظار تأكيد الإدارة', color: amber)
                                : (meeting['day'] as String).compareTo(now) < 0
                                    ? const Pill('انتهى', color: Colors.blueGrey)
                                    : const Pill('مؤكد'),
                          ),
                        ),
                        if (isAdmin && meeting['confirmed'] != true)
                          TextButton(onPressed: () => act(() => context.api.post('/meetings/${meeting['id']}/confirm')), child: const Text('تأكيد')),
                        if (isAdmin || meeting['confirmed'] != true)
                          IconButton(
                            tooltip: 'حذف',
                            visualDensity: VisualDensity.compact,
                            icon: const Icon(Icons.delete_outline_rounded),
                            onPressed: () async {
                              if (await confirm(context, 'حذف هذا الاجتماع؟')) await act(() => context.api.delete('/meetings/${meeting['id']}'));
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

class _MeetingForm extends StatefulWidget {
  const _MeetingForm({required this.isAdmin});
  final bool isAdmin;

  @override
  State<_MeetingForm> createState() => _MeetingFormState();
}

class _MeetingFormState extends State<_MeetingForm> {
  final _topic = TextEditingController();
  final _notes = TextEditingController();
  DateTime _day = today().add(const Duration(days: 1));
  TimeOfDay? _at;
  String? _teacherId;
  late final Future<dynamic>? _choices = widget.isAdmin ? context.api.get('/admin/choices') : null;

  @override
  void dispose() {
    _topic.dispose();
    _notes.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          if (widget.isAdmin)
            FutureBuilder(
              future: _choices,
              builder: (context, snapshot) => !snapshot.hasData
                  ? const SizedBox.shrink()
                  : Padding(
                      padding: const EdgeInsets.only(bottom: 12),
                      child: ChoiceField(
                        label: 'مع',
                        none: 'كل المعلمين',
                        icon: Icons.person_rounded,
                        items: rowsOf((snapshot.data as Json)['teachers']),
                        value: _teacherId,
                        onChanged: (id) => _teacherId = id,
                      ),
                    ),
            ),
          TextField(controller: _topic, decoration: const InputDecoration(labelText: 'موضوع الاجتماع', prefixIcon: Icon(Icons.groups_rounded))),
          const SizedBox(height: 12),
          DayField(label: 'اليوم', day: _day, onChanged: (day) => setState(() => _day = day)),
          const SizedBox(height: 12),
          InkWell(
            borderRadius: BorderRadius.circular(14),
            onTap: () async {
              final picked = await showTimePicker(context: context, initialTime: _at ?? const TimeOfDay(hour: 10, minute: 0));
              if (picked != null) setState(() => _at = picked);
            },
            child: InputDecorator(
              decoration: const InputDecoration(labelText: 'الساعة (اختياري)', prefixIcon: Icon(Icons.schedule_rounded)),
              child: Text(_at == null ? 'لم تُحدَّد' : '${_at!.hour.toString().padLeft(2, '0')}:${_at!.minute.toString().padLeft(2, '0')}'),
            ),
          ),
          const SizedBox(height: 12),
          TextField(controller: _notes, maxLines: 2, decoration: const InputDecoration(labelText: 'ملاحظات')),
          const SizedBox(height: 16),
          SaveButton(
            label: widget.isAdmin ? 'إضافة' : 'إرسال الطلب',
            onSave: () => context.api.post('/meetings', {
              'teacherId': _teacherId,
              'topic': _topic.text,
              'notes': _notes.text,
              'day': isoDay(_day),
              'at': _at == null ? null : '${_at!.hour.toString().padLeft(2, '0')}:${_at!.minute.toString().padLeft(2, '0')}:00',
            }),
          ),
        ],
      );
}
