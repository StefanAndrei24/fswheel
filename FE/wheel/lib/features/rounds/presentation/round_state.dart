import '../domain/release_round.dart';

sealed class RoundState {
  const RoundState();
}

final class RoundLoading extends RoundState {
  const RoundLoading();
}

final class RoundEmpty extends RoundState {
  const RoundEmpty({required this.suggestedLetter, required this.canManage});

  final String? suggestedLetter;
  final bool canManage;
}

final class RoundData extends RoundState {
  const RoundData(this.overview);

  final RoundOverview overview;
}

final class RoundForbidden extends RoundState {
  const RoundForbidden();
}

final class RoundOffline extends RoundState {
  const RoundOffline();
}

final class RoundFailure extends RoundState {
  const RoundFailure(this.message);

  final String message;
}

enum RoundMutationStatus { success, conflict, invalidState, failure }

final class RoundMutationResult {
  const RoundMutationResult(this.status, this.message);

  final RoundMutationStatus status;
  final String message;
}
