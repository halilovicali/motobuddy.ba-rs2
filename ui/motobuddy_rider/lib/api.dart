import 'dart:convert';
import 'dart:typed_data';

import 'package:flutter/foundation.dart' show VoidCallback;
import 'package:http/http.dart' as http;
import 'package:http_parser/http_parser.dart';

typedef Json = Map<String, dynamic>;

class Api {
  final _client = http.Client();
  String? token;
  VoidCallback? onSignedOut;

  String get baseUrl {
    const configured = String.fromEnvironment('API_BASE_URL');
    if (configured.isEmpty) {
      throw ApiError(
        'Set API_BASE_URL with --dart-define when running or building MotoBuddy.',
      );
    }
    return configured.replaceFirst(RegExp(r'/$'), '');
  }

  Future<dynamic> request(String path, {String method = 'GET', Json? body}) {
    final request = http.Request(method, Uri.parse('$baseUrl/api/$path'));
    if (body != null) {
      request.headers['Content-Type'] = 'application/json';
      request.body = jsonEncode(body);
    }
    return _send(request);
  }

  Future<dynamic> uploadPhoto(
    String path,
    Uint8List bytes,
    String mimeType, {
    String method = 'POST',
    Map<String, String> fields = const {},
  }) {
    final request =
        http.MultipartRequest(method, Uri.parse('$baseUrl/api/$path'))
          ..fields.addAll(fields)
          ..files.add(
            http.MultipartFile.fromBytes(
              'photo',
              bytes,
              filename: mimeType == 'image/png' ? 'upload.png' : 'upload.jpg',
              contentType: MediaType.parse(mimeType),
            ),
          );
    return _send(request);
  }

  Future<dynamic> _send(http.BaseRequest request) async {
    final session = token;
    if (session != null) request.headers['Authorization'] = 'Bearer $session';
    try {
      final response = await _client
          .send(request)
          .then(http.Response.fromStream)
          .timeout(const Duration(seconds: 20));
      final contentType = response.headers['content-type'] ?? '';
      final dynamic result = response.bodyBytes.isEmpty
          ? null
          : contentType.startsWith('application/pdf') ||
                contentType.startsWith('image/')
          ? response.bodyBytes
          : contentType.startsWith('text/csv') ||
                contentType.startsWith('application/gpx+xml')
          ? utf8.decode(response.bodyBytes)
          : jsonDecode(utf8.decode(response.bodyBytes));
      if (response.statusCode >= 400) {
        if (response.statusCode == 401 && session != null && session == token) {
          expireSession();
        }
        final errors = result is Map ? result['errors'] : null;
        final fieldErrors = <String, String>{
          if (errors is Map)
            for (final entry in errors.entries)
              if (entry.value case final List messages when messages.isNotEmpty)
                entry.key.toString().split('.').last.toLowerCase(): messages
                    .first
                    .toString(),
        };
        final detail = result is Map
            ? result['detail'] ?? result['title']
            : null;
        throw ApiError(
          fieldErrors.isNotEmpty
              ? fieldErrors.values.first
              : detail?.toString() ??
                    'Request failed (${response.statusCode}).',
          fieldErrors: fieldErrors,
        );
      }
      return result;
    } on ApiError {
      rethrow;
    } on Exception {
      throw ApiError('Could not read the response from $baseUrl.');
    }
  }

  Future<Json> object(String path, {String method = 'GET', Json? body}) async =>
      await request(path, method: method, body: body) as Json;

  Future<Uint8List> image(String path) async =>
      await request(path) as Uint8List;

  Future<Json> ticket(String path) async {
    final ticket = await object('$path?page=1&pageSize=50');
    final replies = (ticket['replies'] as List).cast<Json>().toList();
    for (var page = 2; replies.length < (ticket['total'] as int); page++) {
      final next = await object('$path?page=$page&pageSize=50');
      final batch = (next['replies'] as List).cast<Json>();
      if (batch.isEmpty) break;
      replies.addAll(batch);
    }
    return {...ticket, 'replies': replies};
  }

  Future<void> signOut() async {
    if (token == null) return;
    await request('accounts/logout', method: 'POST');
    expireSession();
  }

  void expireSession() {
    token = null;
    onSignedOut?.call();
  }

  Future<List<Json>> page(String path) async {
    final uri = Uri.parse(path);
    final items = <Json>[];
    for (var page = 1; ; page++) {
      final url = uri.replace(
        queryParameters: {
          ...uri.queryParameters,
          'page': '$page',
          'pageSize': '50',
        },
      );
      final result = await object(url.toString());
      final batch = (result['items'] as List).cast<Json>();
      items.addAll(batch);
      if (batch.isEmpty || items.length >= (result['total'] as int))
        return items;
    }
  }

  void close() => _client.close();
}

class ApiError implements Exception {
  ApiError(this.message, {this.fieldErrors = const {}});
  final String message;
  final Map<String, String> fieldErrors;
  @override
  String toString() => message;
}
