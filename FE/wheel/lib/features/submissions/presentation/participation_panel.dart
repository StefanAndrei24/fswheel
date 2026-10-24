import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'participation_controller.dart';
import 'participation_state.dart';

class ParticipationPanel extends ConsumerWidget {
  const ParticipationPanel({required this.roundId, super.key});

  final String roundId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final provider = participationControllerProvider(roundId);
    final state = ref.watch(provider);
    return Card(
      key: const ValueKey('participation-panel'),
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: switch (state) {
          ParticipationLoading() => const Center(
            child: CircularProgressIndicator(),
          ),
          ParticipationData(:final summary) => Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  const Icon(Icons.groups_outlined),
                  const SizedBox(width: 10),
                  Expanded(
                    child: Text(
                      'Participation',
                      style: Theme.of(context).textTheme.titleLarge,
                    ),
                  ),
                  Text('${summary.submittedCount}/${summary.eligibleCount}'),
                ],
              ),
              const SizedBox(height: 8),
              Text('Candidates in draw: ${summary.candidateCount}'),
              const Divider(height: 24),
              if (summary.participants.isEmpty)
                const Text('No eligible project members.')
              else
                ...summary.participants.map(
                  (participant) => ListTile(
                    contentPadding: EdgeInsets.zero,
                    leading: Icon(
                      participant.hasSubmitted
                          ? Icons.check_circle
                          : Icons.schedule_outlined,
                      color: participant.hasSubmitted
                          ? Theme.of(context).colorScheme.primary
                          : null,
                    ),
                    title: Text(participant.displayName),
                    subtitle: Text(
                      '${participant.email} · ${participant.role}',
                    ),
                    trailing: Text(
                      participant.hasSubmitted ? 'Submitted' : 'Waiting',
                    ),
                  ),
                ),
              Align(
                alignment: Alignment.centerRight,
                child: TextButton.icon(
                  key: const ValueKey('refresh-participation'),
                  onPressed: ref.read(provider.notifier).load,
                  icon: const Icon(Icons.refresh),
                  label: const Text('Refresh'),
                ),
              ),
            ],
          ),
          ParticipationForbidden() => const Text(
            'Only project managers can view participation.',
          ),
          ParticipationOffline() => _RetryParticipation(
            message: 'Participation is unavailable while offline.',
            onRetry: ref.read(provider.notifier).load,
          ),
          ParticipationFailure(:final message) => _RetryParticipation(
            message: message,
            onRetry: ref.read(provider.notifier).load,
          ),
        },
      ),
    );
  }
}

class _RetryParticipation extends StatelessWidget {
  const _RetryParticipation({required this.message, required this.onRetry});

  final String message;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Expanded(child: Text(message)),
        TextButton(onPressed: onRetry, child: const Text('Retry')),
      ],
    );
  }
}
