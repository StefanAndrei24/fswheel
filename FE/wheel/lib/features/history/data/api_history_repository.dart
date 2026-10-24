import '../../../core/network/api_client.dart';
import '../domain/project_history.dart';
import 'history_repository.dart';

class ApiHistoryRepository implements HistoryRepository {
  const ApiHistoryRepository(this._apiClient);
  final ApiClient _apiClient;

  @override
  Future<ProjectHistoryPage> getPage(
    String projectId, {
    required int page,
    required int pageSize,
  }) async {
    final response = await _apiClient.get(
      '/api/v1/projects/$projectId/history?page=$page&pageSize=$pageSize',
    );
    final body = response.body;
    if (body is! Map<String, dynamic>) {
      throw const FormatException('Expected a history JSON object.');
    }
    return ProjectHistoryPage.fromJson(body);
  }
}
