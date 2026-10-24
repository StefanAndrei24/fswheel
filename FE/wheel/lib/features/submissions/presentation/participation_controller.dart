import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/errors/api_problem.dart';
import '../data/submission_repository.dart';
import 'participation_state.dart';
import 'submission_controller.dart';

final participationControllerProvider =
    NotifierProvider.family<
      ParticipationController,
      ParticipationState,
      String
    >(ParticipationController.new);

class ParticipationController extends Notifier<ParticipationState> {
  ParticipationController(this.roundId);

  final String roundId;

  @override
  ParticipationState build() {
    unawaited(Future<void>.microtask(load));
    return const ParticipationLoading();
  }

  Future<void> load() async {
    if (!ref.mounted) return;
    state = const ParticipationLoading();
    try {
      final summary = await ref
          .read<SubmissionRepository>(submissionRepositoryProvider)
          .getParticipation(roundId);
      if (!ref.mounted) return;
      state = ParticipationData(summary);
    } on ApiException catch (error) {
      if (!ref.mounted) return;
      state = error.problem.status == 403 || error.problem.status == 404
          ? const ParticipationForbidden()
          : ParticipationFailure(error.problem.title);
    } on ApiNetworkException {
      if (!ref.mounted) return;
      state = const ParticipationOffline();
    } on Object {
      if (!ref.mounted) return;
      state = const ParticipationFailure('Participation could not be loaded.');
    }
  }
}
