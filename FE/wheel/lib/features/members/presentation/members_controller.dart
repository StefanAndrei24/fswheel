import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/errors/api_problem.dart';
import '../../../core/network/network_providers.dart';
import '../data/api_membership_repository.dart';
import '../data/membership_repository.dart';
import '../domain/project_membership.dart';
import 'members_state.dart';

final membershipRepositoryProvider = Provider<MembershipRepository>((ref) {
  return ApiMembershipRepository(ref.watch(apiClientProvider));
});

final membersControllerProvider =
    NotifierProvider.family<MembersController, MembersState, String>(
      MembersController.new,
    );

class MembersController extends Notifier<MembersState> {
  MembersController(this.projectId);

  final String projectId;

  @override
  MembersState build() {
    unawaited(Future<void>.microtask(load));
    return const MembersLoading();
  }

  Future<void> load() async {
    if (!ref.mounted) return;
    state = const MembersLoading();
    try {
      final items = await ref
          .read(membershipRepositoryProvider)
          .list(projectId);
      if (!ref.mounted) return;
      state = items.isEmpty ? const MembersEmpty() : MembersData(items);
    } on ApiException catch (error) {
      if (!ref.mounted) return;
      state = error.problem.status == 403 || error.problem.status == 404
          ? const MembersForbidden()
          : MembersFailure(error.problem.title);
    } on ApiNetworkException {
      if (!ref.mounted) return;
      state = const MembersOffline();
    } on Object {
      if (!ref.mounted) return;
      state = const MembersFailure('Members could not be loaded.');
    }
  }

  Future<MembershipMutationResult> add(String email, String role) {
    return _mutate(
      () => ref.read(membershipRepositoryProvider).add(projectId, email, role),
      successMessage: 'Invitation added.',
    );
  }

  Future<MembershipMutationResult> changeRole(
    ProjectMembership membership,
    String role,
  ) {
    return _mutate(
      () => ref
          .read(membershipRepositoryProvider)
          .changeRole(projectId, membership.id, role),
      successMessage: 'Role updated.',
    );
  }

  Future<MembershipMutationResult> revoke(ProjectMembership membership) {
    return _mutate(() async {
      await ref
          .read(membershipRepositoryProvider)
          .revoke(projectId, membership.id);
      return membership;
    }, successMessage: 'Membership revoked.');
  }

  Future<MembershipMutationResult> _mutate(
    Future<ProjectMembership> Function() operation, {
    required String successMessage,
  }) async {
    try {
      await operation();
      await load();
      return MembershipMutationResult(
        MembershipMutationStatus.success,
        successMessage,
      );
    } on ApiException catch (error) {
      if (error.problem.code == 'membership.duplicate') {
        await load();
        return const MembershipMutationResult(
          MembershipMutationStatus.duplicate,
          'This email already has an active or pending membership.',
        );
      }

      return MembershipMutationResult(
        MembershipMutationStatus.failure,
        error.problem.title,
      );
    } on ApiNetworkException {
      return const MembershipMutationResult(
        MembershipMutationStatus.failure,
        'The change could not be saved while offline.',
      );
    } on Object {
      return const MembershipMutationResult(
        MembershipMutationStatus.failure,
        'The change could not be saved.',
      );
    }
  }
}
