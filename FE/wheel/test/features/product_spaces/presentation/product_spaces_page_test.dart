import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:wheel/app/release_name_wheel_app.dart';
import 'package:wheel/app/router.dart';
import 'package:wheel/core/errors/api_problem.dart';
import 'package:wheel/features/product_spaces/data/product_space_repository.dart';
import 'package:wheel/features/product_spaces/domain/product_space.dart';
import 'package:wheel/features/product_spaces/presentation/product_spaces_controller.dart';
import 'package:wheel/features/product_spaces/presentation/product_spaces_state.dart';
import 'package:wheel/features/session/data/session_repository.dart';
import 'package:wheel/features/session/domain/session_user.dart';
import 'package:wheel/features/session/presentation/session_controller.dart';

void main() {
  testWidgets('shows the empty state and create capability', (tester) async {
    await tester.pumpWidget(
      _testApp(
        _StaticProductSpaceRepository(
          const ProductSpaceList(items: [], canCreate: true),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('No product spaces yet'), findsOneWidget);
    expect(find.byKey(const ValueKey('create-product-space')), findsOneWidget);
  });

  testWidgets('shows an API error and retry action', (tester) async {
    await tester.pumpWidget(
      _testApp(
        _ErrorProductSpaceRepository(
          const ApiException(
            ApiProblem(status: 500, title: 'Projects unavailable'),
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Projects unavailable'), findsOneWidget);
    expect(find.text('Retry'), findsOneWidget);
  });

  testWidgets('renders cards and only exposes granted actions', (tester) async {
    await tester.pumpWidget(
      _testApp(
        const _StaticProductSpaceRepository(
          ProductSpaceList(
            items: [managedProductSpace, memberProductSpace],
            canCreate: true,
          ),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Managed project'), findsOneWidget);
    expect(find.text('Member project'), findsOneWidget);
    expect(find.byTooltip('Project actions'), findsOneWidget);
    expect(find.byKey(const ValueKey('create-product-space')), findsOneWidget);
  });

  test('a 409 mutation refreshes the authoritative list', () async {
    final repository = _ConflictProductSpaceRepository();
    final container = ProviderContainer(
      overrides: [productSpaceRepositoryProvider.overrideWithValue(repository)],
    );
    addTearDown(container.dispose);
    container.read(productSpacesControllerProvider);
    await Future<void>.delayed(const Duration(milliseconds: 1));

    final result = await container
        .read(productSpacesControllerProvider.notifier)
        .rename(managedProductSpace, 'Changed');

    expect(result.status, ProductSpaceMutationStatus.conflict);
    expect(repository.listCalls, greaterThanOrEqualTo(2));
    expect(
      container.read(productSpacesControllerProvider),
      isA<ProductSpacesData>(),
    );
  });
}

const managedProductSpace = ProductSpace(
  id: 'managed',
  name: 'Managed project',
  slug: 'managed-project',
  isArchived: false,
  canManage: true,
  etag: '"managed-v1"',
);

const memberProductSpace = ProductSpace(
  id: 'member',
  name: 'Member project',
  slug: 'member-project',
  isArchived: false,
  canManage: false,
  etag: '"member-v1"',
);

ProviderScope _testApp(ProductSpaceRepository repository) {
  return ProviderScope(
    overrides: [
      routerProvider.overrideWithValue(createAppRouter()),
      sessionRepositoryProvider.overrideWithValue(_SessionRepository()),
      productSpaceRepositoryProvider.overrideWithValue(repository),
    ],
    child: const ReleaseNameWheelApp(),
  );
}

class _SessionRepository implements SessionRepository {
  @override
  Future<void> login(String username, String password) async {}
  @override
  Future<void> logout() async {}

  @override
  Future<SessionUser> getCurrentUser() async {
    return const SessionUser(
      id: 'user-1',
      email: 'admin@example.test',
      displayName: 'Admin',
      systemRole: 'SystemAdmin',
    );
  }
}

class _StaticProductSpaceRepository implements ProductSpaceRepository {
  const _StaticProductSpaceRepository(this.result);

  final ProductSpaceList result;

  @override
  Future<ProductSpaceList> list() async => result;

  @override
  Future<ProductSpace> archive(ProductSpace productSpace) async => productSpace;

  @override
  Future<ProductSpace> create(String name) async => managedProductSpace;

  @override
  Future<ProductSpace> rename(ProductSpace productSpace, String name) async =>
      productSpace;
}

class _ErrorProductSpaceRepository implements ProductSpaceRepository {
  const _ErrorProductSpaceRepository(this.error);

  final Object error;

  @override
  Future<ProductSpaceList> list() => Future.error(error);

  @override
  Future<ProductSpace> archive(ProductSpace productSpace) =>
      Future.error(error);

  @override
  Future<ProductSpace> create(String name) => Future.error(error);

  @override
  Future<ProductSpace> rename(ProductSpace productSpace, String name) =>
      Future.error(error);
}

class _ConflictProductSpaceRepository extends _StaticProductSpaceRepository {
  _ConflictProductSpaceRepository()
    : super(
        const ProductSpaceList(items: [managedProductSpace], canCreate: true),
      );

  int listCalls = 0;

  @override
  Future<ProductSpaceList> list() async {
    listCalls++;
    return super.list();
  }

  @override
  Future<ProductSpace> rename(ProductSpace productSpace, String name) {
    return Future.error(
      const ApiException(
        ApiProblem(
          status: 409,
          title: 'Conflict',
          code: 'project.concurrency_conflict',
        ),
      ),
    );
  }
}
