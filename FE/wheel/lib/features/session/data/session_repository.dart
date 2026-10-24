import '../domain/session_user.dart';

abstract interface class SessionRepository {
  Future<SessionUser> getCurrentUser();
  Future<void> login(String username, String password);
  Future<void> logout();
}
