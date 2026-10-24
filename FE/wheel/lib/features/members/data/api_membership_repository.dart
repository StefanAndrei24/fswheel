import '../../../core/network/api_client.dart';
import '../domain/project_membership.dart';
import 'membership_repository.dart';

class ApiMembershipRepository implements MembershipRepository {
  const ApiMembershipRepository(this._apiClient);

  final ApiClient _apiClient;

  @override
  Future<List<ProjectMembership>> list(String projectId) async {
    final response = await _apiClient.get(_collectionPath(projectId));
    final json = _jsonObject(response.body);
    final items = json['items'];
    if (items is! List) {
      throw const FormatException('Invalid membership list contract.');
    }

    return List.unmodifiable(
      items.map(
        (item) => ProjectMembership.fromJson(item as Map<String, dynamic>),
      ),
    );
  }

  @override
  Future<ProjectMembership> add(
    String projectId,
    String email,
    String role,
  ) async {
    final response = await _apiClient.post(
      _collectionPath(projectId),
      body: {'email': email, 'role': role},
    );
    return ProjectMembership.fromJson(_jsonObject(response.body));
  }

  @override
  Future<ProjectMembership> changeRole(
    String projectId,
    String membershipId,
    String role,
  ) async {
    final response = await _apiClient.patch(
      '${_collectionPath(projectId)}/$membershipId',
      body: {'role': role},
    );
    return ProjectMembership.fromJson(_jsonObject(response.body));
  }

  @override
  Future<void> revoke(String projectId, String membershipId) async {
    await _apiClient.delete('${_collectionPath(projectId)}/$membershipId');
  }

  static String _collectionPath(String projectId) =>
      '/api/v1/projects/$projectId/members';

  static Map<String, dynamic> _jsonObject(Object? value) {
    if (value is! Map<String, dynamic>) {
      throw const FormatException('Expected a JSON object from the API.');
    }

    return value;
  }
}
