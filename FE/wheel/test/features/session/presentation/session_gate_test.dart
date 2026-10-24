import 'package:wheel/features/members/presentation/invitations_panel.dart';
import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:wheel/app/release_name_wheel_app.dart';
import 'package:wheel/app/router.dart';
import 'package:wheel/core/errors/api_problem.dart';
import 'package:wheel/features/product_spaces/data/product_space_repository.dart';
import 'package:wheel/features/product_spaces/domain/product_space.dart';
import 'package:wheel/features/product_spaces/presentation/product_spaces_controller.dart';
import 'package:wheel/features/session/data/session_repository.dart';
import 'package:wheel/features/session/domain/session_user.dart';
import 'package:wheel/features/session/presentation/session_controller.dart';

void main() {
  testWidgets('wrong password can be corrected and logout returns to sign in', (
    tester,
  ) async {
    final repository = _InteractiveRepository();
    await tester.pumpWidget(_testApp(repository));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextFormField).at(0), 'session');
    await tester.enterText(find.byType(TextFormField).at(1), 'wrong');
    await tester.tap(find.text('Sign in'));
    await tester.pumpAndSettle();
    expect(find.text('Invalid email or password.'), findsOneWidget);
    await tester.enterText(
      find.byType(TextFormField).at(1),
      'correct-password',
    );
    await tester.tap(find.text('Sign in'));
    await tester.pumpAndSettle();
    expect(find.text('Session User'), findsOneWidget);
    await tester.tap(find.byTooltip('Sign out'));
    await tester.pumpAndSettle();
    expect(repository.signedIn, isFalse);
    expect(find.text('Sign in'), findsOneWidget);
    expect(find.text('Session User'), findsNothing);
  });
  testWidgets('shows loading before the protected route and then the profile', (
    tester,
  ) async {
    final profile = Completer<SessionUser>();
    await tester.pumpWidget(_testApp(_CompletingRepository(profile.future)));
    await tester.pump();

    expect(find.text('Loading session'), findsOneWidget);
    expect(find.text('Home'), findsNothing);

    profile.complete(testUser);
    await tester.pumpAndSettle();

    expect(find.text('Product spaces'), findsOneWidget);
    expect(find.text('Session User'), findsOneWidget);
    expect(find.textContaining('session@example.test'), findsOneWidget);
  });

  testWidgets('shows the session-expired state for 401', (tester) async {
    await tester.pumpWidget(
      _testApp(
        _ErrorRepository(
          const ApiException(ApiProblem(status: 401, title: 'Unauthorized')),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Email'), findsOneWidget);
    expect(find.text('Sign in'), findsOneWidget);
  });

  testWidgets('shows the forbidden state for 403', (tester) async {
    await tester.pumpWidget(
      _testApp(
        _ErrorRepository(
          const ApiException(ApiProblem(status: 403, title: 'Forbidden')),
        ),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('Access forbidden'), findsOneWidget);
  });

  testWidgets('signs out and shows the login form', (tester) async {
    await tester.pumpWidget(
      _testApp(_CompletingRepository(Future.value(testUser))),
    );
    await tester.pumpAndSettle();

    await tester.tap(find.byTooltip('Sign out'));
    await tester.pumpAndSettle();

    expect(find.text('Email'), findsOneWidget);
    expect(find.text('Sign in'), findsOneWidget);
  });
}

class _InteractiveRepository implements SessionRepository {
  bool signedIn = false;

  @override
  Future<SessionUser> getCurrentUser() async {
    if (!signedIn) {
      throw const ApiException(ApiProblem(status: 401, title: 'Unauthorized'));
    }
    return testUser;
  }

  @override
  Future<void> login(String username, String password) async {
    if (username != 'session' || password != 'correct-password') {
      throw const ApiException(ApiProblem(status: 401, title: 'Unauthorized'));
    }
    signedIn = true;
  }

  @override
  Future<void> logout() async {
    signedIn = false;
  }
}

const testUser = SessionUser(
  id: 'user-1',
  email: 'session@example.test',
  displayName: 'Session User',
  systemRole: 'User',
);

ProviderScope _testApp(SessionRepository repository) {
  return ProviderScope(
    overrides: [
      invitationsProvider.overrideWith((ref) async => []),
      routerProvider.overrideWithValue(createAppRouter()),
      sessionRepositoryProvider.overrideWithValue(repository),
      productSpaceRepositoryProvider.overrideWithValue(
        _EmptyProductSpaceRepository(),
      ),
    ],
    child: const ReleaseNameWheelApp(),
  );
}

class _EmptyProductSpaceRepository implements ProductSpaceRepository {
  @override
  Future<ProductSpaceList> list() async {
    return const ProductSpaceList(items: [], canCreate: false);
  }

  @override
  Future<ProductSpace> archive(ProductSpace productSpace) async => productSpace;

  @override
  Future<ProductSpace> create(String name) => throw UnimplementedError();

  @override
  Future<ProductSpace> rename(ProductSpace productSpace, String name) async =>
      productSpace;
}

class _CompletingRepository implements SessionRepository {
  @override
  Future<void> login(String username, String password) async {}
  @override
  Future<void> logout() async {}

  const _CompletingRepository(this.result);

  final Future<SessionUser> result;

  @override
  Future<SessionUser> getCurrentUser() => result;
}

class _ErrorRepository implements SessionRepository {
  @override
  Future<void> login(String username, String password) async {}
  @override
  Future<void> logout() async {}

  const _ErrorRepository(this.error);

  final Object error;

  @override
  Future<SessionUser> getCurrentUser() => Future.error(error);
}
