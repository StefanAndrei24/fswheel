import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:wheel/core/errors/api_problem.dart';
import 'package:wheel/features/rounds/domain/release_round.dart';
import 'package:wheel/features/submissions/data/submission_repository.dart';
import 'package:wheel/features/submissions/domain/own_submission.dart';
import 'package:wheel/features/submissions/domain/participation_summary.dart';
import 'package:wheel/features/submissions/presentation/participation_panel.dart';
import 'package:wheel/features/submissions/presentation/submission_controller.dart';
import 'package:wheel/features/submissions/presentation/submission_panel.dart';
import 'package:wheel/features/submissions/presentation/submission_state.dart';

void main() {
  test(
    'validates grapheme length, allowed characters, and required letter',
    () {
      expect(validateSubmissionName('A', 'A'), isNotNull);
      expect(validateSubmissionName('Beta', 'A'), contains('start with A'));
      expect(validateSubmissionName('A release!', 'A'), contains('letters'));
      expect(validateSubmissionName("Aurora d'Artagnan", 'A'), isNull);
      expect(validateSubmissionName('Áurea', 'A'), contains('start with A'));
    },
  );

  testWidgets('member can create, edit, and delete an own proposal', (
    tester,
  ) async {
    final repository = _MemorySubmissionRepository();
    await tester.pumpWidget(_app(repository, SubmissionPanel(round: _round())));
    await tester.pumpAndSettle();

    expect(find.text('You have not proposed a release name yet.'), findsOne);
    await tester.tap(find.byKey(const ValueKey('edit-submission')));
    await tester.pumpAndSettle();
    await tester.enterText(
      find.byKey(const ValueKey('submission-name')),
      '  Aurora   North  ',
    );
    await tester.tap(find.byKey(const ValueKey('save-submission')));
    await tester.pumpAndSettle();

    expect(repository.savedNames, ['Aurora North']);
    expect(find.text('Aurora North'), findsOneWidget);

    await tester.tap(find.byKey(const ValueKey('edit-submission')));
    await tester.pumpAndSettle();
    await tester.enterText(
      find.byKey(const ValueKey('submission-name')),
      'Atlas',
    );
    await tester.tap(find.byKey(const ValueKey('save-submission')));
    await tester.pumpAndSettle();

    expect(repository.savedNames, ['Aurora North', 'Atlas']);
    expect(repository.existingSubmissionIds, [null, 'submission-1']);
    expect(find.text('Atlas'), findsOneWidget);

    await tester.tap(find.byKey(const ValueKey('delete-submission')));
    await tester.pumpAndSettle();
    expect(find.text('Delete your proposal?'), findsOneWidget);
    await tester.tap(find.byKey(const ValueKey('confirm-delete-submission')));
    await tester.pumpAndSettle();

    expect(repository.deleteCalls, 1);
    expect(find.text('You have not proposed a release name yet.'), findsOne);
  });

  testWidgets('locked round shows own proposal read-only', (tester) async {
    final repository = _MemorySubmissionRepository(
      canSubmit: false,
      readOnlyReason: 'The round is locked; your proposal is read-only.',
      submission: _submission('Aurora'),
    );
    await tester.pumpWidget(
      _app(repository, SubmissionPanel(round: _round(status: 'Locked'))),
    );
    await tester.pumpAndSettle();

    expect(find.text('Aurora'), findsOneWidget);
    expect(find.byKey(const ValueKey('submission-read-only-reason')), findsOne);
    expect(find.byKey(const ValueKey('edit-submission')), findsNothing);
    expect(find.byKey(const ValueKey('delete-submission')), findsNothing);
  });

  testWidgets('manager sees participation status but no proposal names', (
    tester,
  ) async {
    final repository = _MemorySubmissionRepository(
      submission: _submission('Secret Aurora'),
      participation: const ParticipationSummary(
        roundId: 'round-1',
        candidateCount: 1,
        submittedCount: 1,
        eligibleCount: 2,
        participants: [
          ParticipationEntry(
            userId: 'user-1',
            displayName: 'Ada Lovelace',
            email: 'ada@example.test',
            role: 'Member',
            hasSubmitted: true,
          ),
          ParticipationEntry(
            userId: 'user-2',
            displayName: 'Grace Hopper',
            email: 'grace@example.test',
            role: 'Manager',
            hasSubmitted: false,
          ),
        ],
      ),
    );
    await tester.pumpWidget(
      _app(repository, const ParticipationPanel(roundId: 'round-1')),
    );
    await tester.pumpAndSettle();

    expect(find.text('1/2'), findsOneWidget);
    expect(find.text('Submitted'), findsOneWidget);
    expect(find.text('Waiting'), findsOneWidget);
    expect(find.text('Secret Aurora'), findsNothing);
  });

  test('duplicate conflict refreshes own authoritative state', () async {
    final repository = _DuplicateSubmissionRepository();
    final container = ProviderContainer(
      overrides: [submissionRepositoryProvider.overrideWithValue(repository)],
    );
    addTearDown(container.dispose);
    final provider = submissionControllerProvider('round-1');
    container.read(provider);
    await Future<void>.delayed(const Duration(milliseconds: 1));

    final result = await container.read(provider.notifier).save('Aurora');

    expect(result.status, SubmissionMutationStatus.duplicate);
    expect(repository.getCalls, greaterThanOrEqualTo(2));
  });
}

Widget _app(SubmissionRepository repository, Widget child) {
  return ProviderScope(
    overrides: [submissionRepositoryProvider.overrideWithValue(repository)],
    child: MaterialApp(home: Scaffold(body: child)),
  );
}

ReleaseRound _round({String status = 'Open'}) {
  final now = DateTime.utc(2026, 9, 19, 12);
  return ReleaseRound(
    id: 'round-1',
    productSpaceId: 'project-1',
    sequence: 1,
    requiredLetter: 'A',
    status: status,
    spinDurationMs: 5000,
    createdAtUtc: now,
    updatedAtUtc: now,
    canConfigure: false,
    canOpen: false,
    canLock: status == 'Open',
    canCancel: true,
    etag: '"round-v1"',
  );
}

OwnSubmission _submission(String name) {
  final now = DateTime.utc(2026, 9, 19, 12);
  return OwnSubmission(
    id: 'submission-1',
    roundId: 'round-1',
    proposedName: name,
    createdAtUtc: now,
    updatedAtUtc: now,
  );
}

class _MemorySubmissionRepository implements SubmissionRepository {
  _MemorySubmissionRepository({
    this.canSubmit = true,
    this.readOnlyReason,
    this.submission,
    this.participation = const ParticipationSummary(
      roundId: 'round-1',
      candidateCount: 0,
      submittedCount: 0,
      eligibleCount: 0,
      participants: [],
    ),
  });

  bool canSubmit;
  String? readOnlyReason;
  OwnSubmission? submission;
  ParticipationSummary participation;
  final savedNames = <String>[];
  final existingSubmissionIds = <String?>[];
  int deleteCalls = 0;

  @override
  Future<void> delete(String roundId) async {
    deleteCalls++;
    submission = null;
  }

  @override
  Future<OwnSubmissionState> getOwn(String roundId) async {
    return OwnSubmissionState(
      submission: submission,
      canSubmit: canSubmit,
      readOnlyReason: readOnlyReason,
    );
  }

  @override
  Future<ParticipationSummary> getParticipation(String roundId) async {
    return participation;
  }

  @override
  Future<OwnSubmission> upsert(
    String roundId,
    String proposedName, {
    String? existingSubmissionId,
  }) async {
    savedNames.add(proposedName);
    existingSubmissionIds.add(existingSubmissionId);
    submission = _submission(proposedName);
    return submission!;
  }
}

class _DuplicateSubmissionRepository extends _MemorySubmissionRepository {
  int getCalls = 0;

  @override
  Future<OwnSubmissionState> getOwn(String roundId) {
    getCalls++;
    return super.getOwn(roundId);
  }

  @override
  Future<OwnSubmission> upsert(
    String roundId,
    String proposedName, {
    String? existingSubmissionId,
  }) {
    throw const ApiException(
      ApiProblem(
        status: 409,
        title: 'Duplicate',
        code: 'submission.duplicate_name',
      ),
    );
  }
}
