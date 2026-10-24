class ApiProblem {
  const ApiProblem({
    required this.status,
    required this.title,
    this.type,
    this.detail,
    this.instance,
    this.code,
    this.traceId,
    this.extensions = const {},
  });

  factory ApiProblem.fromJson(
    Map<String, dynamic> json, {
    required int fallbackStatus,
  }) {
    const knownKeys = {
      'type',
      'title',
      'status',
      'detail',
      'instance',
      'code',
      'traceId',
    };

    return ApiProblem(
      status: json['status'] is int ? json['status'] as int : fallbackStatus,
      title: json['title'] as String? ?? 'Request failed',
      type: json['type'] as String?,
      detail: json['detail'] as String?,
      instance: json['instance'] as String?,
      code: json['code'] as String?,
      traceId: json['traceId'] as String?,
      extensions: Map.unmodifiable(
        Map.of(json)..removeWhere((key, value) => knownKeys.contains(key)),
      ),
    );
  }

  final int status;
  final String title;
  final String? type;
  final String? detail;
  final String? instance;
  final String? code;
  final String? traceId;
  final Map<String, dynamic> extensions;
}

class ApiException implements Exception {
  const ApiException(this.problem);

  final ApiProblem problem;

  @override
  String toString() => 'ApiException(${problem.status}, ${problem.title})';
}

class ApiNetworkException implements Exception {
  const ApiNetworkException([this.cause]);

  final Object? cause;

  @override
  String toString() => 'ApiNetworkException($cause)';
}
