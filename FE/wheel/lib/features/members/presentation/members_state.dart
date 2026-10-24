import '../domain/project_membership.dart';

sealed class MembersState {
  const MembersState();
}

final class MembersLoading extends MembersState {
  const MembersLoading();
}

final class MembersEmpty extends MembersState {
  const MembersEmpty();
}

final class MembersData extends MembersState {
  const MembersData(this.items);

  final List<ProjectMembership> items;
}

final class MembersForbidden extends MembersState {
  const MembersForbidden();
}

final class MembersOffline extends MembersState {
  const MembersOffline();
}

final class MembersFailure extends MembersState {
  const MembersFailure(this.message);

  final String message;
}

enum MembershipMutationStatus { success, duplicate, failure }

final class MembershipMutationResult {
  const MembershipMutationResult(this.status, this.message);

  final MembershipMutationStatus status;
  final String message;
}
