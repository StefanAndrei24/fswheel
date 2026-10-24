import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:wheel/core/errors/api_problem.dart';
import 'package:wheel/features/manager_dashboard/presentation/manager_dashboard_page.dart';
import 'package:wheel/features/project_round/presentation/project_round_page.dart';
import 'package:wheel/features/rounds/data/round_repository.dart';
import 'package:wheel/features/rounds/domain/release_round.dart';
import 'package:wheel/features/rounds/presentation/round_controller.dart';
import 'package:wheel/features/rounds/presentation/round_state.dart';
import 'package:wheel/features/submissions/data/submission_repository.dart';
import 'package:wheel/features/submissions/domain/own_submission.dart';
import 'package:wheel/features/submissions/domain/participation_summary.dart';
import 'package:wheel/features/submissions/presentation/submission_controller.dart';

void main() {
  testWidgets('manager can prepare the next round after a completed draw', (
    tester,
  ) async {
    final repository = _MemoryRoundRepository(
      RoundOverview(
        activeRound: completedRound(),
        suggestedLetter: 'B',
        canManage: true,
      ),
    );
    await tester.pumpWidget(
      _testApp(repository, const ManagerDashboardPage(projectId: 'project-1')),
    );
    await tester.pumpAndSettle();
    await tester.scrollUntilVisible(
      find.byKey(const ValueKey('create-round')),
      300,
    );
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const ValueKey('create-round')));
    await tester.pumpAndSettle();
    expect(
      tester
          .widget<TextField>(find.byKey(const ValueKey('round-letter')))
          .controller!
          .text,
      'B',
    );
    await tester.tap(find.byKey(const ValueKey('save-round-configuration')));
    await tester.pumpAndSettle();
    expect(repository.lastConfiguration!.requiredLetter, 'B');
    expect(find.text('Draft'), findsWidgets);
  });
  test('polling discovers a new round and ignores an older snapshot', () async {
    final repository = _MemoryRoundRepository(
      const RoundOverview(
        activeRound: null,
        suggestedLetter: 'A',
        canManage: false,
      ),
    );
    final container = ProviderContainer(
      overrides: [roundRepositoryProvider.overrideWithValue(repository)],
    );
    addTearDown(container.dispose);
    final provider = roundControllerProvider('project-1');
    container.read(provider);
    await Future<void>.delayed(Duration.zero);
    repository.overview = RoundOverview(
      activeRound: draftRound(stateVersion: 3),
      suggestedLetter: 'B',
      canManage: false,
    );
    await container.read(provider.notifier).poll();
    expect(
      (container.read(provider) as RoundData)
          .overview
          .activeRound!
          .stateVersion,
      3,
    );
    repository.overview = RoundOverview(
      activeRound: draftRound(stateVersion: 2),
      suggestedLetter: 'B',
      canManage: false,
    );
    await container.read(provider.notifier).poll();
    expect(
      (container.read(provider) as RoundData)
          .overview
          .activeRound!
          .stateVersion,
      3,
    );
  });
  testWidgets('project shell shows state without manager actions for members', (
    tester,
  ) async {
    final repository = _MemoryRoundRepository(
      RoundOverview(
        activeRound: draftRound(canManage: false),
        suggestedLetter: 'B',
        canManage: false,
      ),
    );
    await tester.pumpWidget(
      _testApp(repository, const ProjectRoundPage(projectId: 'project-1')),
    );
    await tester.pumpAndSettle();

    expect(find.text('Name the release'), findsOneWidget);
    expect(find.text('Draft'), findsOneWidget);
    expect(find.byKey(const ValueKey('manage-round')), findsNothing);
  });

  testWidgets('manager creates a draft using the suggested letter', (
    tester,
  ) async {
    final repository = _MemoryRoundRepository(
      const RoundOverview(
        activeRound: null,
        suggestedLetter: 'D',
        canManage: true,
      ),
    );
    await tester.pumpWidget(
      _testApp(repository, const ManagerDashboardPage(projectId: 'project-1')),
    );
    await tester.pumpAndSettle();

    expect(find.text('Suggested next letter: D'), findsOneWidget);
    await tester.tap(find.byKey(const ValueKey('create-round')));
    await tester.pumpAndSettle();
    expect(
      tester
          .widget<TextField>(find.byKey(const ValueKey('round-letter')))
          .controller!
          .text,
      'D',
    );
    await tester.enterText(
      find.byKey(const ValueKey('round-prompt')),
      'Quarterly release',
    );
    await tester.tap(find.byKey(const ValueKey('save-round-configuration')));
    await tester.pumpAndSettle();

    expect(repository.lastConfiguration!.requiredLetter, 'D');
    expect(repository.lastConfiguration!.prompt, 'Quarterly release');
    expect(find.text('Draft round created.'), findsOneWidget);
    expect(find.text('Quarterly release'), findsOneWidget);
  });

  testWidgets('draft exposes only API-granted actions', (tester) async {
    final repository = _MemoryRoundRepository(
      RoundOverview(
        activeRound: draftRound(),
        suggestedLetter: 'B',
        canManage: true,
      ),
    );
    await tester.pumpWidget(
      _testApp(repository, const ManagerDashboardPage(projectId: 'project-1')),
    );
    await tester.pumpAndSettle();

    expect(find.byKey(const ValueKey('configure-round')), findsOneWidget);
    expect(find.byKey(const ValueKey('open-round')), findsOneWidget);
    expect(find.byKey(const ValueKey('cancel-round')), findsOneWidget);
    expect(find.byKey(const ValueKey('lock-round')), findsNothing);
  });

  testWidgets('locking an open round requires confirmation', (tester) async {
    final repository = _MemoryRoundRepository(
      RoundOverview(
        activeRound: openRound(),
        suggestedLetter: 'B',
        canManage: true,
      ),
    );
    await tester.pumpWidget(
      _testApp(repository, const ManagerDashboardPage(projectId: 'project-1')),
    );
    await tester.pumpAndSettle();

    await tester.tap(find.byKey(const ValueKey('lock-round')));
    await tester.pumpAndSettle();
    expect(find.text('Lock round?'), findsOneWidget);
    expect(repository.lockCalls, 0);

    await tester.tap(find.byKey(const ValueKey('confirm-round-transition')));
    await tester.pumpAndSettle();

    expect(repository.lockCalls, 1);
    expect(find.text('Locked'), findsWidgets);
  });

  testWidgets('manager starts draw and sees textual spinning state', (
    tester,
  ) async {
    final repository = _MemoryRoundRepository(
      RoundOverview(
        activeRound: openRound(canStartDraw: true),
        suggestedLetter: 'B',
        canManage: true,
      ),
    );
    await tester.pumpWidget(
      _testApp(repository, const ManagerDashboardPage(projectId: 'project-1')),
    );
    await tester.pumpAndSettle();

    await tester.tap(find.byKey(const ValueKey('start-draw')));
    await tester.pumpAndSettle();
    expect(find.text('Start draw?'), findsOneWidget);
    await tester.tap(find.byKey(const ValueKey('confirm-round-transition')));
    await tester.pump(const Duration(milliseconds: 100));

    expect(repository.startDrawCalls, 1);
    expect(find.byKey(const ValueKey('draw-spinning-status')), findsOneWidget);
  });

  testWidgets('completed round reveals the persistent winner', (tester) async {
    final repository = _MemoryRoundRepository(
      RoundOverview(
        activeRound: completedRound(),
        suggestedLetter: 'B',
        canManage: true,
      ),
    );
    await tester.pumpWidget(
      _testApp(repository, const ProjectRoundPage(projectId: 'project-1')),
    );
    await tester.pumpAndSettle();

    expect(find.text('Winner: Atlas'), findsOneWidget);
    expect(find.byKey(const ValueKey('draw-winner')), findsOneWidget);
  });

  testWidgets('manager route hides controls when capability is absent', (
    tester,
  ) async {
    final repository = _MemoryRoundRepository(
      const RoundOverview(
        activeRound: null,
        suggestedLetter: 'A',
        canManage: false,
      ),
    );
    await tester.pumpWidget(
      _testApp(repository, const ManagerDashboardPage(projectId: 'project-1')),
    );
    await tester.pumpAndSettle();

    expect(find.text('Manager access required'), findsOneWidget);
    expect(find.byKey(const ValueKey('create-round')), findsNothing);
  });

  test('a concurrency conflict refreshes the authoritative round', () async {
    final repository = _ConflictRoundRepository(
      RoundOverview(
        activeRound: draftRound(),
        suggestedLetter: 'B',
        canManage: true,
      ),
    );
    final container = ProviderContainer(
      overrides: [roundRepositoryProvider.overrideWithValue(repository)],
    );
    addTearDown(container.dispose);
    final provider = roundControllerProvider('project-1');
    container.read(provider);
    await Future<void>.delayed(const Duration(milliseconds: 1));

    final result = await container.read(provider.notifier).open(draftRound());

    expect(result.status, RoundMutationStatus.conflict);
    expect(repository.listCalls, greaterThanOrEqualTo(2));
  });

  test('expired spinning state reloads the authoritative winner', () async {
    final repository = _CompletionRoundRepository(
      RoundOverview(
        activeRound: spinningRound(expired: true),
        suggestedLetter: 'B',
        canManage: true,
      ),
    );
    final container = ProviderContainer(
      overrides: [roundRepositoryProvider.overrideWithValue(repository)],
    );
    addTearDown(container.dispose);
    final provider = roundControllerProvider('project-1');
    container.read(provider);
    await Future<void>.delayed(const Duration(milliseconds: 400));

    final state = container.read(provider);
    expect(state, isA<RoundData>());
    expect((state as RoundData).overview.activeRound!.status, 'Completed');
    expect(state.overview.activeRound!.winningName, 'Atlas');
    expect(repository.stateCalls, greaterThanOrEqualTo(1));
  });
}

final _timestamp = DateTime.utc(2026, 9, 19, 12);

ReleaseRound draftRound({
  int stateVersion = 1,
  bool canManage = true,
  String prompt = 'Name the release',
}) {
  return ReleaseRound(
    stateVersion: stateVersion,
    id: 'round-1',
    productSpaceId: 'project-1',
    sequence: 1,
    requiredLetter: 'A',
    prompt: prompt,
    status: 'Draft',
    spinDurationMs: 5000,
    createdAtUtc: _timestamp,
    updatedAtUtc: _timestamp,
    canConfigure: canManage,
    canOpen: canManage,
    canLock: false,
    canCancel: canManage,
    etag: '"round-v1"',
  );
}

ReleaseRound openRound({bool canStartDraw = false}) {
  return ReleaseRound(
    id: 'round-1',
    productSpaceId: 'project-1',
    sequence: 1,
    requiredLetter: 'A',
    prompt: 'Name the release',
    status: 'Open',
    spinDurationMs: 5000,
    openedAtUtc: _timestamp,
    createdAtUtc: _timestamp,
    updatedAtUtc: _timestamp,
    canConfigure: false,
    canOpen: false,
    canLock: true,
    canStartDraw: canStartDraw,
    canCancel: true,
    candidateCount: canStartDraw ? 2 : 0,
    etag: '"round-v2"',
  );
}

ReleaseRound spinningRound({bool expired = false}) {
  final now = DateTime.now().toUtc();
  return ReleaseRound(
    id: 'round-1',
    productSpaceId: 'project-1',
    sequence: 1,
    requiredLetter: 'A',
    prompt: 'Name the release',
    status: 'Spinning',
    spinDurationMs: 5000,
    openedAtUtc: _timestamp,
    lockedAtUtc: _timestamp,
    startedAtUtc: now.subtract(const Duration(seconds: 1)),
    spinEndsAtUtc: expired
        ? now.subtract(const Duration(milliseconds: 1))
        : now.add(const Duration(seconds: 5)),
    createdAtUtc: _timestamp,
    updatedAtUtc: _timestamp,
    canConfigure: false,
    canOpen: false,
    canLock: false,
    canCancel: false,
    candidateCount: 2,
    etag: '"round-v4"',
  );
}

ReleaseRound completedRound() {
  return ReleaseRound(
    id: 'round-1',
    productSpaceId: 'project-1',
    sequence: 1,
    requiredLetter: 'A',
    prompt: 'Name the release',
    status: 'Completed',
    spinDurationMs: 5000,
    openedAtUtc: _timestamp,
    lockedAtUtc: _timestamp,
    startedAtUtc: _timestamp,
    spinEndsAtUtc: _timestamp.add(const Duration(seconds: 5)),
    completedAtUtc: _timestamp.add(const Duration(seconds: 5)),
    createdAtUtc: _timestamp,
    updatedAtUtc: _timestamp,
    canConfigure: false,
    canOpen: false,
    canLock: false,
    canCancel: false,
    candidateCount: 2,
    winningName: 'Atlas',
    etag: '"round-v5"',
  );
}

ReleaseRound lockedRound() {
  return ReleaseRound(
    id: 'round-1',
    productSpaceId: 'project-1',
    sequence: 1,
    requiredLetter: 'A',
    prompt: 'Name the release',
    status: 'Locked',
    spinDurationMs: 5000,
    openedAtUtc: _timestamp,
    lockedAtUtc: _timestamp,
    createdAtUtc: _timestamp,
    updatedAtUtc: _timestamp,
    canConfigure: false,
    canOpen: false,
    canLock: false,
    canCancel: true,
    etag: '"round-v3"',
  );
}

ProviderScope _testApp(RoundRepository repository, Widget child) {
  return ProviderScope(
    overrides: [
      roundRepositoryProvider.overrideWithValue(repository),
      submissionRepositoryProvider.overrideWithValue(
        _EmptySubmissionRepository(),
      ),
    ],
    child: MaterialApp(home: child),
  );
}

class _EmptySubmissionRepository implements SubmissionRepository {
  @override
  Future<void> delete(String roundId) async {}

  @override
  Future<OwnSubmissionState> getOwn(String roundId) async {
    return const OwnSubmissionState(
      submission: null,
      canSubmit: false,
      readOnlyReason: 'The round is not open.',
    );
  }

  @override
  Future<ParticipationSummary> getParticipation(String roundId) async {
    return ParticipationSummary(
      roundId: roundId,
      candidateCount: 0,
      submittedCount: 0,
      eligibleCount: 0,
      participants: const [],
    );
  }

  @override
  Future<OwnSubmission> upsert(
    String roundId,
    String proposedName, {
    String? existingSubmissionId,
  }) {
    throw UnimplementedError();
  }
}

class _MemoryRoundRepository implements RoundRepository {
  _MemoryRoundRepository(this.overview);

  RoundOverview overview;
  RoundConfiguration? lastConfiguration;
  int lockCalls = 0;
  int startDrawCalls = 0;

  @override
  Future<RoundOverview> getCurrent(String projectId) async => overview;

  @override
  Future<RoundStateSnapshot> getState(String roundId) async =>
      RoundStateSnapshot(
        round: overview.activeRound!,
        stateVersion: overview.activeRound!.stateVersion,
        candidateCount: overview.activeRound!.candidateCount,
        submittedCount: overview.activeRound!.candidateCount,
        eligibleCount: overview.activeRound!.candidateCount,
        ownSubmission: null,
        canSubmit: false,
        canManage: overview.canManage,
        canDraw: overview.activeRound!.canStartDraw,
      );

  @override
  Future<ReleaseRound> create(
    String projectId,
    RoundConfiguration configuration,
  ) async {
    lastConfiguration = configuration;
    final round = draftRound(
      prompt: configuration.prompt ?? 'Name the release',
    );
    overview = RoundOverview(
      activeRound: round,
      suggestedLetter: overview.suggestedLetter,
      canManage: true,
    );
    return round;
  }

  @override
  Future<ReleaseRound> update(
    ReleaseRound round,
    RoundConfiguration configuration,
  ) async {
    lastConfiguration = configuration;
    return round;
  }

  @override
  Future<ReleaseRound> open(ReleaseRound round) async {
    final updated = openRound();
    overview = RoundOverview(
      activeRound: updated,
      suggestedLetter: overview.suggestedLetter,
      canManage: true,
    );
    return updated;
  }

  @override
  Future<ReleaseRound> lock(ReleaseRound round) async {
    lockCalls++;
    final updated = lockedRound();
    overview = RoundOverview(
      activeRound: updated,
      suggestedLetter: overview.suggestedLetter,
      canManage: true,
    );
    return updated;
  }

  @override
  Future<ReleaseRound> cancel(ReleaseRound round) async {
    overview = const RoundOverview(
      activeRound: null,
      suggestedLetter: 'B',
      canManage: true,
    );
    return round;
  }

  @override
  Future<ReleaseRound> startDraw(
    ReleaseRound round,
    String idempotencyKey,
  ) async {
    startDrawCalls++;
    final updated = spinningRound();
    overview = RoundOverview(
      activeRound: updated,
      suggestedLetter: overview.suggestedLetter,
      canManage: true,
    );
    return updated;
  }
}

class _ConflictRoundRepository extends _MemoryRoundRepository {
  _ConflictRoundRepository(super.overview);

  int listCalls = 0;

  @override
  Future<RoundOverview> getCurrent(String projectId) async {
    listCalls++;
    return super.getCurrent(projectId);
  }

  @override
  Future<ReleaseRound> open(ReleaseRound round) {
    return Future.error(
      const ApiException(
        ApiProblem(
          status: 409,
          title: 'Round changed',
          code: 'round.concurrency_conflict',
        ),
      ),
    );
  }
}

class _CompletionRoundRepository extends _MemoryRoundRepository {
  _CompletionRoundRepository(super.overview);

  int stateCalls = 0;

  @override
  Future<RoundStateSnapshot> getState(String roundId) async {
    stateCalls++;
    final completed = completedRound();
    overview = RoundOverview(
      activeRound: completed,
      suggestedLetter: overview.suggestedLetter,
      canManage: true,
    );
    return RoundStateSnapshot(
      round: completed,
      stateVersion: completed.stateVersion,
      candidateCount: completed.candidateCount,
      submittedCount: completed.candidateCount,
      eligibleCount: completed.candidateCount,
      ownSubmission: null,
      canSubmit: false,
      canManage: true,
      canDraw: false,
    );
  }
}
