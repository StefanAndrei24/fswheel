import '../../../core/network/api_client.dart';
import '../domain/own_submission.dart';
import '../domain/participation_summary.dart';
import 'submission_repository.dart';

class ApiSubmissionRepository implements SubmissionRepository {
  const ApiSubmissionRepository(this._apiClient);

  final ApiClient _apiClient;

  @override
  Future<OwnSubmissionState> getOwn(String roundId) async {
    final response = await _apiClient.get('${_roundPath(roundId)}/submission');
    return OwnSubmissionState.fromJson(_jsonObject(response.body));
  }

  @override
  Future<OwnSubmission> upsert(
    String roundId,
    String proposedName, {
    String? existingSubmissionId,
  }) async {
    final response = await _apiClient.put(
      '${_roundPath(roundId)}/submission',
      body: {
        'proposedName': proposedName,
        'existingSubmissionId': existingSubmissionId,
      },
    );
    return OwnSubmission.fromJson(_jsonObject(response.body));
  }

  @override
  Future<void> delete(String roundId) async {
    await _apiClient.delete('${_roundPath(roundId)}/submission');
  }

  @override
  Future<ParticipationSummary> getParticipation(String roundId) async {
    final response = await _apiClient.get(
      '${_roundPath(roundId)}/participation',
    );
    return ParticipationSummary.fromJson(_jsonObject(response.body));
  }

  static String _roundPath(String roundId) => '/api/v1/rounds/$roundId';

  static Map<String, dynamic> _jsonObject(Object? value) {
    if (value is! Map<String, dynamic>) {
      throw const FormatException('Expected a JSON object from the API.');
    }
    return value;
  }
}
