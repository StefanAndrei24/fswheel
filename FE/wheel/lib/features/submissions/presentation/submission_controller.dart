import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/errors/api_problem.dart';
import '../../../core/network/network_providers.dart';
import '../data/api_submission_repository.dart';
import '../data/submission_repository.dart';
import 'submission_state.dart';

final submissionRepositoryProvider = Provider<SubmissionRepository>((ref) {
  return ApiSubmissionRepository(ref.watch(apiClientProvider));
});

final submissionControllerProvider =
    NotifierProvider.family<SubmissionController, SubmissionState, String>(
      SubmissionController.new,
    );

class SubmissionController extends Notifier<SubmissionState> {
  SubmissionController(this.roundId);

  final String roundId;

  @override
  SubmissionState build() {
    unawaited(Future<void>.microtask(load));
    return const SubmissionLoading();
  }

  Future<void> load() async {
    if (!ref.mounted) return;
    state = const SubmissionLoading();
    try {
      final value = await ref
          .read(submissionRepositoryProvider)
          .getOwn(roundId);
      if (!ref.mounted) return;
      state = SubmissionData(value);
    } on ApiException catch (error) {
      if (!ref.mounted) return;
      state = error.problem.status == 403 || error.problem.status == 404
          ? const SubmissionForbidden()
          : SubmissionFailure(error.problem.title);
    } on ApiNetworkException {
      if (!ref.mounted) return;
      state = const SubmissionOffline();
    } on Object {
      if (!ref.mounted) return;
      state = const SubmissionFailure('Your proposal could not be loaded.');
    }
  }

  Future<SubmissionMutationResult> save(
    String proposedName, {
    String? existingSubmissionId,
  }) {
    return _mutate(
      () => ref
          .read(submissionRepositoryProvider)
          .upsert(
            roundId,
            proposedName,
            existingSubmissionId: existingSubmissionId,
          ),
      successMessage: 'Your proposal was saved.',
    );
  }

  Future<SubmissionMutationResult> delete() {
    return _mutate(
      () => ref.read(submissionRepositoryProvider).delete(roundId),
      successMessage: 'Your proposal was deleted.',
    );
  }

  Future<SubmissionMutationResult> _mutate(
    Future<Object?> Function() operation, {
    required String successMessage,
  }) async {
    try {
      await operation();
      await load();
      return SubmissionMutationResult(
        SubmissionMutationStatus.success,
        successMessage,
      );
    } on ApiException catch (error) {
      final code = error.problem.code;
      if (code == 'submission.duplicate_name' ||
          code == 'submission.duplicate_user') {
        await load();
        return const SubmissionMutationResult(
          SubmissionMutationStatus.duplicate,
          'That name is already in use. Choose another release name.',
        );
      }
      if (code == 'submission.invalid_name' ||
          code == 'submission.invalid_letter') {
        return SubmissionMutationResult(
          SubmissionMutationStatus.invalid,
          error.problem.detail ?? error.problem.title,
        );
      }
      if (code == 'round.invalid_state') {
        await load();
        return const SubmissionMutationResult(
          SubmissionMutationStatus.invalidState,
          'The round is no longer open. The latest state was loaded.',
        );
      }

      return SubmissionMutationResult(
        SubmissionMutationStatus.failure,
        error.problem.title,
      );
    } on ApiNetworkException {
      return const SubmissionMutationResult(
        SubmissionMutationStatus.failure,
        'The change could not be saved while offline.',
      );
    } on Object {
      return const SubmissionMutationResult(
        SubmissionMutationStatus.failure,
        'The change could not be saved.',
      );
    }
  }
}
