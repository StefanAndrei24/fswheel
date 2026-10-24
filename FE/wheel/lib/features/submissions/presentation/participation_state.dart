import '../domain/participation_summary.dart';

sealed class ParticipationState {
  const ParticipationState();
}

final class ParticipationLoading extends ParticipationState {
  const ParticipationLoading();
}

final class ParticipationData extends ParticipationState {
  const ParticipationData(this.summary);

  final ParticipationSummary summary;
}

final class ParticipationForbidden extends ParticipationState {
  const ParticipationForbidden();
}

final class ParticipationOffline extends ParticipationState {
  const ParticipationOffline();
}

final class ParticipationFailure extends ParticipationState {
  const ParticipationFailure(this.message);

  final String message;
}
