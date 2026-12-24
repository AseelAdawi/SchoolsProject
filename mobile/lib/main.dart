import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'admin.dart';
import 'api.dart';
import 'inbox.dart';
import 'login.dart';
import 'parent.dart';
import 'shell.dart';
import 'teacher.dart';
import 'ui.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  final prefs = await SharedPreferences.getInstance();
  final session = Session(Api(), prefs);
  runApp(
    GhirasApp(session: session, inbox: Inbox(session, prefs, platformAlerts())),
  );
}

class GhirasApp extends StatelessWidget {
  const GhirasApp({super.key, required this.session, this.inbox});
  final Session session;

  /// What the user has been told; without it the app has no bell.
  final Inbox? inbox;

  @override
  Widget build(BuildContext context) => SessionScope(
    session: session,
    child: InboxScope(
      inbox: inbox,
      child: ListenableBuilder(
        listenable: session,
        builder: (context, _) => MaterialApp(
          // Signing in or out starts from a clean first screen, whatever was open.
          key: ValueKey(session.signedIn),
          title: 'مدرستي',
          debugShowCheckedModeBanner: false,
          locale: const Locale('ar'),
          supportedLocales: const [Locale('ar')],
          localizationsDelegates: GlobalMaterialLocalizations.delegates,
          theme: _theme(),
          home: _home(),
        ),
      ),
    ),
  );

  /// Each kind of account gets its own screens.
  Widget _home() {
    if (!session.signedIn) return const LoginPage();
    if (session.isGuardian) return const ParentHome();
    if (session.isAdmin) return const AdminHome();
    if (session.isTeacher) return const TeacherHome();
    return const WebOnlyAccount();
  }

  ThemeData _theme() {
    // The approved identity: bright blue for actions, navy for structure, and
    // green as the learning/progress accent from the new logo.
    final scheme = ColorScheme.fromSeed(
      seedColor: brand,
      primary: brand,
      secondary: leaf,
      tertiary: brandDark,
      surface: Colors.white,
    );
    final rounded = RoundedRectangleBorder(
      borderRadius: BorderRadius.circular(14),
    );
    return ThemeData(
      useMaterial3: true,
      fontFamily: 'Tajawal',
      colorScheme: scheme,
      scaffoldBackgroundColor: ground,
      appBarTheme: const AppBarTheme(
        backgroundColor: ground,
        surfaceTintColor: Colors.transparent,
        titleTextStyle: TextStyle(
          fontFamily: 'Tajawal',
          fontSize: 20,
          fontWeight: FontWeight.w700,
          color: brandDark,
        ),
      ),
      cardTheme: CardThemeData(
        elevation: 0,
        color: Colors.white,
        margin: const EdgeInsets.only(bottom: 10),
        clipBehavior: Clip.antiAlias,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(18)),
      ),
      inputDecorationTheme: InputDecorationTheme(
        filled: true,
        fillColor: Colors.white,
        border: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: BorderSide(color: Colors.blueGrey.shade100),
        ),
        enabledBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: BorderSide(color: Colors.blueGrey.shade100),
        ),
        focusedBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: const BorderSide(color: brand, width: 1.5),
        ),
        floatingLabelStyle: const TextStyle(
          color: brandDark,
          fontWeight: FontWeight.w700,
        ),
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          minimumSize: const Size.fromHeight(52),
          shape: rounded,
          textStyle: const TextStyle(
            fontFamily: 'Tajawal',
            fontSize: 16,
            fontWeight: FontWeight.w700,
          ),
        ),
      ),
      navigationBarTheme: NavigationBarThemeData(
        backgroundColor: Colors.white,
        indicatorColor: leaf.withValues(alpha: .18),
        labelTextStyle: WidgetStateProperty.resolveWith(
          (states) => TextStyle(
            fontFamily: 'Tajawal',
            fontSize: 12.5,
            fontWeight: states.contains(WidgetState.selected)
                ? FontWeight.w700
                : FontWeight.w500,
            color: states.contains(WidgetState.selected)
                ? brand
                : Colors.blueGrey.shade600,
          ),
        ),
      ),
      dividerTheme: DividerThemeData(
        color: brand.withValues(alpha: .12),
        thickness: 1,
      ),
      progressIndicatorTheme: const ProgressIndicatorThemeData(color: leaf),
      textSelectionTheme: const TextSelectionThemeData(
        cursorColor: brand,
        selectionColor: Color(0x33246BE8),
      ),
      floatingActionButtonTheme: const FloatingActionButtonThemeData(
        backgroundColor: brand,
        foregroundColor: Colors.white,
      ),
    );
  }
}
