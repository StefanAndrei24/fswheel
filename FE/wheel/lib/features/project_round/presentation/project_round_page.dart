import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../rounds/presentation/round_controller.dart';
import '../../rounds/presentation/round_state.dart';
import '../../rounds/presentation/round_summary_card.dart';
import '../../rounds/presentation/round_polling.dart';
import '../../submissions/presentation/submission_panel.dart';

class ProjectRoundPage extends ConsumerWidget {
  const ProjectRoundPage({required this.projectId, super.key});

  final String projectId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    ref.watch(roundPollingProvider(projectId));
    final provider = roundControllerProvider(projectId);
    final state = ref.watch(provider);
    final canManage = switch (state) {
      RoundEmpty(:final canManage) => canManage,
      RoundData(:final overview) => overview.canManage,
      _ => false,
    };

    return Scaffold(
      appBar: AppBar(
        leading: IconButton(
          tooltip: 'Home',
          onPressed: () => context.go('/'),
          icon: const Icon(Icons.home_outlined),
        ),
        title: const Text('Project round'),
        actions: [
          TextButton.icon(
            key: const ValueKey('view-history'),
            onPressed: () => context.go('/projects/$projectId/history'),
            icon: const Icon(Icons.history_outlined),
            label: const Text('History'),
          ),
          if (canManage)
            TextButton.icon(
              key: const ValueKey('manage-round'),
              onPressed: () => context.go('/projects/$projectId/manage'),
              icon: const Icon(Icons.admin_panel_settings_outlined),
              label: const Text('Manage'),
            ),
        ],
      ),
      body: Align(
        alignment: Alignment.topCenter,
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 900),
          child: ListView(
            padding: const EdgeInsets.all(24),
            children: [
              Text(
                'Current round',
                style: Theme.of(context).textTheme.headlineMedium,
              ),
              const SizedBox(height: 4),
              Text('Project: $projectId'),
              const SizedBox(height: 24),
              switch (state) {
                RoundLoading() => const Center(
                  child: Padding(
                    padding: EdgeInsets.all(48),
                    child: CircularProgressIndicator(),
                  ),
                ),
                RoundEmpty() => const _MessageCard(
                  icon: Icons.upcoming_outlined,
                  title: 'No active round',
                  message: 'A manager has not prepared the next round yet.',
                ),
                RoundData(:final overview) => Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    RoundSummaryCard(round: overview.activeRound!),
                    const SizedBox(height: 16),
                    SubmissionPanel(round: overview.activeRound!),
                  ],
                ),
                RoundForbidden() => const _MessageCard(
                  icon: Icons.lock_outline,
                  title: 'Round unavailable',
                  message: 'You do not have access to this project.',
                ),
                RoundOffline() => _RetryCard(
                  title: 'You are offline',
                  onRetry: ref.read(provider.notifier).load,
                ),
                RoundFailure(:final message) => _RetryCard(
                  title: message,
                  onRetry: ref.read(provider.notifier).load,
                ),
              },
            ],
          ),
        ),
      ),
    );
  }
}

class _MessageCard extends StatelessWidget {
  const _MessageCard({
    required this.icon,
    required this.title,
    required this.message,
  });

  final IconData icon;
  final String title;
  final String message;

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(32),
        child: Column(
          children: [
            Icon(icon, size: 40),
            const SizedBox(height: 12),
            Text(title, style: Theme.of(context).textTheme.titleLarge),
            const SizedBox(height: 8),
            Text(message, textAlign: TextAlign.center),
          ],
        ),
      ),
    );
  }
}

class _RetryCard extends StatelessWidget {
  const _RetryCard({required this.title, required this.onRetry});

  final String title;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(32),
        child: Column(
          children: [
            Text(title),
            const SizedBox(height: 12),
            OutlinedButton(onPressed: onRetry, child: const Text('Retry')),
          ],
        ),
      ),
    );
  }
}
