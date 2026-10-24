import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../rounds/domain/release_round.dart';
import '../../rounds/presentation/round_controller.dart';
import '../../rounds/presentation/round_state.dart';
import '../../rounds/presentation/round_summary_card.dart';
import '../../rounds/presentation/round_polling.dart';
import '../../submissions/presentation/participation_panel.dart';

class ManagerDashboardPage extends ConsumerWidget {
  const ManagerDashboardPage({required this.projectId, super.key});

  final String projectId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    ref.watch(roundPollingProvider(projectId));
    final provider = roundControllerProvider(projectId);
    final state = ref.watch(provider);

    return Scaffold(
      appBar: AppBar(
        leading: IconButton(
          tooltip: 'Project round',
          onPressed: () => context.go('/projects/$projectId'),
          icon: const Icon(Icons.arrow_back),
        ),
        title: const Text('Manager dashboard'),
        actions: [
          TextButton.icon(
            onPressed: () => context.go('/projects/$projectId/history'),
            icon: const Icon(Icons.history_outlined),
            label: const Text('History'),
          ),
          TextButton.icon(
            onPressed: () => context.go('/projects/$projectId/members'),
            icon: const Icon(Icons.group_outlined),
            label: const Text('Members'),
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
                'Round controls',
                style: Theme.of(context).textTheme.headlineMedium,
              ),
              const SizedBox(height: 4),
              Text('Project: $projectId'),
              const SizedBox(height: 24),
              _DashboardBody(projectId: projectId, state: state),
            ],
          ),
        ),
      ),
    );
  }
}

class _DashboardBody extends ConsumerWidget {
  const _DashboardBody({required this.projectId, required this.state});

  final String projectId;
  final RoundState state;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return switch (state) {
      RoundLoading() => const Center(
        child: Padding(
          padding: EdgeInsets.all(48),
          child: CircularProgressIndicator(),
        ),
      ),
      RoundEmpty(:final suggestedLetter, :final canManage) =>
        canManage
            ? _EmptyManagerState(
                suggestedLetter: suggestedLetter,
                onCreate: () => _configure(
                  context,
                  ref,
                  projectId,
                  suggestedLetter: suggestedLetter,
                ),
              )
            : const _MessageCard(
                icon: Icons.lock_outline,
                title: 'Manager access required',
                message: 'Only project managers can control the round.',
              ),
      RoundData(:final overview) =>
        overview.canManage
            ? _ActiveRoundControls(
                projectId: projectId,
                round: overview.activeRound!,
                suggestedLetter: overview.suggestedLetter,
              )
            : const _MessageCard(
                icon: Icons.lock_outline,
                title: 'Manager access required',
                message: 'Only project managers can control the round.',
              ),
      RoundForbidden() => const _MessageCard(
        icon: Icons.lock_outline,
        title: 'Manager access required',
        message: 'The project is unavailable or you are not a manager.',
      ),
      RoundOffline() => _RetryCard(
        title: 'You are offline',
        onRetry: ref.read(roundControllerProvider(projectId).notifier).load,
      ),
      RoundFailure(:final message) => _RetryCard(
        title: message,
        onRetry: ref.read(roundControllerProvider(projectId).notifier).load,
      ),
    };
  }

  static Future<void> _configure(
    BuildContext context,
    WidgetRef ref,
    String projectId, {
    String? suggestedLetter,
    ReleaseRound? round,
  }) async {
    final configuration = await showDialog<RoundConfiguration>(
      context: context,
      builder: (context) => _RoundConfigurationDialog(
        suggestedLetter: suggestedLetter,
        round: round,
      ),
    );
    if (configuration == null || !context.mounted) {
      return;
    }

    final controller = ref.read(roundControllerProvider(projectId).notifier);
    final result = round == null
        ? await controller.create(configuration)
        : await controller.update(round, configuration);
    if (context.mounted) {
      _showResult(context, result);
    }
  }

  static void _showResult(BuildContext context, RoundMutationResult result) {
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(result.message),
        backgroundColor: result.status == RoundMutationStatus.failure
            ? Theme.of(context).colorScheme.error
            : null,
      ),
    );
  }
}

class _EmptyManagerState extends StatelessWidget {
  const _EmptyManagerState({
    required this.suggestedLetter,
    required this.onCreate,
  });

  final String? suggestedLetter;
  final VoidCallback onCreate;

  @override
  Widget build(BuildContext context) {
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(32),
        child: Column(
          children: [
            const Icon(Icons.add_circle_outline, size: 44),
            const SizedBox(height: 12),
            Text(
              'No active round',
              style: Theme.of(context).textTheme.titleLarge,
            ),
            const SizedBox(height: 8),
            Text(
              suggestedLetter == null
                  ? 'The previous round used Z. Choose the next letter explicitly.'
                  : 'Suggested next letter: $suggestedLetter',
              textAlign: TextAlign.center,
            ),
            const SizedBox(height: 20),
            FilledButton.icon(
              key: const ValueKey('create-round'),
              onPressed: onCreate,
              icon: const Icon(Icons.add),
              label: const Text('Create draft'),
            ),
          ],
        ),
      ),
    );
  }
}

class _ActiveRoundControls extends ConsumerWidget {
  const _ActiveRoundControls({
    required this.projectId,
    required this.round,
    this.suggestedLetter,
  });

  final String projectId;
  final ReleaseRound round;
  final String? suggestedLetter;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        RoundSummaryCard(round: round),
        const SizedBox(height: 16),
        Wrap(
          alignment: WrapAlignment.end,
          spacing: 12,
          runSpacing: 12,
          children: [
            if (round.status == 'Completed')
              FilledButton.icon(
                key: const ValueKey('create-round'),
                onPressed: () => _DashboardBody._configure(
                  context,
                  ref,
                  projectId,
                  suggestedLetter: suggestedLetter,
                ),
                icon: const Icon(Icons.add),
                label: const Text('Create next round'),
              ),
            if (round.canConfigure)
              OutlinedButton.icon(
                key: const ValueKey('configure-round'),
                onPressed: () => _DashboardBody._configure(
                  context,
                  ref,
                  projectId,
                  round: round,
                ),
                icon: const Icon(Icons.tune),
                label: const Text('Configure'),
              ),
            if (round.canOpen)
              FilledButton.icon(
                key: const ValueKey('open-round'),
                onPressed: () => _transition(
                  context,
                  ref,
                  (controller) => controller.open(round),
                ),
                icon: const Icon(Icons.lock_open_outlined),
                label: const Text('Open round'),
              ),
            if (round.canLock)
              FilledButton.icon(
                key: const ValueKey('lock-round'),
                onPressed: () => _confirmTransition(
                  context,
                  ref,
                  title: 'Lock round?',
                  message:
                      'Participants will no longer be able to change proposals.',
                  confirmLabel: 'Lock',
                  operation: (controller) => controller.lock(round),
                ),
                icon: const Icon(Icons.lock_outline),
                label: const Text('Lock round'),
              ),
            if (round.canStartDraw)
              FilledButton.icon(
                key: const ValueKey('start-draw'),
                onPressed: () => _confirmTransition(
                  context,
                  ref,
                  title: 'Start draw?',
                  message:
                      'The server will select one of ${round.candidateCount} active proposals. Proposals will be locked immediately.',
                  confirmLabel: 'Start draw',
                  operation: (controller) => controller.startDraw(round),
                ),
                icon: const Icon(Icons.casino_outlined),
                label: const Text('Start draw'),
              ),
            if (round.canCancel)
              TextButton.icon(
                key: const ValueKey('cancel-round'),
                onPressed: () => _confirmTransition(
                  context,
                  ref,
                  title: 'Cancel round?',
                  message: 'This ends the current round and cannot be undone.',
                  confirmLabel: 'Cancel round',
                  operation: (controller) => controller.cancel(round),
                ),
                icon: const Icon(Icons.cancel_outlined),
                label: const Text('Cancel'),
              ),
          ],
        ),
        const SizedBox(height: 16),
        ParticipationPanel(roundId: round.id),
      ],
    );
  }

  Future<void> _confirmTransition(
    BuildContext context,
    WidgetRef ref, {
    required String title,
    required String message,
    required String confirmLabel,
    required Future<RoundMutationResult> Function(RoundController) operation,
  }) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: Text(title),
        content: Text(message),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialogContext, false),
            child: const Text('Keep round'),
          ),
          FilledButton(
            key: const ValueKey('confirm-round-transition'),
            onPressed: () => Navigator.pop(dialogContext, true),
            child: Text(confirmLabel),
          ),
        ],
      ),
    );
    if (confirmed == true && context.mounted) {
      await _transition(context, ref, operation);
    }
  }

  Future<void> _transition(
    BuildContext context,
    WidgetRef ref,
    Future<RoundMutationResult> Function(RoundController) operation,
  ) async {
    final result = await operation(
      ref.read(roundControllerProvider(projectId).notifier),
    );
    if (context.mounted) {
      _DashboardBody._showResult(context, result);
    }
  }
}

class _RoundConfigurationDialog extends StatefulWidget {
  const _RoundConfigurationDialog({this.suggestedLetter, this.round});

  final String? suggestedLetter;
  final ReleaseRound? round;

  @override
  State<_RoundConfigurationDialog> createState() =>
      _RoundConfigurationDialogState();
}

class _RoundConfigurationDialogState extends State<_RoundConfigurationDialog> {
  late final TextEditingController _letterController;
  late final TextEditingController _promptController;
  late final TextEditingController _deadlineController;
  late int _spinDurationMs;
  String? _error;

  @override
  void initState() {
    super.initState();
    final round = widget.round;
    _letterController = TextEditingController(
      text: round?.requiredLetter ?? widget.suggestedLetter ?? '',
    );
    _promptController = TextEditingController(text: round?.prompt);
    _deadlineController = TextEditingController(
      text: round?.deadlineAtUtc?.toUtc().toIso8601String() ?? '',
    );
    _spinDurationMs = round?.spinDurationMs ?? 5000;
  }

  @override
  void dispose() {
    _letterController.dispose();
    _promptController.dispose();
    _deadlineController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: Text(
        widget.round == null ? 'Create draft round' : 'Configure round',
      ),
      content: SizedBox(
        width: 460,
        child: SingleChildScrollView(
          child: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              TextField(
                key: const ValueKey('round-letter'),
                controller: _letterController,
                autofocus: true,
                maxLength: 1,
                textCapitalization: TextCapitalization.characters,
                decoration: const InputDecoration(labelText: 'Required letter'),
              ),
              TextField(
                key: const ValueKey('round-prompt'),
                controller: _promptController,
                maxLength: 500,
                decoration: const InputDecoration(
                  labelText: 'Prompt (optional)',
                ),
              ),
              DropdownButtonFormField<int>(
                key: const ValueKey('round-spin-duration'),
                initialValue: _spinDurationMs,
                decoration: const InputDecoration(labelText: 'Spin duration'),
                items: const [3000, 5000, 7000, 10000, 15000]
                    .map(
                      (value) => DropdownMenuItem(
                        value: value,
                        child: Text('${value ~/ 1000} seconds'),
                      ),
                    )
                    .toList(),
                onChanged: (value) {
                  if (value != null) {
                    setState(() => _spinDurationMs = value);
                  }
                },
              ),
              const SizedBox(height: 16),
              TextField(
                key: const ValueKey('round-deadline'),
                controller: _deadlineController,
                decoration: const InputDecoration(
                  labelText: 'Deadline UTC (optional)',
                  hintText: '2026-09-20T12:00:00Z',
                ),
              ),
              if (_error != null) ...[
                const SizedBox(height: 12),
                Text(
                  _error!,
                  style: TextStyle(color: Theme.of(context).colorScheme.error),
                ),
              ],
            ],
          ),
        ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.pop(context),
          child: const Text('Cancel'),
        ),
        FilledButton(
          key: const ValueKey('save-round-configuration'),
          onPressed: _submit,
          child: const Text('Save'),
        ),
      ],
    );
  }

  void _submit() {
    final letter = _letterController.text.trim().toUpperCase();
    final deadlineText = _deadlineController.text.trim();
    final deadline = deadlineText.isEmpty
        ? null
        : DateTime.tryParse(deadlineText);
    if (!RegExp(r'^[A-Z]$').hasMatch(letter)) {
      setState(() => _error = 'Enter one letter from A to Z.');
      return;
    }
    if (deadlineText.isNotEmpty && deadline == null) {
      setState(() => _error = 'Enter a valid ISO 8601 deadline.');
      return;
    }

    final prompt = _promptController.text.trim();
    Navigator.pop(
      context,
      RoundConfiguration(
        requiredLetter: letter,
        prompt: prompt.isEmpty ? null : prompt,
        spinDurationMs: _spinDurationMs,
        deadlineAtUtc: deadline?.toUtc(),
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
