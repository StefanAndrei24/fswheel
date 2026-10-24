import 'dart:async';
import 'dart:math';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/errors/api_problem.dart';
import '../../../core/network/network_providers.dart';
import '../data/api_round_repository.dart';
import '../data/round_repository.dart';
import '../domain/release_round.dart';
import 'round_state.dart';
import '../../submissions/presentation/submission_controller.dart';
import '../../submissions/presentation/participation_controller.dart';

final roundRepositoryProvider = Provider<RoundRepository>((ref) {
  return ApiRoundRepository(ref.watch(apiClientProvider));
});

final roundControllerProvider =
    NotifierProvider.family<RoundController, RoundState, String>(
      RoundController.new,
    );

class RoundController extends Notifier<RoundState> {
  RoundController(this.projectId);

  final String projectId;
  Timer? _completionTimer;
  int _requestVersion = 0;

  @override
  RoundState build() {
    ref.onDispose(() => _completionTimer?.cancel());
    unawaited(Future<void>.microtask(load));
    return const RoundLoading();
  }

  Future<void> load() async {
    final requestVersion = ++_requestVersion;
    state = const RoundLoading();
    try {
      final overview = await ref
          .read(roundRepositoryProvider)
          .getCurrent(projectId);
      if (!ref.mounted || requestVersion != _requestVersion) return;
      state = overview.activeRound == null
          ? RoundEmpty(
              suggestedLetter: overview.suggestedLetter,
              canManage: overview.canManage,
            )
          : RoundData(overview);
      if (overview.activeRound != null) {
        _scheduleCompletionRefresh(overview.activeRound!);
      }
    } on ApiException catch (error) {
      if (!ref.mounted || requestVersion != _requestVersion) return;
      state = error.problem.status == 403 || error.problem.status == 404
          ? const RoundForbidden()
          : RoundFailure(error.problem.title);
    } on ApiNetworkException {
      if (!ref.mounted || requestVersion != _requestVersion) return;
      state = const RoundOffline();
    } on Object {
      if (!ref.mounted || requestVersion != _requestVersion) return;
      state = const RoundFailure('The current round could not be loaded.');
    }
  }

  Future<void> poll() async {
    final version = _requestVersion;
    try {
      final overview = await ref
          .read(roundRepositoryProvider)
          .getCurrent(projectId);
      if (!ref.mounted || version != _requestVersion) return;
      final current = state;
      final previous = current is RoundData
          ? current.overview.activeRound
          : null;
      final next = overview.activeRound;
      if (previous != null &&
          next != null &&
          previous.id == next.id &&
          next.stateVersion < previous.stateVersion) {
        return;
      }
      if (previous?.id == next?.id &&
          previous?.stateVersion == next?.stateVersion &&
          current is RoundData &&
          current.overview.canManage == overview.canManage) {
        return;
      }
      state = next == null
          ? RoundEmpty(
              suggestedLetter: overview.suggestedLetter,
              canManage: overview.canManage,
            )
          : RoundData(overview);
      if (next != null) {
        _scheduleCompletionRefresh(next);
        ref.invalidate(submissionControllerProvider(next.id));
        ref.invalidate(participationControllerProvider(next.id));
      }
    } on ApiException catch (error) {
      if (!ref.mounted) return;
      if (error.problem.status == 403 || error.problem.status == 404) {
        state = const RoundForbidden();
      }
    } on Object {
      // Keep the last snapshot during a temporary interruption; next tick retries.
    }
  }

  Future<RoundMutationResult> create(RoundConfiguration configuration) {
    return _mutate(
      () => ref.read(roundRepositoryProvider).create(projectId, configuration),
      successMessage: 'Draft round created.',
    );
  }

  Future<RoundMutationResult> update(
    ReleaseRound round,
    RoundConfiguration configuration,
  ) {
    return _mutate(
      () => ref.read(roundRepositoryProvider).update(round, configuration),
      successMessage: 'Round configuration saved.',
    );
  }

  Future<RoundMutationResult> open(ReleaseRound round) {
    return _mutate(
      () => ref.read(roundRepositoryProvider).open(round),
      successMessage: 'Round opened.',
    );
  }

  Future<RoundMutationResult> lock(ReleaseRound round) {
    return _mutate(
      () => ref.read(roundRepositoryProvider).lock(round),
      successMessage: 'Round locked.',
    );
  }

  Future<RoundMutationResult> cancel(ReleaseRound round) {
    return _mutate(
      () => ref.read(roundRepositoryProvider).cancel(round),
      successMessage: 'Round cancelled.',
    );
  }

  Future<RoundMutationResult> startDraw(ReleaseRound round) async {
    _requestVersion++;
    try {
      final updated = await ref
          .read(roundRepositoryProvider)
          .startDraw(round, _newIdempotencyKey());
      _replaceRound(updated);
      _scheduleCompletionRefresh(updated);
      return const RoundMutationResult(
        RoundMutationStatus.success,
        'Draw started.',
      );
    } on ApiException catch (error) {
      if (error.problem.code == 'draw.insufficient_candidates') {
        await load();
        return const RoundMutationResult(
          RoundMutationStatus.invalidState,
          'At least two active proposals are required.',
        );
      }
      if (error.problem.code == 'round.concurrency_conflict' ||
          error.problem.code == 'round.invalid_state' ||
          error.problem.code == 'draw.idempotency_in_progress') {
        await load();
        return const RoundMutationResult(
          RoundMutationStatus.conflict,
          'The round changed. The latest state was loaded.',
        );
      }
      return RoundMutationResult(
        RoundMutationStatus.failure,
        error.problem.title,
      );
    } on ApiNetworkException {
      return const RoundMutationResult(
        RoundMutationStatus.failure,
        'The draw could not be started while offline.',
      );
    } on Object {
      return const RoundMutationResult(
        RoundMutationStatus.failure,
        'The draw could not be started.',
      );
    }
  }

  Future<void> refreshState() async {
    final current = state;
    if (current is! RoundData || current.overview.activeRound == null) {
      return;
    }
    try {
      final snapshot = await ref
          .read(roundRepositoryProvider)
          .getState(current.overview.activeRound!.id);
      if (!ref.mounted) return;
      final updated = snapshot.round;
      final latest = state;
      if (latest is RoundData &&
          latest.overview.activeRound?.id == updated.id &&
          updated.stateVersion >= latest.overview.activeRound!.stateVersion) {
        _replaceRound(updated);
        _scheduleCompletionRefresh(updated);
      }
    } on Object {
      if (!ref.mounted) return;
      await load();
    }
  }

  Future<RoundMutationResult> _mutate(
    Future<ReleaseRound> Function() operation, {
    required String successMessage,
  }) async {
    _requestVersion++;
    try {
      await operation();
      await load();
      return RoundMutationResult(RoundMutationStatus.success, successMessage);
    } on ApiException catch (error) {
      if (error.problem.code == 'round.concurrency_conflict' ||
          error.problem.code == 'round.active_exists') {
        await load();
        return const RoundMutationResult(
          RoundMutationStatus.conflict,
          'The round changed. The latest state was loaded.',
        );
      }
      if (error.problem.code == 'round.invalid_state') {
        await load();
        return const RoundMutationResult(
          RoundMutationStatus.invalidState,
          'This action is no longer allowed. The round was refreshed.',
        );
      }

      return RoundMutationResult(
        RoundMutationStatus.failure,
        error.problem.title,
      );
    } on ApiNetworkException {
      return const RoundMutationResult(
        RoundMutationStatus.failure,
        'The change could not be saved while offline.',
      );
    } on Object {
      return const RoundMutationResult(
        RoundMutationStatus.failure,
        'The change could not be saved.',
      );
    }
  }

  void _replaceRound(ReleaseRound round) {
    final current = state;
    if (current is RoundData) {
      state = RoundData(
        RoundOverview(
          activeRound: round,
          suggestedLetter: current.overview.suggestedLetter,
          canManage: current.overview.canManage,
        ),
      );
    }
  }

  void _scheduleCompletionRefresh(ReleaseRound round) {
    _completionTimer?.cancel();
    if (round.status != 'Spinning' || round.spinEndsAtUtc == null) {
      return;
    }
    final remaining = round.spinEndsAtUtc!.toUtc().difference(
      DateTime.now().toUtc(),
    );
    final delay = remaining.isNegative
        ? const Duration(milliseconds: 250)
        : remaining + const Duration(milliseconds: 100);
    _completionTimer = Timer(delay, refreshState);
  }

  static String _newIdempotencyKey() {
    final random = Random.secure();
    return List<int>.generate(
      16,
      (_) => random.nextInt(256),
    ).map((value) => value.toRadixString(16).padLeft(2, '0')).join();
  }
}
