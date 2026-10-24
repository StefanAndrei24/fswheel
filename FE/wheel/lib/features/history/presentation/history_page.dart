import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../domain/project_history.dart';
import 'history_controller.dart';
import 'history_state.dart';

class HistoryPage extends ConsumerWidget {
  const HistoryPage({required this.projectId, super.key});

  final String projectId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final provider = historyControllerProvider(projectId);
    final state = ref.watch(provider);
    return Scaffold(
      appBar: AppBar(
        leading: IconButton(
          tooltip: 'Project round',
          onPressed: () => context.go('/projects/$projectId'),
          icon: const Icon(Icons.arrow_back),
        ),
        title: const Text('History'),
      ),
      body: Align(
        alignment: Alignment.topCenter,
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 900),
          child: ListView(
            padding: const EdgeInsets.all(24),
            children: [
              Text(
                'Completed rounds',
                style: Theme.of(context).textTheme.headlineMedium,
              ),
              const SizedBox(height: 4),
              Text('Project: $projectId'),
              const SizedBox(height: 24),
              switch (state) {
                HistoryLoading() => const Center(
                  child: Padding(
                    padding: EdgeInsets.all(48),
                    child: CircularProgressIndicator(),
                  ),
                ),
                HistoryData(:final value) => _HistoryContent(
                  value: value,
                  onPage: ref.read(provider.notifier).loadPage,
                ),
                HistoryForbidden() => const _MessageCard(
                  icon: Icons.lock_outline,
                  message: 'History is unavailable for this project.',
                ),
                HistoryOffline() => _RetryCard(
                  message: 'History is unavailable while offline.',
                  onRetry: () => ref.read(provider.notifier).loadPage(1),
                ),
                HistoryFailure(:final message) => _RetryCard(
                  message: message,
                  onRetry: () => ref.read(provider.notifier).loadPage(1),
                ),
              },
            ],
          ),
        ),
      ),
    );
  }
}

class _HistoryContent extends StatelessWidget {
  const _HistoryContent({required this.value, required this.onPage});

  final ProjectHistoryPage value;
  final ValueChanged<int> onPage;

  @override
  Widget build(BuildContext context) {
    if (value.items.isEmpty) {
      return const _MessageCard(
        icon: Icons.history_outlined,
        message: 'No completed rounds yet.',
      );
    }
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        ...value.items.map((item) => _HistoryCard(item: item)),
        const SizedBox(height: 12),
        Row(
          mainAxisAlignment: MainAxisAlignment.end,
          children: [
            Text('Page ${value.page} of ${value.totalPages}'),
            const SizedBox(width: 16),
            IconButton(
              tooltip: 'Previous page',
              onPressed: value.page > 1 ? () => onPage(value.page - 1) : null,
              icon: const Icon(Icons.chevron_left),
            ),
            IconButton(
              tooltip: 'Next page',
              onPressed: value.page < value.totalPages
                  ? () => onPage(value.page + 1)
                  : null,
              icon: const Icon(Icons.chevron_right),
            ),
          ],
        ),
      ],
    );
  }
}

class _HistoryCard extends StatelessWidget {
  const _HistoryCard({required this.item});

  final ProjectHistoryItem item;

  @override
  Widget build(BuildContext context) {
    return Card(
      key: ValueKey('history-round-${item.roundId}'),
      child: ListTile(
        leading: CircleAvatar(child: Text(item.requiredLetter)),
        title: Text('Round ${item.sequence} · ${item.winningName}'),
        subtitle: Text(
          '${item.candidateCount} candidates · Completed ${item.completedAtUtc.toLocal()}',
        ),
      ),
    );
  }
}

class _MessageCard extends StatelessWidget {
  const _MessageCard({required this.icon, required this.message});

  final IconData icon;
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
            Text(message),
          ],
        ),
      ),
    );
  }
}

class _RetryCard extends StatelessWidget {
  const _RetryCard({required this.message, required this.onRetry});

  final String message;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Row(
          children: [
            Expanded(child: Text(message)),
            TextButton(onPressed: onRetry, child: const Text('Retry')),
          ],
        ),
      ),
    );
  }
}
