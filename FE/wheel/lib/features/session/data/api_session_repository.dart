import '../../../core/network/api_client.dart';
import '../domain/session_user.dart';
import 'session_repository.dart';

class ApiSessionRepository implements SessionRepository {
  const ApiSessionRepository(this._apiClient);

  final ApiClient _apiClient;

  @override
  Future<void> login(String username, String password) async {
    final csrf = await _apiClient.get('/api/v1/auth/csrf');
    await _apiClient.post(
      '/api/v1/auth/login',
      body: {'email': username.trim(), 'password': password},
      headers: {'X-CSRF-TOKEN': (csrf.body as Map)['token'] as String},
    );
  }

  @override
  Future<void> logout() async {
    final csrf = await _apiClient.get('/api/v1/auth/csrf');
    await _apiClient.post(
      '/api/v1/auth/logout',
      headers: {'X-CSRF-TOKEN': (csrf.body as Map)['token'] as String},
    );
  }

  @override
  Future<SessionUser> getCurrentUser() async {
    final response = await _apiClient.get('/api/v1/me');
    final body = response.body;
    if (body is! Map) {
      throw const FormatException('Session profile must be a JSON object.');
    }

    return SessionUser.fromJson(
      body.map((key, value) => MapEntry(key.toString(), value)),
    );
  }
}
