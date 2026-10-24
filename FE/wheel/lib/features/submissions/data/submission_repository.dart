import '../domain/own_submission.dart';
import '../domain/participation_summary.dart';

abstract interface class SubmissionRepository {
  Future<OwnSubmissionState> getOwn(String roundId);

  Future<OwnSubmission> upsert(
    String roundId,
    String proposedName, {
    String? existingSubmissionId,
  });

  Future<void> delete(String roundId);

  Future<ParticipationSummary> getParticipation(String roundId);
}
