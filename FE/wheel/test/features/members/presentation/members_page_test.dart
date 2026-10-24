import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:wheel/core/errors/api_problem.dart';
import 'package:wheel/features/members/data/membership_repository.dart';
import 'package:wheel/features/members/domain/project_membership.dart';
import 'package:wheel/features/members/presentation/members_controller.dart';
import 'package:wheel/features/members/presentation/members_page.dart';
import 'package:wheel/features/members/presentation/members_state.dart';

void main() {
  testWidgets('renders active members and pending invitations', (tester) async {
    final repository = _MemoryMembershipRepository([
      activeMembership,
      pendingMembership,
    ]);

    await tester.pumpWidget(_testApp(repository));
    await tester.pumpAndSettle();

    expect(find.text('Project members'), findsOneWidget);
    expect(find.text('Ada Lovelace'), findsOneWidget);
    expect(find.text('Pending invitation'), findsOneWidget);
    expect(find.text('active@foundationsoft.com'), findsOneWidget);
    expect(find.text('pending@foundationsoft.com'), findsOneWidget);
    expect(find.text('Accepted'), findsOneWidget);
    expect(find.text('Pending'), findsOneWidget);
  });

  testWidgets('adds an invitation and refreshes the list', (tester) async {
    final repository = _MemoryMembershipRepository([]);
    await tester.pumpWidget(_testApp(repository));
    await tester.pumpAndSettle();

    await tester.tap(find.byKey(const ValueKey('invite-member')));
    await tester.pumpAndSettle();
    await tester.enterText(
      find.byKey(const ValueKey('invitation-email')),
      'new@foundationsoft.com',
    );
    await tester.tap(find.byKey(const ValueKey('save-invitation')));
    await tester.pumpAndSettle();

    expect(repository.lastAddedEmail, 'new@foundationsoft.com');
    expect(repository.lastAddedRole, 'Member');
    expect(find.text('new@foundationsoft.com'), findsOneWidget);
    expect(find.text('Invitation added.'), findsOneWidget);
  });

  testWidgets('requires confirmation before revoking an invitation', (
    tester,
  ) async {
    final repository = _MemoryMembershipRepository([pendingMembership]);
    await tester.pumpWidget(_testApp(repository));
    await tester.pumpAndSettle();

    await tester.tap(find.text('Cancel invitation').last);
    await tester.pumpAndSettle();

    expect(find.text('Cancel invitation?'), findsOneWidget);
    expect(repository.revokedIds, isEmpty);

    await tester.tap(find.byKey(const ValueKey('confirm-revoke')));
    await tester.pumpAndSettle();

    expect(repository.revokedIds, ['pending-1']);
    expect(find.textContaining('No participants yet'), findsOneWidget);
  });

  testWidgets('shows an API error and retry action', (tester) async {
    await tester.pumpWidget(
      _testApp(
        _ErrorMembershipRepository(
          const ApiException(
            ApiProblem(status: 500, title: 'Members unavailable'),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Members unavailable'), findsOneWidget);
    expect(find.byTooltip('Refresh'), findsOneWidget);
  });

  test('duplicate invitations return a dedicated result and refresh', () async {
    final repository = _DuplicateMembershipRepository();
    final container = ProviderContainer(
      overrides: [membershipRepositoryProvider.overrideWithValue(repository)],
    );
    addTearDown(container.dispose);
    final provider = membersControllerProvider('project-1');
    container.read(provider);
    await Future<void>.delayed(const Duration(milliseconds: 1));

    final result = await container
        .read(provider.notifier)
        .add('duplicate@foundationsoft.com', 'Member');

    expect(result.status, MembershipMutationStatus.duplicate);
    expect(repository.listCalls, greaterThanOrEqualTo(2));
  });
}

final activeMembership = ProjectMembership(
  id: 'active-1',
  productSpaceId: 'project-1',
  userId: 'user-1',
  email: 'active@foundationsoft.com',
  displayName: 'Ada Lovelace',
  role: 'Member',
  status: 'Active',
  createdAtUtc: _timestamp,
  updatedAtUtc: _timestamp,
);

final pendingMembership = ProjectMembership(
  id: 'pending-1',
  productSpaceId: 'project-1',
  email: 'pending@foundationsoft.com',
  role: 'Member',
  status: 'Pending',
  createdAtUtc: _timestamp,
  updatedAtUtc: _timestamp,
);

final _timestamp = DateTime.utc(2026, 9, 19);

ProviderScope _testApp(MembershipRepository repository) {
  return ProviderScope(
    overrides: [membershipRepositoryProvider.overrideWithValue(repository)],
    child: const MaterialApp(home: MembersPage(projectId: 'project-1')),
  );
}

class _MemoryMembershipRepository implements MembershipRepository {
  _MemoryMembershipRepository(List<ProjectMembership> items)
    : items = List.of(items);

  final List<ProjectMembership> items;
  String? lastAddedEmail;
  String? lastAddedRole;
  final List<String> revokedIds = [];

  @override
  Future<List<ProjectMembership>> list(String projectId) async =>
      List.unmodifiable(items);

  @override
  Future<ProjectMembership> add(
    String projectId,
    String email,
    String role,
  ) async {
    lastAddedEmail = email;
    lastAddedRole = role;
    final membership = ProjectMembership(
      id: 'new-1',
      productSpaceId: projectId,
      email: email,
      role: role,
      status: 'Pending',
      createdAtUtc: _timestamp,
      updatedAtUtc: _timestamp,
    );
    items.add(membership);
    return membership;
  }

  @override
  Future<ProjectMembership> changeRole(
    String projectId,
    String membershipId,
    String role,
  ) async {
    final membership = items.singleWhere((item) => item.id == membershipId);
    return membership;
  }

  @override
  Future<void> revoke(String projectId, String membershipId) async {
    revokedIds.add(membershipId);
    items.removeWhere((item) => item.id == membershipId);
  }
}

class _ErrorMembershipRepository implements MembershipRepository {
  const _ErrorMembershipRepository(this.error);

  final Object error;

  @override
  Future<List<ProjectMembership>> list(String projectId) => Future.error(error);

  @override
  Future<ProjectMembership> add(String projectId, String email, String role) =>
      Future.error(error);

  @override
  Future<ProjectMembership> changeRole(
    String projectId,
    String membershipId,
    String role,
  ) => Future.error(error);

  @override
  Future<void> revoke(String projectId, String membershipId) =>
      Future.error(error);
}

class _DuplicateMembershipRepository extends _MemoryMembershipRepository {
  _DuplicateMembershipRepository() : super([]);

  int listCalls = 0;

  @override
  Future<List<ProjectMembership>> list(String projectId) async {
    listCalls++;
    return super.list(projectId);
  }

  @override
  Future<ProjectMembership> add(String projectId, String email, String role) {
    return Future.error(
      const ApiException(
        ApiProblem(
          status: 409,
          title: 'Membership already exists',
          code: 'membership.duplicate',
        ),
      ),
    );
  }
}
