import 'package:flutter_test/flutter_test.dart';
import 'package:wheel/core/network/api_client.dart';
import 'package:wheel/features/session/data/api_session_repository.dart';

void main() {
  test('loads and parses the current user contract', () async {
    final repository = ApiSessionRepository(
      _FakeApiClient(
        const ApiResponse(
          statusCode: 200,
          headers: {},
          body: {
            'id': 'user-1',
            'email': 'user@example.test',
            'displayName': 'Test User',
            'systemRole': 'SystemAdmin',
          },
        ),
      ),
    );

    final user = await repository.getCurrentUser();

    expect(user.id, 'user-1');
    expect(user.email, 'user@example.test');
    expect(user.displayName, 'Test User');
    expect(user.systemRole, 'SystemAdmin');
  });

  test('rejects a malformed current user contract', () async {
    final repository = ApiSessionRepository(
      _FakeApiClient(
        const ApiResponse(statusCode: 200, headers: {}, body: {'id': 'user-1'}),
      ),
    );

    await expectLater(repository.getCurrentUser(), throwsFormatException);
  });
}

class _FakeApiClient implements ApiClient {
  const _FakeApiClient(this.response);

  final ApiResponse response;

  @override
  Future<ApiResponse> get(String path, {Map<String, String>? headers}) async {
    expect(path, '/api/v1/me');
    return response;
  }

  @override
  Future<ApiResponse> delete(String path, {Map<String, String>? headers}) =>
      throw UnimplementedError();

  @override
  Future<ApiResponse> patch(
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) => throw UnimplementedError();

  @override
  Future<ApiResponse> post(
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) => throw UnimplementedError();

  @override
  Future<ApiResponse> put(
    String path, {
    Object? body,
    Map<String, String>? headers,
  }) => throw UnimplementedError();
}
