import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/errors/api_problem.dart';
import '../../../core/network/network_providers.dart';
import '../data/api_session_repository.dart';
import '../data/session_repository.dart';
import 'session_state.dart';
import '../../accounts/presentation/accounts_page.dart';
import '../../members/presentation/invitations_panel.dart';
import '../../product_spaces/presentation/product_spaces_controller.dart';
import '../../rounds/presentation/round_controller.dart';
import '../../members/presentation/members_controller.dart';
import '../../history/presentation/history_controller.dart';
import '../../submissions/presentation/submission_controller.dart';
import '../../submissions/presentation/participation_controller.dart';

final sessionRepositoryProvider = Provider<SessionRepository>((ref) {
  return ApiSessionRepository(ref.watch(apiClientProvider));
});

final sessionControllerProvider =
    NotifierProvider<SessionController, SessionState>(SessionController.new);

class SessionController extends Notifier<SessionState> {
  @override
  SessionState build() {
    unawaited(Future<void>.microtask(load));
    return const SessionLoading();
  }

  Future<void> load() async {
    state = const SessionLoading();
    try {
      final user = await ref.read(sessionRepositoryProvider).getCurrentUser();
      state = SessionAuthenticated(user);
    } on ApiException catch (error) {
      state = switch (error.problem.status) {
        401 => const SessionExpired(),
        403 => const SessionForbidden(),
        _ => SessionFailure(error.problem.title),
      };
    } on ApiNetworkException {
      state = const SessionOffline();
    } on Object {
      state = const SessionFailure('The session profile could not be loaded.');
    }
  }

  Future<String?> login(String username, String password) async {
    try {
      await ref.read(sessionRepositoryProvider).login(username, password);
      final user = await ref.read(sessionRepositoryProvider).getCurrentUser();
      _clearUserData();
      state = SessionAuthenticated(user);
      return null;
    } on ApiException catch (error) {
      return error.problem.status == 401
          ? 'Invalid email or password.'
          : error.problem.status == 429
          ? 'Too many attempts. Try again in a minute.'
          : error.problem.title;
    } on Object {
      return 'Could not sign in. Check the connection and try again.';
    }
  }

  Future<void> logout() async {
    try {
      await ref.read(sessionRepositoryProvider).logout();
      state = const SessionSignedOut();
    } on Object {
      state = const SessionFailure('Sign out failed. Try again.');
    }
  }

  void passwordChanged() {
    state = const SessionSignedOut();
  }

  void expire() {
    state = const SessionExpired();
  }

  void _clearUserData() {
    ref.invalidate(accountsProvider);
    ref.invalidate(invitationsProvider);
    ref.invalidate(productSpacesControllerProvider);
    ref.invalidate(roundControllerProvider);
    ref.invalidate(membersControllerProvider);
    ref.invalidate(historyControllerProvider);
    ref.invalidate(submissionControllerProvider);
    ref.invalidate(participationControllerProvider);
  }
}
