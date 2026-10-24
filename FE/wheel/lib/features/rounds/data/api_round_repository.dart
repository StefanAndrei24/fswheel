import '../../../core/network/api_client.dart';
import '../domain/release_round.dart';
import 'round_repository.dart';

class ApiRoundRepository implements RoundRepository {
  const ApiRoundRepository(this._apiClient);

  final ApiClient _apiClient;

  @override
  Future<RoundOverview> getCurrent(String projectId) async {
    final response = await _apiClient.get(
      '/api/v1/projects/$projectId/rounds/current',
    );
    return RoundOverview.fromJson(_jsonObject(response.body));
  }

  @override
  Future<RoundStateSnapshot> getState(String roundId) async {
    final response = await _apiClient.get('/api/v1/rounds/$roundId/state');
    return RoundStateSnapshot.fromJson(_jsonObject(response.body));
  }

  @override
  Future<ReleaseRound> create(
    String projectId,
    RoundConfiguration configuration,
  ) async {
    final response = await _apiClient.post(
      '/api/v1/projects/$projectId/rounds',
      body: configuration.toJson(),
    );
    return ReleaseRound.fromJson(_jsonObject(response.body));
  }

  @override
  Future<ReleaseRound> update(
    ReleaseRound round,
    RoundConfiguration configuration,
  ) async {
    final response = await _apiClient.patch(
      '/api/v1/rounds/${round.id}',
      body: configuration.toJson(),
      headers: {'If-Match': round.etag},
    );
    return ReleaseRound.fromJson(_jsonObject(response.body));
  }

  @override
  Future<ReleaseRound> open(ReleaseRound round) => _transition(round, 'open');

  @override
  Future<ReleaseRound> lock(ReleaseRound round) => _transition(round, 'lock');

  @override
  Future<ReleaseRound> cancel(ReleaseRound round) =>
      _transition(round, 'cancel');

  @override
  Future<ReleaseRound> startDraw(
    ReleaseRound round,
    String idempotencyKey,
  ) async {
    final response = await _apiClient.post(
      '/api/v1/rounds/${round.id}/draw',
      headers: {'If-Match': round.etag, 'Idempotency-Key': idempotencyKey},
    );
    return ReleaseRound.fromJson(_jsonObject(response.body));
  }

  Future<ReleaseRound> _transition(ReleaseRound round, String action) async {
    final response = await _apiClient.post(
      '/api/v1/rounds/${round.id}/$action',
      headers: {'If-Match': round.etag},
    );
    return ReleaseRound.fromJson(_jsonObject(response.body));
  }

  static Map<String, dynamic> _jsonObject(Object? value) {
    if (value is! Map<String, dynamic>) {
      throw const FormatException('Expected a JSON object from the API.');
    }
    return value;
  }
}
