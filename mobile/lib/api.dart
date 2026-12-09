import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;
import 'package:shared_preferences/shared_preferences.dart';

/// Where the school's server is. Set at build time:
/// `--dart-define=API_BASE_URL=https://...`.
const apiBase = String.fromEnvironment('API_BASE_URL', defaultValue: 'http://localhost:5072');

/// Something the server refused or that could not reach it, in words for the user.
class ApiException implements Exception {
  ApiException(this.message, [this.status]);
  final String message;
  final int? status;

  @override
  String toString() => message;
}

/// Talks to the server's `/api` with the signed-in user's token.
class Api {
  Api({http.Client? client}) : _client = client ?? http.Client();

  final http.Client _client;
  String? token;

  /// Called when the server no longer accepts the token.
  VoidCallback? onSignedOut;

  Future<dynamic> get(String path) => _send('GET', path);
  Future<dynamic> post(String path, [Object? body]) => _send('POST', path, body);
  Future<dynamic> put(String path, Object body) => _send('PUT', path, body);
  Future<dynamic> delete(String path) => _send('DELETE', path);

  Future<dynamic> _send(String method, String path, [Object? body]) async {
    final request = http.Request(method, Uri.parse('$apiBase/api$path'));
    request.headers['Accept'] = 'application/json';
    if (token != null) request.headers['Authorization'] = 'Bearer $token';
    if (body != null) {
      request.headers['Content-Type'] = 'application/json';
      request.body = jsonEncode(body);
    }

    http.Response response;
    try {
      response = await http.Response.fromStream(await _client.send(request).timeout(const Duration(seconds: 20)));
    } catch (_) {
      throw ApiException('تعذر الاتصال بالخادم. تحقق من الإنترنت وحاول مرة أخرى.');
    }

    final text = utf8.decode(response.bodyBytes);
    if (response.statusCode >= 200 && response.statusCode < 300) {
      return text.isEmpty ? null : jsonDecode(text);
    }
    if (response.statusCode == 401 && path != '/auth/login') {
      onSignedOut?.call();
      throw ApiException('انتهت الجلسة. سجّل الدخول من جديد.', 401);
    }
    String? message;
    try {
      message = (jsonDecode(text) as Map)['error'] as String?;
    } catch (_) {
      // Not every refusal comes with words; the status below speaks for those.
    }
    throw ApiException(
      message ??
          switch (response.statusCode) {
            401 => 'البريد الإلكتروني أو كلمة المرور غير صحيحة.',
            403 => 'هذا غير متاح لحسابك.',
            404 => 'غير موجود.',
            _ => 'حدث خطأ غير متوقع. حاول مرة أخرى.',
          },
      response.statusCode,
    );
  }
}

/// Who is signed in, kept between launches.
class Session extends ChangeNotifier {
  Session(this.api, this._prefs) {
    api.onSignedOut = signOut;
    final saved = _prefs.getString(_userKey);
    api.token = _prefs.getString(_tokenKey);
    if (saved != null && api.token != null) user = jsonDecode(saved) as Map<String, dynamic>;
  }

  static const _tokenKey = 'token';
  static const _userKey = 'user';

  final Api api;
  final SharedPreferences _prefs;
  Map<String, dynamic>? user;

  bool get signedIn => user != null;
  String get name => (user?['name'] as String?) ?? '';
  List<String> get roles => ((user?['roles'] as List?) ?? const []).cast<String>();
  bool get isAdmin => roles.contains('SchoolAdmin');
  bool get isTeacher => roles.contains('Teacher');
  bool get isGuardian => roles.contains('Guardian');

  Future<void> signIn(String email, String password) async {
    final result = await api.post('/auth/login', {'email': email.trim(), 'password': password}) as Map<String, dynamic>;
    api.token = result['token'] as String;
    user = result['user'] as Map<String, dynamic>;
    await _prefs.setString(_tokenKey, api.token!);
    await _prefs.setString(_userKey, jsonEncode(user));
    notifyListeners();
  }

  void signOut() {
    if (user == null && api.token == null) return;
    user = null;
    api.token = null;
    _prefs.remove(_tokenKey);
    _prefs.remove(_userKey);
    notifyListeners();
  }
}
