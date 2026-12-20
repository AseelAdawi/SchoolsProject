import 'dart:async';
import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:timezone/timezone.dart' as tz;

import 'api.dart';
import 'shared.dart';
import 'ui.dart';

/// How long before a meeting the phone reminds of it; the same as the server's.
const reminderLead = Duration(minutes: 30);

/// Puts notifications on the device. The phone does it for real; a browser and
/// the tests use [NoAlerts].
abstract class Alerts {
  Future<void> start();
  Future<void> show(int id, String title, String? body);
  Future<void> schedule(int id, DateTime at, String title, String? body);
  Future<void> cancel(int id);
}

class NoAlerts implements Alerts {
  const NoAlerts();

  @override
  Future<void> start() async {}
  @override
  Future<void> show(int id, String title, String? body) async {}
  @override
  Future<void> schedule(int id, DateTime at, String title, String? body) async {}
  @override
  Future<void> cancel(int id) async {}
}

class PhoneAlerts implements Alerts {
  final _plugin = FlutterLocalNotificationsPlugin();

  static const _details = NotificationDetails(
    android: AndroidNotificationDetails(
      'school',
      'إشعارات المدرسة',
      channelDescription: 'الإعلانات والأحداث والاجتماعات',
      importance: Importance.high,
      priority: Priority.high,
    ),
    iOS: DarwinNotificationDetails(),
  );

  @override
  Future<void> start() async {
    await _plugin.initialize(
      settings: const InitializationSettings(android: AndroidInitializationSettings('@mipmap/ic_launcher'), iOS: DarwinInitializationSettings()),
    );
    await _plugin.resolvePlatformSpecificImplementation<AndroidFlutterLocalNotificationsPlugin>()?.requestNotificationsPermission();
  }

  @override
  Future<void> show(int id, String title, String? body) => _plugin.show(id: id, title: title, body: body, notificationDetails: _details);

  @override
  Future<void> schedule(int id, DateTime at, String title, String? body) => _plugin.zonedSchedule(
        id: id,
        title: title,
        body: body,
        // An instant, so the phone's time zone does not come into it.
        scheduledDate: tz.TZDateTime.from(at.toUtc(), tz.UTC),
        notificationDetails: _details,
        // Close to the minute without asking for the exact-alarm permission.
        androidScheduleMode: AndroidScheduleMode.inexactAllowWhileIdle,
      );

  @override
  Future<void> cancel(int id) => _plugin.cancel(id: id);
}

/// The right [Alerts] for where the app runs.
Alerts platformAlerts() =>
    !kIsWeb && (defaultTargetPlatform == TargetPlatform.android || defaultTargetPlatform == TargetPlatform.iOS) ? PhoneAlerts() : const NoAlerts();

/// What the signed-in person has been told. Asks the server every little while
/// the app is open, puts what is new on the phone, and sets the phone to remind
/// of each coming meeting half an hour before, which works with the app closed.
class Inbox extends ChangeNotifier {
  Inbox(this._session, this._prefs, this._alerts, {this.pollEvery = const Duration(seconds: 30)}) {
    _session.addListener(_sessionChanged);
    _sessionChanged();
  }

  static const _shownKey = 'notifications.shown';
  static const _remindersKey = 'notifications.reminders';

  final Session _session;
  final SharedPreferences _prefs;
  final Alerts _alerts;
  final Duration? pollEvery;
  Timer? _timer;
  bool _signedIn = false;
  bool _started = false;

  int unread = 0;
  List<Json> items = [];

  /// A number for the phone's notification, the same every time for the same thing.
  static int alertId(String text) => text.hashCode & 0x7fffffff;

  void _sessionChanged() {
    if (_session.signedIn == _signedIn) return;
    _signedIn = _session.signedIn;
    _timer?.cancel();
    _timer = null;
    if (_signedIn) {
      if (pollEvery != null) _timer = Timer.periodic(pollEvery!, (_) => refresh());
      refresh();
    } else {
      // Nothing of the account stays on a phone after signing out.
      unawaited(_forgetAsync());
      unread = 0;
      items = [];
      notifyListeners();
    }
  }

  Future<void> _forgetAsync() async {
    for (final id in _reminders().values) {
      await _alerts.cancel(id);
    }
    await _prefs.remove(_remindersKey);
    await _prefs.remove(_shownKey);
  }

  Map<String, int> _reminders() => (jsonDecode(_prefs.getString(_remindersKey) ?? '{}') as Map).cast<String, int>();

  /// Asks the server what is new. A failure is left for the next time.
  Future<void> refresh() async {
    if (!_session.signedIn) return;
    try {
      if (!_started) {
        _started = true;
        await _alerts.start();
      }
      final result = await _session.api.get('/notifications') as Json;
      final fresh = rowsOf(result['items']);
      final shown = (_prefs.getStringList(_shownKey) ?? const []).toSet();
      final reminded = _reminders();
      // Oldest first, as they happened.
      for (final item in fresh.reversed) {
        if (item['read'] == true || shown.contains(item['id'])) continue;
        // A meeting's reminder the phone already rang for is not rung for twice.
        final rang = item['kind'] == 3 && reminded.keys.any((key) => key.startsWith('${item['sourceId']}@'));
        if (!rang) await _alerts.show(alertId(item['id'] as String), item['title'] as String, item['body'] as String?);
        shown.add(item['id'] as String);
      }
      await _prefs.setStringList(_shownKey, shown.intersection(fresh.map((i) => i['id'] as String).toSet()).toList());
      unread = result['unread'] as int;
      items = fresh;
      notifyListeners();
      await _setReminders();
    } catch (_) {
      // Offline or signed out meanwhile: the list stays as it was.
    }
  }

  /// Sets the phone to remind of every coming meeting that has an hour, and
  /// drops the reminders of meetings that were moved or removed.
  Future<void> _setReminders() async {
    final coming = <String, (DateTime, String)>{};
    void add(String id, String day, String? at, String title) {
      if (at == null || at.length < 5) return;
      final start = parseDay(day).add(Duration(hours: int.parse(at.substring(0, 2)), minutes: int.parse(at.substring(3, 5))));
      final ring = start.subtract(reminderLead);
      if (ring.isAfter(DateTime.now())) coming['$id@${ring.toIso8601String()}'] = (ring, title);
    }

    if (_session.isTeacher) {
      for (final meeting in rowsOf(await _session.api.get('/meetings'))) {
        if (meeting['confirmed'] == true) add(meeting['id'] as String, meeting['day'] as String, meeting['at'] as String?, meeting['topic'] as String);
      }
    }
    if (_session.isTeacher || _session.isGuardian) {
      for (final event in rowsOf(await _session.api.get('/events'))) {
        if (event['kind'] == 1) add(event['id'] as String, event['startsOn'] as String, event['at'] as String?, event['title'] as String);
      }
    }

    // Each reminder is kept as "meeting@when it rings".
    final set = _reminders();
    final now = DateTime.now();
    for (final key in set.keys.toList()) {
      if (coming.containsKey(key)) continue;
      final ring = DateTime.parse(key.split('@').last);
      if (ring.isAfter(now)) {
        // Still to ring, but the meeting was moved or removed.
        await _alerts.cancel(set[key]!);
        set.remove(key);
      } else if (now.difference(ring) > const Duration(hours: 3)) {
        // Rang long ago. Until then it is kept, so that the server's copy of the same reminder is not rung again.
        set.remove(key);
      }
    }
    for (final entry in coming.entries) {
      if (set.containsKey(entry.key)) continue;
      final id = alertId(entry.key);
      await _alerts.schedule(id, entry.value.$1, 'بعد نصف ساعة: ${entry.value.$2}', null);
      set[entry.key] = id;
    }
    await _prefs.setString(_remindersKey, jsonEncode(set));
  }

  Future<void> markRead() async {
    if (unread == 0) return;
    unread = 0;
    notifyListeners();
    try {
      await _session.api.post('/notifications/read');
    } catch (_) {
      // The next refresh brings the true count back.
    }
  }

  @override
  void dispose() {
    _timer?.cancel();
    _session.removeListener(_sessionChanged);
    super.dispose();
  }
}

/// Gives the screens the inbox, when the app has one.
class InboxScope extends InheritedNotifier<Inbox> {
  const InboxScope({super.key, required Inbox? inbox, required super.child}) : super(notifier: inbox);

  static Inbox? of(BuildContext context) => context.dependOnInheritedWidgetOfExactType<InboxScope>()?.notifier;
}

(IconData, Color) _look(int kind) => switch (kind) {
      0 => (Icons.campaign_rounded, amber),
      1 => (Icons.celebration_rounded, plum),
      3 => (Icons.alarm_rounded, coral),
      _ => (Icons.groups_rounded, sky),
    };

/// The bell in the top bar, with the count of what has not been seen.
class BellButton extends StatelessWidget {
  const BellButton({super.key});

  @override
  Widget build(BuildContext context) {
    final inbox = InboxScope.of(context);
    if (inbox == null) return const SizedBox.shrink();
    return IconButton(
      tooltip: 'الإشعارات',
      onPressed: () => Navigator.push(context, MaterialPageRoute(builder: (_) => const NotificationsPage())),
      icon: Badge(
        isLabelVisible: inbox.unread > 0,
        label: Text('${inbox.unread}'),
        child: const Icon(Icons.notifications_rounded, color: brandDark),
      ),
    );
  }
}

class NotificationsPage extends StatefulWidget {
  const NotificationsPage({super.key});

  @override
  State<NotificationsPage> createState() => _NotificationsPageState();
}

class _NotificationsPageState extends State<NotificationsPage> {
  // What was unread when the page opened stays marked while it is being read.
  Set<String>? _wasUnread;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final inbox = InboxScope.of(context);
    if (_wasUnread != null || inbox == null) return;
    _wasUnread = {
      for (final item in inbox.items)
        if (item['read'] != true) item['id'] as String,
    };
    inbox.refresh().then((_) => inbox.markRead());
  }

  @override
  Widget build(BuildContext context) {
    final inbox = InboxScope.of(context);
    final items = inbox?.items ?? const <Json>[];
    return Scaffold(
      appBar: AppBar(title: const Text('الإشعارات')),
      body: RefreshIndicator(
        onRefresh: () async => inbox?.refresh(),
        child: PageList(
          children: [
            if (items.isEmpty) const EmptyView('لا إشعارات بعد.', icon: Icons.notifications_none_rounded),
            for (final item in items)
              Builder(builder: (context) {
                final (icon, color) = _look(item['kind'] as int);
                final at = DateTime.parse(item['createdAt'] as String).toLocal();
                final isNew = _wasUnread?.contains(item['id']) ?? false;
                return InfoCard(
                  icon: icon,
                  color: color,
                  title: item['title'] as String,
                  subtitle: '${showDay(isoDay(at))} · ${at.hour.toString().padLeft(2, '0')}:${at.minute.toString().padLeft(2, '0')}',
                  body: item['body'] as String?,
                  trailing: isNew ? const Pill('جديد', color: coral) : null,
                );
              }),
          ],
        ),
      ),
    );
  }
}
