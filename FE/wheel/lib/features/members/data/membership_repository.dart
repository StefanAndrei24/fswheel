import '../domain/project_membership.dart';

abstract interface class MembershipRepository {
  Future<List<ProjectMembership>> list(String projectId);

  Future<ProjectMembership> add(String projectId, String email, String role);

  Future<ProjectMembership> changeRole(
    String projectId,
    String membershipId,
    String role,
  );

  Future<void> revoke(String projectId, String membershipId);
}
