import 'dart:async';
import 'dart:convert';

import 'package:http/http.dart' as http;

import '../config/app_config.dart';
import '../errors/api_problem.dart';
import 'api_client.dart';

class HttpApiClient implements ApiClient {
  HttpApiClient({
    required this.client,
    required this.config,
    this.timeout = const Duration(seconds: 15),
    this.onUnauthorized,
  });

  final http.Client client;
  final AppConfig config;
  final Duration timeout;
  final void Function()? onUnauthorized;
  String? _csrfToken;

  @override
  Future<ApiResponse> get(String path, {Map<String, String>? headers}) =>
      _send('GET', path, headers: headers);

  @override
  Future<ApiResponse> post(
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) => _send('POST', path, body: body, headers: headers);

  @override
  Future<ApiResponse> put(
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) => _send('PUT', path, body: body, headers: headers);

  @override
  Future<ApiResponse> patch(
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) => _send('PATCH', path, body: body, headers: headers);

  @override
  Future<ApiResponse> delete(String path, {Map<String, String>? headers}) =>
      _send('DELETE', path, headers: headers);

  Future<ApiResponse> _send(
    String method,
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) async {
    final request = http.Request(method, config.resolveApiPath(path));
    request.headers.addAll({
      'Accept': 'application/json',
      if (_csrfToken != null && method != 'GET') 'X-CSRF-TOKEN': _csrfToken!,
      if (body != null) 'Content-Type': 'application/json',
      ...?headers,
    });

    if (body != null) {
      request.body = jsonEncode(body);
    }

    try {
      final streamedResponse = await client.send(request).timeout(timeout);
      final response = await http.Response.fromStream(streamedResponse);
      final responseHeaders = response.headers.map(
        (key, value) => MapEntry(key.toLowerCase(), value),
      );
      _csrfToken = responseHeaders['x-csrf-token'] ?? _csrfToken;
      final decodedBody = _decodeBody(response);

      if (response.statusCode >= 200 && response.statusCode < 300) {
        return ApiResponse(
          statusCode: response.statusCode,
          body: decodedBody,
          headers: Map.unmodifiable(responseHeaders),
        );
      }

      if (response.statusCode == 401 && !path.startsWith('/api/v1/auth/')) {
        onUnauthorized?.call();
      }
      final problemJson = decodedBody is Map<String, dynamic>
          ? decodedBody
          : <String, dynamic>{
              'status': response.statusCode,
              'title': response.reasonPhrase ?? 'Request failed',
            };
      throw ApiException(
        ApiProblem.fromJson(problemJson, fallbackStatus: response.statusCode),
      );
    } on ApiException {
      rethrow;
    } on TimeoutException catch (error) {
      throw ApiNetworkException(error);
    } on http.ClientException catch (error) {
      throw ApiNetworkException(error);
    }
  }

  Object? _decodeBody(http.Response response) {
    if (response.bodyBytes.isEmpty) {
      return null;
    }

    try {
      return jsonDecode(utf8.decode(response.bodyBytes));
    } on FormatException {
      return utf8.decode(response.bodyBytes);
    }
  }
}
