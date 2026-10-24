import '../domain/session_user.dart';

sealed class SessionState {
  const SessionState();
}

final class SessionLoading extends SessionState {
  const SessionLoading();
}

final class SessionAuthenticated extends SessionState {
  const SessionAuthenticated(this.user);

  final SessionUser user;
}

final class SessionExpired extends SessionState {
  const SessionExpired();
}

final class SessionForbidden extends SessionState {
  const SessionForbidden();
}

final class SessionOffline extends SessionState {
  const SessionOffline();
}

final class SessionFailure extends SessionState {
  const SessionFailure(this.message);

  final String message;
}

final class SessionSignedOut extends SessionState {
  const SessionSignedOut();
}
