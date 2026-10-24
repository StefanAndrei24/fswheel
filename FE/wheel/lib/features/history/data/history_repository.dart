import '../domain/project_history.dart';

abstract interface class HistoryRepository {
  Future<ProjectHistoryPage> getPage(
    String projectId, {
    required int page,
    required int pageSize,
  });
}
