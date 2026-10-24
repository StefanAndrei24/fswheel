import 'package:wheel/features/members/presentation/invitations_panel.dart';
import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:wheel/app/release_name_wheel_app.dart';
import 'package:wheel/app/router.dart';
import 'package:wheel/core/config/app_config.dart';
import 'package:wheel/core/realtime/realtime_providers.dart';
import 'package:wheel/core/realtime/round_realtime_client.dart';
import 'package:wheel/features/members/data/membership_repository.dart';
import 'package:wheel/features/members/domain/project_membership.dart';
import 'package:wheel/features/members/presentation/members_controller.dart';
import 'package:wheel/features/history/data/history_repository.dart';
import 'package:wheel/features/history/domain/project_history.dart';
import 'package:wheel/features/history/presentation/history_controller.dart';
import 'package:wheel/features/session/data/session_repository.dart';
import 'package:wheel/features/session/domain/session_user.dart';
import 'package:wheel/features/session/presentation/session_controller.dart';
import 'package:wheel/features/product_spaces/data/product_space_repository.dart';
import 'package:wheel/features/product_spaces/domain/product_space.dart';
import 'package:wheel/features/product_spaces/presentation/product_spaces_controller.dart';
import 'package:wheel/features/rounds/data/round_repository.dart';
import 'package:wheel/features/rounds/domain/release_round.dart';
import 'package:wheel/features/rounds/presentation/round_controller.dart';
import 'package:wheel/features/submissions/data/submission_repository.dart';
import 'package:wheel/features/submissions/domain/own_submission.dart';
import 'package:wheel/features/submissions/domain/participation_summary.dart';
import 'package:wheel/features/submissions/presentation/submission_controller.dart';

void main() {
  testWidgets('renders the application shell on the home route', (
    tester,
  ) async {
    await tester.pumpWidget(_testApp('/'));
    await tester.pumpAndSettle();

    expect(find.text('Release Name Wheel'), findsOneWidget);
    expect(find.text('Product spaces'), findsOneWidget);
    expect(find.text('Test User'), findsOneWidget);
    expect(find.text('No product spaces yet'), findsOneWidget);
  });

  const routeCases = <(String, String)>[
    ('/projects/project-42', 'Project round'),
    ('/projects/project-42/manage', 'Manager dashboard'),
    ('/projects/project-42/members', 'Members'),
    ('/projects/project-42/history', 'History'),
  ];

  for (final (location, expectedTitle) in routeCases) {
    testWidgets('supports direct navigation to $location', (tester) async {
      await tester.pumpWidget(_testApp(location));
      await tester.pumpAndSettle();

      expect(find.text(expectedTitle), findsOneWidget);
      if (!location.endsWith('/members')) {
        expect(find.text('Project: project-42'), findsOneWidget);
      }
    });
  }

  testWidgets('supports the development realtime diagnostics route', (
    tester,
  ) async {
    await tester.pumpWidget(_testApp('/development/realtime'));
    await tester.pumpAndSettle();

    expect(find.text('Realtime diagnostics'), findsOneWidget);
    expect(find.text('SignalR Web spike'), findsOneWidget);
    expect(find.text('Status: connected'), findsOneWidget);
  });
}

ProviderScope _testApp(String initialLocation) {
  return ProviderScope(
    overrides: [
      invitationsProvider.overrideWith((ref) async => []),
      appConfigProvider.overrideWithValue(
        AppConfig(apiBaseUri: Uri.parse('https://api.test/')),
      ),
      routerProvider.overrideWithValue(
        createAppRouter(initialLocation: initialLocation),
      ),
      roundRealtimeClientProvider.overrideWithValue(_FakeRoundRealtimeClient()),
      sessionRepositoryProvider.overrideWithValue(_FakeSessionRepository()),
      productSpaceRepositoryProvider.overrideWithValue(
        _FakeProductSpaceRepository(),
      ),
      membershipRepositoryProvider.overrideWithValue(
        _FakeMembershipRepository(),
      ),
      historyRepositoryProvider.overrideWithValue(_FakeHistoryRepository()),
      roundRepositoryProvider.overrideWithValue(_FakeRoundRepository()),
      submissionRepositoryProvider.overrideWithValue(
        _FakeSubmissionRepository(),
      ),
    ],
    child: const ReleaseNameWheelApp(),
  );
}

class _FakeHistoryRepository implements HistoryRepository {
  @override
  Future<ProjectHistoryPage> getPage(
    String projectId, {
    required int page,
    required int pageSize,
  }) async {
    return ProjectHistoryPage(
      page: page,
      pageSize: pageSize,
      totalCount: 0,
      totalPages: 0,
      items: const [],
    );
  }
}

class _FakeSubmissionRepository implements SubmissionRepository {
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

class _FakeProductSpaceRepository implements ProductSpaceRepository {
  @override
  Future<ProductSpace> archive(ProductSpace productSpace) async => productSpace;

  @override
  Future<ProductSpace> create(String name) async => throw UnimplementedError();

  @override
  Future<ProductSpaceList> list() async {
    return const ProductSpaceList(items: [], canCreate: false);
  }

  @override
  Future<ProductSpace> rename(ProductSpace productSpace, String name) async =>
      productSpace;
}

class _FakeMembershipRepository implements MembershipRepository {
  @override
  Future<List<ProjectMembership>> list(String projectId) async => [];

  @override
  Future<ProjectMembership> add(String projectId, String email, String role) =>
      throw UnimplementedError();

  @override
  Future<ProjectMembership> changeRole(
    String projectId,
    String membershipId,
    String role,
  ) => throw UnimplementedError();

  @override
  Future<void> revoke(String projectId, String membershipId) =>
      throw UnimplementedError();
}

class _FakeRoundRepository implements RoundRepository {
  @override
  Future<RoundOverview> getCurrent(String projectId) async {
    return const RoundOverview(
      activeRound: null,
      suggestedLetter: 'A',
      canManage: true,
    );
  }

  @override
  Future<RoundStateSnapshot> getState(String roundId) =>
      throw UnimplementedError();

  @override
  Future<ReleaseRound> create(
    String projectId,
    RoundConfiguration configuration,
  ) => throw UnimplementedError();

  @override
  Future<ReleaseRound> update(
    ReleaseRound round,
    RoundConfiguration configuration,
  ) => throw UnimplementedError();

  @override
  Future<ReleaseRound> open(ReleaseRound round) => throw UnimplementedError();

  @override
  Future<ReleaseRound> lock(ReleaseRound round) => throw UnimplementedError();

  @override
  Future<ReleaseRound> cancel(ReleaseRound round) => throw UnimplementedError();

  @override
  Future<ReleaseRound> startDraw(ReleaseRound round, String idempotencyKey) =>
      throw UnimplementedError();
}

class _FakeSessionRepository implements SessionRepository {
  @override
  Future<void> login(String username, String password) async {}
  @override
  Future<void> logout() async {}

  @override
  Future<SessionUser> getCurrentUser() async {
    return const SessionUser(
      id: 'user-1',
      email: 'user@example.test',
      displayName: 'Test User',
      systemRole: 'User',
    );
  }
}

class _FakeRoundRealtimeClient implements RoundRealtimeClient {
  final StreamController<RealtimeConnectionStatus> _statuses =
      StreamController<RealtimeConnectionStatus>.broadcast(sync: true);

  @override
  Stream<RealtimeConnectionStatus> get connectionStatuses => _statuses.stream;

  @override
  Stream<RealtimeProbeMessage> get probeMessages => const Stream.empty();

  @override
  Future<void> start() async {
    _statuses.add(RealtimeConnectionStatus.connected);
  }

  @override
  Future<void> stop() async {
    _statuses.add(RealtimeConnectionStatus.disconnected);
  }

  @override
  Future<void> dispose() => _statuses.close();
}
