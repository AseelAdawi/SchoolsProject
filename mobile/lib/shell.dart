import 'package:flutter/material.dart';

import 'inbox.dart';
import 'ui.dart';

/// One destination in the bar at the bottom.
class TabSpec {
  const TabSpec({required this.label, required this.title, required this.icon, required this.builder});
  final String label;
  final String title;
  final IconData icon;
  final WidgetBuilder builder;
}

/// The frame every account lives in: the title on top, the destinations at the
/// bottom, and the account menu. Opening a tab loads it afresh.
class Shell extends StatefulWidget {
  const Shell({super.key, required this.tabs, this.top});
  final List<TabSpec> tabs;

  /// Shown above every tab, e.g. the parent's choice of child.
  final Widget? top;

  @override
  State<Shell> createState() => _ShellState();
}

class _ShellState extends State<Shell> {
  int _index = 0;

  @override
  Widget build(BuildContext context) {
    final tab = widget.tabs[_index];
    return Scaffold(
      appBar: AppBar(
        titleSpacing: 16,
        title: Row(
          children: [
            ClipRRect(borderRadius: BorderRadius.circular(9), child: const Art('logo', height: 32)),
            const SizedBox(width: 10),
            Expanded(child: Text(tab.title, overflow: TextOverflow.ellipsis)),
          ],
        ),
        actions: const [BellButton(), AccountButton(), SizedBox(width: 8)],
      ),
      body: Column(
        children: [
          if (widget.top != null) widget.top!,
          Expanded(child: KeyedSubtree(key: ValueKey(_index), child: tab.builder(context))),
        ],
      ),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _index,
        onDestinationSelected: (index) => setState(() => _index = index),
        destinations: [
          for (final tab in widget.tabs) NavigationDestination(icon: Icon(tab.icon), label: tab.label),
        ],
      ),
    );
  }
}

/// Who is signed in, and the way out.
class AccountButton extends StatelessWidget {
  const AccountButton({super.key});

  @override
  Widget build(BuildContext context) {
    final session = context.session;
    return PopupMenuButton<String>(
      tooltip: 'الحساب',
      icon: const CircleAvatar(radius: 17, backgroundColor: brand, child: Icon(Icons.person_rounded, color: Colors.white, size: 21)),
      onSelected: (_) => session.signOut(),
      itemBuilder: (context) => [
        PopupMenuItem(enabled: false, child: Text(session.name, style: const TextStyle(color: brandDark, fontWeight: FontWeight.w700))),
        const PopupMenuItem(
          value: 'out',
          child: Row(children: [Icon(Icons.logout_rounded, size: 20), SizedBox(width: 10), Text('تسجيل الخروج')]),
        ),
      ],
    );
  }
}

/// A screen opened from another, with its title and a way back.
class SubPage extends StatelessWidget {
  const SubPage({super.key, required this.title, required this.child});
  final String title;
  final Widget child;

  static Future<T?> open<T>(BuildContext context, String title, Widget child) =>
      Navigator.push<T>(context, MaterialPageRoute(builder: (_) => SubPage(title: title, child: child)));

  @override
  Widget build(BuildContext context) => Scaffold(appBar: AppBar(title: Text(title)), body: child);
}

/// For an account that has nothing in the app, such as the platform owner's.
class WebOnlyAccount extends StatelessWidget {
  const WebOnlyAccount({super.key});

  @override
  Widget build(BuildContext context) => Scaffold(
        body: Center(
          child: Padding(
            padding: const EdgeInsets.all(32),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                const EmptyView('هذا الحساب يُستخدم من لوحة الويب فقط.', art: 'classroom'),
                FilledButton.tonal(onPressed: context.session.signOut, child: const Text('تسجيل الخروج')),
              ],
            ),
          ),
        ),
      );
}
