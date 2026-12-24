import 'package:flutter/material.dart';
import 'package:flutter_svg/flutter_svg.dart';

import 'api.dart';

// The mobile palette mirrors the approved Madrasati identity used by the web dashboard.
const brand = Color(0xFF2464E8);
const brandDark = Color(0xFF123A96);
const sun = Color(0xFFF4C95D);
const leaf = Color(0xFF1ED477);
const coral = Color(0xFFE07A5F);
const sky = Color(0xFF5B91F5);
const plum = Color(0xFF8E6BBF);
const amber = Color(0xFFB7791F);
const ground = Color(0xFFF5F8FF);

/// Gives every screen the session and, through it, the server.
class SessionScope extends InheritedNotifier<Session> {
  const SessionScope({
    super.key,
    required Session session,
    required super.child,
  }) : super(notifier: session);

  static Session of(BuildContext context) =>
      context.dependOnInheritedWidgetOfExactType<SessionScope>()!.notifier!;
}

extension ContextApi on BuildContext {
  Session get session => SessionScope.of(this);
  Api get api => session.api;
}

// ---- Days. The server sends a day as "2026-12-08" and a weekday as 0 (Sunday) to 6 (Saturday).

const _weekdays = [
  'الأحد',
  'الاثنين',
  'الثلاثاء',
  'الأربعاء',
  'الخميس',
  'الجمعة',
  'السبت',
];
const _months = [
  'يناير',
  'فبراير',
  'مارس',
  'أبريل',
  'مايو',
  'يونيو',
  'يوليو',
  'أغسطس',
  'سبتمبر',
  'أكتوبر',
  'نوفمبر',
  'ديسمبر',
];

String weekdayName(int day) => _weekdays[day % 7];
int weekdayOf(DateTime day) => day.weekday % 7;
DateTime today() {
  final now = DateTime.now();
  return DateTime(now.year, now.month, now.day);
}

DateTime parseDay(String iso) => DateTime.parse(iso);
String isoDay(DateTime day) =>
    '${day.year.toString().padLeft(4, '0')}-${day.month.toString().padLeft(2, '0')}-${day.day.toString().padLeft(2, '0')}';

/// "الاثنين 8 ديسمبر"
String showDay(String iso) {
  final day = parseDay(iso);
  return '${weekdayName(weekdayOf(day))} ${day.day} ${_months[day.month - 1]}';
}

/// "8 ديسمبر"
String shortDay(String iso) {
  final day = parseDay(iso);
  return '${day.day} ${_months[day.month - 1]}';
}

/// "10:30" from the server's "10:30:00".
String? showTime(String? time) =>
    time == null || time.length < 5 ? null : time.substring(0, 5);

/// A number without a needless ".0".
String showNumber(num value) => value == value.roundToDouble()
    ? value.round().toString()
    : value.toString();

/// The one-word reading of a 1 to 5 rating, as the server words a whole week.
String ratingWord(num rating) {
  if (rating >= 4.5) return 'ممتاز';
  if (rating >= 3.5) return 'متميز';
  if (rating >= 2.5) return 'جيد';
  if (rating >= 1.5) return 'مقبول';
  return 'متعثر';
}

Color ratingColor(num? rating) {
  if (rating == null) return Colors.blueGrey;
  if (rating >= 3.5) return brand;
  if (rating >= 2.5) return sky;
  if (rating >= 1.5) return const Color(0xFFB7791F);
  return coral;
}

void showMessage(BuildContext context, Object message) {
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(
      SnackBar(content: Text('$message'), behavior: SnackBarBehavior.floating),
    );
}

Future<bool> confirm(
  BuildContext context,
  String question, {
  String yes = 'حذف',
}) async =>
    await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        content: Text(question),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('إلغاء'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: Text(yes),
          ),
        ],
      ),
    ) ??
    false;

Future<DateTime?> pickDay(
  BuildContext context,
  DateTime initial, {
  bool pastAllowed = false,
}) => showDatePicker(
  context: context,
  initialDate: initial,
  firstDate: pastAllowed
      ? today().subtract(const Duration(days: 365))
      : today(),
  lastDate: today().add(const Duration(days: 365)),
);

/// One of the app's drawings.
class Art extends StatelessWidget {
  const Art(this.name, {super.key, this.height});
  final String name;
  final double? height;

  @override
  Widget build(BuildContext context) => name == 'logo'
      ? Image.asset(
          'assets/art/logo.png',
          height: height,
          fit: BoxFit.contain,
          excludeFromSemantics: true,
        )
      : SvgPicture.asset(
          'assets/art/$name.svg',
          height: height,
          excludeFromSemantics: true,
        );
}

/// Loads something from the server and shows it; shows progress while waiting,
/// and the reason with a retry button when it fails. Pull down to load again.
class Loader<T> extends StatefulWidget {
  const Loader({super.key, required this.load, required this.builder});
  final Future<T> Function() load;
  final Widget Function(
    BuildContext context,
    T data,
    Future<void> Function() reload,
  )
  builder;

  @override
  State<Loader<T>> createState() => LoaderState<T>();
}

class LoaderState<T> extends State<Loader<T>> {
  late Future<T> _future = widget.load();

  Future<void> reload() async {
    final next = widget.load();
    setState(() {
      _future = next;
    });
    try {
      await next;
    } catch (_) {
      // The builder below shows the failure.
    }
  }

  @override
  Widget build(BuildContext context) => FutureBuilder<T>(
    future: _future,
    builder: (context, snapshot) {
      if (snapshot.connectionState != ConnectionState.done) {
        return const Center(child: CircularProgressIndicator());
      }
      if (snapshot.hasError) {
        return Center(
          child: Padding(
            padding: const EdgeInsets.all(32),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                const Icon(
                  Icons.cloud_off_rounded,
                  size: 56,
                  color: Colors.blueGrey,
                ),
                const SizedBox(height: 12),
                Text('${snapshot.error}', textAlign: TextAlign.center),
                const SizedBox(height: 12),
                FilledButton.tonal(
                  onPressed: reload,
                  child: const Text('إعادة المحاولة'),
                ),
              ],
            ),
          ),
        );
      }
      return RefreshIndicator(
        onRefresh: reload,
        child: widget.builder(context, snapshot.data as T, reload),
      );
    },
  );
}

/// A screen's scrolling body with the app's margins.
class PageList extends StatelessWidget {
  const PageList({super.key, required this.children});
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => ListView(
    physics: const AlwaysScrollableScrollPhysics(),
    padding: const EdgeInsets.fromLTRB(16, 12, 16, 96),
    children: children,
  );
}

/// The big coloured card at the top of a screen.
class HeroCard extends StatelessWidget {
  const HeroCard({
    super.key,
    required this.title,
    this.subtitle,
    this.art,
    this.color = brand,
    this.child,
  });
  final String title;
  final String? subtitle;
  final String? art;
  final Color color;
  final Widget? child;

  @override
  Widget build(BuildContext context) => Container(
    margin: const EdgeInsets.only(bottom: 16),
    clipBehavior: Clip.antiAlias,
    decoration: BoxDecoration(
      borderRadius: BorderRadius.circular(24),
      gradient: LinearGradient(
        begin: Alignment.topRight,
        end: Alignment.bottomLeft,
        colors: [color, Color.lerp(color, Colors.black, .28)!],
      ),
    ),
    child: Stack(
      children: [
        if (art != null)
          PositionedDirectional(
            end: -8,
            bottom: -6,
            child: Opacity(opacity: .95, child: Art(art!, height: 104)),
          ),
        Padding(
          padding: const EdgeInsets.all(20),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                title,
                style: const TextStyle(
                  color: Colors.white,
                  fontSize: 22,
                  fontWeight: FontWeight.w700,
                ),
              ),
              if (subtitle != null)
                Padding(
                  padding: const EdgeInsets.only(top: 4),
                  child: Text(
                    subtitle!,
                    style: TextStyle(
                      color: Colors.white.withValues(alpha: .85),
                      fontSize: 14,
                    ),
                  ),
                ),
              if (child != null)
                Padding(padding: const EdgeInsets.only(top: 12), child: child),
            ],
          ),
        ),
      ],
    ),
  );
}

class SectionTitle extends StatelessWidget {
  const SectionTitle(this.text, {super.key, this.trailing});
  final String text;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.fromLTRB(4, 8, 4, 8),
    child: Row(
      children: [
        Expanded(
          child: Text(
            text,
            style: const TextStyle(fontSize: 17, fontWeight: FontWeight.w700),
          ),
        ),
        ?trailing,
      ],
    ),
  );
}

/// A round coloured picture of an icon: what a row or a tile is about, at a glance.
class IconBadge extends StatelessWidget {
  const IconBadge(this.icon, {super.key, this.color = brand, this.size = 46});
  final IconData icon;
  final Color color;
  final double size;

  @override
  Widget build(BuildContext context) => Container(
    width: size,
    height: size,
    decoration: BoxDecoration(
      color: color.withValues(alpha: .14),
      borderRadius: BorderRadius.circular(size * .32),
    ),
    child: Icon(icon, color: color, size: size * .54),
  );
}

/// A white card for one thing in a list.
class InfoCard extends StatelessWidget {
  const InfoCard({
    super.key,
    required this.icon,
    required this.title,
    this.color = brand,
    this.subtitle,
    this.body,
    this.trailing,
    this.onTap,
    this.footer,
  });
  final IconData icon;
  final Color color;
  final String title;
  final String? subtitle;
  final String? body;
  final Widget? trailing;
  final Widget? footer;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) => Card(
    child: InkWell(
      onTap: onTap,
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            IconBadge(icon, color: color),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    title,
                    style: const TextStyle(
                      fontSize: 16,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                  if (subtitle != null)
                    Padding(
                      padding: const EdgeInsets.only(top: 2),
                      child: Text(
                        subtitle!,
                        style: TextStyle(
                          color: Colors.blueGrey.shade600,
                          fontSize: 13.5,
                        ),
                      ),
                    ),
                  if (body != null && body!.isNotEmpty)
                    Padding(
                      padding: const EdgeInsets.only(top: 6),
                      child: Text(body!),
                    ),
                  if (footer != null)
                    Padding(
                      padding: const EdgeInsets.only(top: 8),
                      child: footer,
                    ),
                ],
              ),
            ),
            if (trailing != null)
              Padding(
                padding: const EdgeInsetsDirectional.only(start: 8),
                child: trailing,
              ),
          ],
        ),
      ),
    ),
  );
}

/// A small coloured label.
class Pill extends StatelessWidget {
  const Pill(this.text, {super.key, this.color = brand});
  final String text;
  final Color color;

  @override
  Widget build(BuildContext context) => Container(
    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 3),
    decoration: BoxDecoration(
      color: color.withValues(alpha: .14),
      borderRadius: BorderRadius.circular(999),
    ),
    child: Text(
      text,
      maxLines: 1,
      overflow: TextOverflow.ellipsis,
      style: TextStyle(
        color: color,
        fontSize: 12.5,
        fontWeight: FontWeight.w700,
      ),
    ),
  );
}

/// A square tile with a number or a destination, for the home grids.
class Tile extends StatelessWidget {
  const Tile({
    super.key,
    required this.icon,
    required this.label,
    this.value,
    this.color = brand,
    this.onTap,
  });
  final IconData icon;
  final String label;
  final String? value;
  final Color color;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) => Card(
    child: InkWell(
      onTap: onTap,
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          mainAxisAlignment: MainAxisAlignment.spaceBetween,
          children: [
            Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                IconBadge(icon, color: color, size: 42),
                if (value != null)
                  Text(
                    value!,
                    style: const TextStyle(
                      fontSize: 30,
                      fontWeight: FontWeight.w700,
                      height: 1.1,
                    ),
                  ),
              ],
            ),
            Text(
              label,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: TextStyle(
                color: Colors.blueGrey.shade700,
                fontSize: 13.5,
                fontWeight: FontWeight.w500,
              ),
            ),
          ],
        ),
      ),
    ),
  );
}

/// Tiles two to a row.
class TileGrid extends StatelessWidget {
  const TileGrid({super.key, required this.children});
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => GridView.count(
    crossAxisCount: 2,
    shrinkWrap: true,
    physics: const NeverScrollableScrollPhysics(),
    mainAxisSpacing: 4,
    crossAxisSpacing: 4,
    childAspectRatio: 1.55,
    children: children,
  );
}

/// What a screen shows when there is nothing yet.
class EmptyView extends StatelessWidget {
  const EmptyView(
    this.text, {
    super.key,
    this.icon = Icons.inbox_rounded,
    this.art,
  });
  final String text;
  final IconData icon;
  final String? art;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.symmetric(vertical: 40, horizontal: 24),
    child: Column(
      children: [
        if (art != null)
          Art(art!, height: 130)
        else
          Icon(icon, size: 64, color: Colors.blueGrey.shade200),
        const SizedBox(height: 12),
        Text(
          text,
          textAlign: TextAlign.center,
          style: TextStyle(color: Colors.blueGrey.shade600, fontSize: 15),
        ),
      ],
    ),
  );
}

/// Five stars; tap one to choose when [onChanged] is given.
class Stars extends StatelessWidget {
  const Stars(this.rating, {super.key, this.onChanged, this.size = 30});
  final num? rating;
  final ValueChanged<int>? onChanged;
  final double size;

  @override
  Widget build(BuildContext context) => Row(
    mainAxisSize: MainAxisSize.min,
    children: [
      for (var star = 1; star <= 5; star++)
        InkResponse(
          onTap: onChanged == null ? null : () => onChanged!(star),
          radius: size * .7,
          child: Padding(
            padding: EdgeInsets.all(onChanged == null ? 0 : 3),
            child: Icon(
              (rating ?? 0) >= star - .25
                  ? Icons.star_rounded
                  : Icons.star_outline_rounded,
              size: size,
              color: (rating ?? 0) >= star - .25
                  ? sun
                  : Colors.blueGrey.shade200,
              semanticLabel: '$star من 5',
            ),
          ),
        ),
    ],
  );
}

/// A form in a sheet that slides up, with its title and one button to save.
Future<bool> showFormSheet(
  BuildContext context, {
  required String title,
  required Widget Function(BuildContext) builder,
}) async =>
    await showModalBottomSheet<bool>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      builder: (context) => Padding(
        padding: EdgeInsets.fromLTRB(
          20,
          0,
          20,
          20 + MediaQuery.viewInsetsOf(context).bottom,
        ),
        child: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text(
                title,
                style: const TextStyle(
                  fontSize: 19,
                  fontWeight: FontWeight.w700,
                ),
              ),
              const SizedBox(height: 16),
              builder(context),
            ],
          ),
        ),
      ),
    ) ??
    false;

/// The row in a form that shows a chosen day and opens the calendar.
class DayField extends StatelessWidget {
  const DayField({
    super.key,
    required this.label,
    required this.day,
    required this.onChanged,
    this.pastAllowed = false,
  });
  final String label;
  final DateTime day;
  final ValueChanged<DateTime> onChanged;
  final bool pastAllowed;

  @override
  Widget build(BuildContext context) => InkWell(
    borderRadius: BorderRadius.circular(14),
    onTap: () async {
      final picked = await pickDay(context, day, pastAllowed: pastAllowed);
      if (picked != null) onChanged(picked);
    },
    child: InputDecorator(
      decoration: InputDecoration(
        labelText: label,
        prefixIcon: const Icon(Icons.event_rounded),
      ),
      child: Text(showDay(isoDay(day))),
    ),
  );
}

/// The button at the bottom of a form: shows progress while saving and the
/// server's words when it refuses.
class SaveButton extends StatefulWidget {
  const SaveButton({super.key, required this.label, required this.onSave});
  final String label;

  /// Returns normally when saved; throws to show why not.
  final Future<void> Function() onSave;

  @override
  State<SaveButton> createState() => _SaveButtonState();
}

class _SaveButtonState extends State<SaveButton> {
  bool _saving = false;
  String? _error;

  Future<void> _save() async {
    setState(() {
      _saving = true;
      _error = null;
    });
    try {
      await widget.onSave();
      if (mounted) Navigator.pop(context, true);
    } catch (e) {
      if (mounted) {
        setState(() {
          _saving = false;
          _error = '$e';
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      if (_error != null)
        Padding(
          padding: const EdgeInsets.only(bottom: 10),
          child: Text(
            _error!,
            style: TextStyle(color: Theme.of(context).colorScheme.error),
          ),
        ),
      FilledButton(
        onPressed: _saving ? null : _save,
        child: _saving
            ? const SizedBox(
                width: 22,
                height: 22,
                child: CircularProgressIndicator(strokeWidth: 2.5),
              )
            : Text(widget.label),
      ),
    ],
  );
}
