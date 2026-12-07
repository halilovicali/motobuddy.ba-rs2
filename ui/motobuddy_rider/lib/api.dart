import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;

typedef Json = Map<String, dynamic>;

class Api {
  final _client = http.Client();
  String? token;

  String get baseUrl {
    const configured = String.fromEnvironment('API_BASE_URL');
    if (configured.isNotEmpty)
      return configured.replaceFirst(RegExp(r'/$'), '');
    if (!kIsWeb && defaultTargetPlatform == TargetPlatform.android) {
      return 'http://10.0.2.2:5130';
    }
    return 'http://localhost:5130';
  }

  Future<dynamic> request(
    String path, {
    String method = 'GET',
    Json? body,
  }) async {
    final request = http.Request(method, Uri.parse('$baseUrl/api/$path'));
    if (token != null) request.headers['Authorization'] = 'Bearer $token';
    if (body != null) {
      request.headers['Content-Type'] = 'application/json';
      request.body = jsonEncode(body);
    }
    try {
      final response = await _client
          .send(request)
          .then(http.Response.fromStream)
          .timeout(const Duration(seconds: 20));
      final dynamic result = response.bodyBytes.isEmpty
          ? null
          : (response.headers['content-type'] ?? '').startsWith('text/csv') ||
                (response.headers['content-type'] ?? '').startsWith(
                  'application/gpx+xml',
                )
          ? utf8.decode(response.bodyBytes)
          : jsonDecode(utf8.decode(response.bodyBytes));
      if (response.statusCode >= 400) {
        final errors = result is Map ? result['errors'] : null;
        final detail = result is Map
            ? result['detail'] ?? result['title']
            : null;
        throw ApiError(
          errors is Map && errors.isNotEmpty
              ? (errors.values.first as List).first.toString()
              : detail?.toString() ??
                    'Request failed (${response.statusCode}).',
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
  ApiError(this.message);
  final String message;
  @override
  String toString() => message;
}
