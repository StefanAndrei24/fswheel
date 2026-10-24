import '../domain/own_submission.dart';

sealed class SubmissionState {
  const SubmissionState();
}

final class SubmissionLoading extends SubmissionState {
  const SubmissionLoading();
}

final class SubmissionData extends SubmissionState {
  const SubmissionData(this.value);

  final OwnSubmissionState value;
}

final class SubmissionForbidden extends SubmissionState {
  const SubmissionForbidden();
}

final class SubmissionOffline extends SubmissionState {
  const SubmissionOffline();
}

final class SubmissionFailure extends SubmissionState {
  const SubmissionFailure(this.message);

  final String message;
}

enum SubmissionMutationStatus {
  success,
  duplicate,
  invalid,
  invalidState,
  failure,
}

class SubmissionMutationResult {
  const SubmissionMutationResult(this.status, this.message);

  final SubmissionMutationStatus status;
  final String message;
}
