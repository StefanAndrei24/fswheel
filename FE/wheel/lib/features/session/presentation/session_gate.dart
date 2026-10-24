import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'session_controller.dart';
import 'session_state.dart';
import 'sign_in_page.dart';
import 'account_form_page.dart';

class SessionGate extends ConsumerWidget {
  const SessionGate({required this.child, super.key});

  final Widget child;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final session = ref.watch(sessionControllerProvider);
    return switch (session) {
      SessionAuthenticated(:final user) =>
        user.mustChangePassword
            ? const AccountFormPage(changePassword: true, forced: true)
            : child,
      SessionLoading() => const _SessionMessage(
        title: 'Loading session',
        showProgress: true,
      ),
      SessionExpired() => const SignInPage(),
      SessionForbidden() => const _SessionMessage(
        title: 'Access forbidden',
        message: 'This account does not belong to the configured organization.',
      ),
      SessionOffline() => _SessionMessage(
        title: 'You are offline',
        message: 'Check the connection and try again.',
        actionLabel: 'Try again',
        onAction: ref.read(sessionControllerProvider.notifier).load,
      ),
      SessionFailure(:final message) => _SessionMessage(
        title: 'Session unavailable',
        message: message,
        actionLabel: 'Try again',
        onAction: ref.read(sessionControllerProvider.notifier).load,
      ),
      SessionSignedOut() => const SignInPage(),
    };
  }
}

class _SessionMessage extends StatelessWidget {
  const _SessionMessage({
    required this.title,
    this.message,
    this.actionLabel,
    this.onAction,
    this.showProgress = false,
  });

  final String title;
  final String? message;
  final String? actionLabel;
  final VoidCallback? onAction;
  final bool showProgress;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Release Name Wheel')),
      body: Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              if (showProgress) ...[
                const CircularProgressIndicator(),
                const SizedBox(height: 24),
              ],
              Text(title, style: Theme.of(context).textTheme.headlineSmall),
              if (message case final text?) ...[
                const SizedBox(height: 12),
                Text(text, textAlign: TextAlign.center),
              ],
              if (actionLabel case final label?) ...[
                const SizedBox(height: 20),
                FilledButton(onPressed: onAction, child: Text(label)),
              ],
            ],
          ),
        ),
      ),
    );
  }
}
