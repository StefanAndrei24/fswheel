abstract interface class ApiClient {
  Future<ApiResponse> get(String path, {Map<String, String>? headers});

  Future<ApiResponse> post(
    String path, {
    Object? body,
    Map<String, String>? headers,
  });

  Future<ApiResponse> put(
    String path, {
    Object? body,
    Map<String, String>? headers,
  });

  Future<ApiResponse> patch(
    String path, {
    Object? body,
    Map<String, String>? headers,
  });

  Future<ApiResponse> delete(String path, {Map<String, String>? headers});
}

class ApiResponse {
  const ApiResponse({
    required this.statusCode,
    required this.headers,
    this.body,
  });

  final int statusCode;
  final Object? body;
  final Map<String, String> headers;

  String? get etag {
    for (final entry in headers.entries) {
      if (entry.key.toLowerCase() == 'etag') {
        return entry.value;
      }
    }

    return null;
  }
}
