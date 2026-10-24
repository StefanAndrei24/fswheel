import '../domain/release_round.dart';

abstract interface class RoundRepository {
  Future<RoundOverview> getCurrent(String projectId);

  Future<RoundStateSnapshot> getState(String roundId);

  Future<ReleaseRound> create(
    String projectId,
    RoundConfiguration configuration,
  );

  Future<ReleaseRound> update(
    ReleaseRound round,
    RoundConfiguration configuration,
  );

  Future<ReleaseRound> open(ReleaseRound round);

  Future<ReleaseRound> lock(ReleaseRound round);

  Future<ReleaseRound> cancel(ReleaseRound round);

  Future<ReleaseRound> startDraw(ReleaseRound round, String idempotencyKey);
}
