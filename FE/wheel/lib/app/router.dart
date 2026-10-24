import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter/foundation.dart';
import 'package:go_router/go_router.dart';

import '../features/development_realtime/presentation/realtime_probe_page.dart';
import '../features/history/presentation/history_page.dart';
import '../features/home/presentation/home_page.dart';
import '../features/manager_dashboard/presentation/manager_dashboard_page.dart';
import '../features/members/presentation/members_page.dart';
import '../features/project_round/presentation/project_round_page.dart';
import '../features/session/presentation/session_gate.dart';
import '../features/session/presentation/account_form_page.dart';
import '../features/accounts/presentation/accounts_page.dart';

final routerProvider = Provider<GoRouter>((ref) {
  final router = createAppRouter();
  ref.onDispose(router.dispose);
  return router;
});

GoRouter createAppRouter({String initialLocation = '/'}) {
  return GoRouter(
    initialLocation: initialLocation,
    routes: [
      GoRoute(
        path: '/sign-up',
        builder: (context, state) => const AccountFormPage(),
      ),
      GoRoute(
        path: '/account/password',
        builder: (context, state) =>
            const SessionGate(child: AccountFormPage(changePassword: true)),
      ),
      GoRoute(
        path: '/admin/users',
        builder: (context, state) => const SessionGate(child: AccountsPage()),
      ),
      GoRoute(
        path: '/',
        name: AppRoute.home.name,
        builder: (context, state) => const SessionGate(child: HomePage()),
      ),
      GoRoute(
        path: '/projects/:projectId',
        name: AppRoute.projectRound.name,
        builder: (context, state) => SessionGate(
          child: ProjectRoundPage(
            projectId: state.pathParameters['projectId']!,
          ),
        ),
      ),
      GoRoute(
        path: '/projects/:projectId/manage',
        name: AppRoute.manager.name,
        builder: (context, state) => SessionGate(
          child: ManagerDashboardPage(
            projectId: state.pathParameters['projectId']!,
          ),
        ),
      ),
      GoRoute(
        path: '/projects/:projectId/members',
        name: AppRoute.members.name,
        builder: (context, state) => SessionGate(
          child: MembersPage(projectId: state.pathParameters['projectId']!),
        ),
      ),
      GoRoute(
        path: '/projects/:projectId/history',
        name: AppRoute.history.name,
        builder: (context, state) => SessionGate(
          child: HistoryPage(projectId: state.pathParameters['projectId']!),
        ),
      ),
      if (kDebugMode)
        GoRoute(
          path: '/development/realtime',
          name: AppRoute.developmentRealtime.name,
          builder: (context, state) => const RealtimeProbePage(),
        ),
    ],
  );
}

enum AppRoute {
  home,
  projectRound,
  manager,
  members,
  history,
  developmentRealtime,
}
