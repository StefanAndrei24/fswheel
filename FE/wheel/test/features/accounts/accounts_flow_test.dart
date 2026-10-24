import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:wheel/app/router.dart';
import 'package:wheel/app/release_name_wheel_app.dart';
import 'package:wheel/core/config/app_config.dart';
import 'package:wheel/core/network/http_api_client.dart';
import 'package:wheel/core/network/network_providers.dart';
import 'package:wheel/features/accounts/presentation/accounts_page.dart';
import 'package:wheel/features/members/presentation/invitations_panel.dart';
import 'package:wheel/features/product_spaces/data/product_space_repository.dart';
import 'package:wheel/features/product_spaces/domain/product_space.dart';
import 'package:wheel/features/product_spaces/presentation/product_spaces_controller.dart';
import 'package:wheel/features/session/data/session_repository.dart';
import 'package:wheel/features/session/domain/session_user.dart';
import 'package:wheel/features/session/presentation/session_controller.dart';

void main() {
  testWidgets('sign up validates corporate domain and password confirmation', (
    tester,
  ) async {
    final requests = <http.Request>[];
    await tester.pumpWidget(_app('/sign-up', _Session(), requests));
    await tester.pumpAndSettle();
    await tester.enterText(
      find.widgetWithText(TextFormField, 'Full name'),
      'New Member',
    );
    await tester.enterText(
      find.widgetWithText(TextFormField, 'Email'),
      'user@example.com',
    );
    await tester.enterText(
      find.widgetWithText(TextFormField, 'Password'),
      'password-one',
    );
    await tester.enterText(
      find.widgetWithText(TextFormField, 'Confirm password'),
      'different-password',
    );
    await tester.ensureVisible(
      find.widgetWithText(FilledButton, 'Create account'),
    );
    await tester.tap(find.widgetWithText(FilledButton, 'Create account'));
    await tester.pumpAndSettle();
    expect(find.text('Use your @foundationsoft.com email.'), findsOneWidget);
    expect(find.text('Passwords do not match.'), findsOneWidget);
    expect(requests, isEmpty);
  });

  testWidgets(
    'sign up creates chosen manager role and opens authenticated Home',
    (tester) async {
      final requests = <http.Request>[];
      await tester.pumpWidget(_app('/sign-up', _Session(), requests));
      await tester.pumpAndSettle();
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Full name'),
        'New Manager',
      );
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Email'),
        'manager@foundationsoft.com',
      );
      await tester.tap(find.byType(DropdownButtonFormField<String>));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Manager').last);
      await tester.pumpAndSettle();
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Password'),
        'chosen-password',
      );
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Confirm password'),
        'chosen-password',
      );
      await tester.ensureVisible(
        find.widgetWithText(FilledButton, 'Create account'),
      );
      await tester.tap(find.widgetWithText(FilledButton, 'Create account'));
      await tester.pumpAndSettle();
      final registration = requests.singleWhere(
        (request) => request.url.path.endsWith('/register'),
      );
      expect(jsonDecode(registration.body), {
        'displayName': 'New Manager',
        'email': 'manager@foundationsoft.com',
        'password': 'chosen-password',
        'role': 'Manager',
      });
      expect(find.text('Product spaces'), findsOneWidget);
      expect(find.text('New Manager'), findsOneWidget);
    },
  );

  testWidgets(
    'forced password change blocks Home and requires login after change',
    (tester) async {
      final requests = <http.Request>[];
      final session = _Session(authenticated: true, forced: true);
      await tester.pumpWidget(_app('/', session, requests));
      await tester.pumpAndSettle();
      expect(
        find.text('Choose a new password before continuing.'),
        findsOneWidget,
      );
      expect(find.text('Product spaces'), findsNothing);
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Current password'),
        'temporary-password',
      );
      await tester.enterText(
        find.widgetWithText(TextFormField, 'New password'),
        'different-password',
      );
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Confirm password'),
        'different-password',
      );
      await tester.ensureVisible(
        find.widgetWithText(FilledButton, 'Change password'),
      );
      await tester.tap(find.widgetWithText(FilledButton, 'Change password'));
      await tester.pumpAndSettle();
      expect(
        requests.any(
          (request) => request.url.path.endsWith('/change-password'),
        ),
        isTrue,
      );
      expect(find.text('Sign in'), findsOneWidget);
    },
  );

  testWidgets('member sees invitation manager and can accept access', (
    tester,
  ) async {
    final requests = <http.Request>[];
    var accepted = false;
    await tester.pumpWidget(
      ProviderScope(
        overrides: [
          apiClientProvider.overrideWithValue(
            HttpApiClient(
              config: AppConfig(apiBaseUri: Uri.parse('https://test/')),
              client: MockClient((request) async {
                requests.add(request);
                if (request.method == 'POST') {
                  accepted = true;
                  return http.Response('', 204);
                }
                return http.Response('[]', 200);
              }),
            ),
          ),
          invitationsProvider.overrideWith(
            (ref) async => accepted
                ? []
                : [
                    {
                      'id': 'invite-1',
                      'productSpaceName': 'Product A',
                      'managerName': 'Manager Alice',
                    },
                  ],
          ),
          productSpaceRepositoryProvider.overrideWithValue(_Projects()),
        ],
        child: const MaterialApp(home: Scaffold(body: InvitationsPanel())),
      ),
    );
    await tester.pumpAndSettle();
    expect(find.text('Manager: Manager Alice'), findsOneWidget);
    await tester.tap(find.text('Accept'));
    await tester.pumpAndSettle();
    expect(requests.single.url.path, '/api/v1/me/invitations/invite-1/accept');
    expect(find.text('Product A'), findsNothing);
  });

  testWidgets(
    'administrator can open reset-password dialog while admin account is protected',
    (tester) async {
      final requests = <http.Request>[];
      await tester.pumpWidget(
        _app(
          '/admin/users',
          _Session(authenticated: true, role: 'SystemAdmin'),
          requests,
        ),
      );
      await tester.pumpAndSettle();
      expect(find.text('Application accounts'), findsOneWidget);
      expect(find.byTooltip('Account actions'), findsOneWidget);
      await tester.tap(find.byTooltip('Account actions'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Reset password'));
      await tester.pumpAndSettle();
      await tester.enterText(
        find.widgetWithText(TextFormField, 'Temporary password'),
        'temporary-reset',
      );
      await tester.tap(find.widgetWithText(FilledButton, 'Reset password'));
      await tester.pumpAndSettle();
      expect(
        requests.any(
          (request) =>
              request.url.path == '/api/v1/admin/users/member/reset-password',
        ),
        isTrue,
      );
    },
  );
}

Widget _app(String location, _Session session, List<http.Request> requests) =>
    ProviderScope(
      overrides: [
        routerProvider.overrideWithValue(
          createAppRouter(initialLocation: location),
        ),
        sessionRepositoryProvider.overrideWithValue(session),
        productSpaceRepositoryProvider.overrideWithValue(_Projects()),
        invitationsProvider.overrideWith((ref) async => []),
        accountsProvider.overrideWith(
          (ref) async => [
            {
              'id': 'admin',
              'displayName': 'Administrator',
              'email': 'admin@foundationsoft.com',
              'role': 'SystemAdmin',
              'isActive': true,
            },
            {
              'id': 'member',
              'displayName': 'Member',
              'email': 'member@foundationsoft.com',
              'role': 'Member',
              'isActive': true,
            },
          ],
        ),
        apiClientProvider.overrideWithValue(
          HttpApiClient(
            config: AppConfig(apiBaseUri: Uri.parse('https://test/')),
            client: MockClient((request) async {
              requests.add(request);
              return request.method == 'GET'
                  ? http.Response('{"token":"csrf"}', 200)
                  : http.Response(
                      '',
                      request.url.path.endsWith('/register') ? 201 : 204,
                    );
            }),
          ),
        ),
      ],
      child: const ReleaseNameWheelApp(),
    );

class _Session implements SessionRepository {
  _Session({
    this.authenticated = false,
    this.forced = false,
    this.role = 'Manager',
  });
  bool authenticated;
  final bool forced;
  final String role;
  @override
  Future<SessionUser> getCurrentUser() async => SessionUser(
    id: 'account',
    email: 'manager@foundationsoft.com',
    displayName: 'New Manager',
    systemRole: role,
    mustChangePassword: forced,
  );
  @override
  Future<void> login(String email, String password) async {
    authenticated = true;
  }

  @override
  Future<void> logout() async {
    authenticated = false;
  }
}

class _Projects implements ProductSpaceRepository {
  @override
  Future<ProductSpaceList> list() async =>
      const ProductSpaceList(items: [], canCreate: false);
  @override
  Future<ProductSpace> create(String name) => throw UnimplementedError();
  @override
  Future<ProductSpace> archive(ProductSpace space) =>
      throw UnimplementedError();
  @override
  Future<ProductSpace> rename(ProductSpace space, String name) =>
      throw UnimplementedError();
}
