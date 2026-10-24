import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../rounds/domain/release_round.dart';
import '../domain/own_submission.dart';
import 'submission_controller.dart';
import 'submission_state.dart';

class SubmissionPanel extends ConsumerWidget {
  const SubmissionPanel({required this.round, super.key});

  final ReleaseRound round;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final provider = submissionControllerProvider(round.id);
    final state = ref.watch(provider);

    return Card(
      key: const ValueKey('submission-panel'),
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: switch (state) {
          SubmissionLoading() => const Center(
            child: CircularProgressIndicator(),
          ),
          SubmissionData(:final value) => _SubmissionContent(
            round: round,
            value: value,
          ),
          SubmissionForbidden() => const _PanelMessage(
            icon: Icons.lock_outline,
            message: 'Your proposal is unavailable for this project.',
          ),
          SubmissionOffline() => _RetryMessage(
            message: 'Your proposal is unavailable while offline.',
            onRetry: ref.read(provider.notifier).load,
          ),
          SubmissionFailure(:final message) => _RetryMessage(
            message: message,
            onRetry: ref.read(provider.notifier).load,
          ),
        },
      ),
    );
  }
}

class _SubmissionContent extends ConsumerWidget {
  const _SubmissionContent({required this.round, required this.value});

  final ReleaseRound round;
  final OwnSubmissionState value;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final submission = value.submission;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          children: [
            const Icon(Icons.lightbulb_outline),
            const SizedBox(width: 10),
            Expanded(
              child: Text(
                'Your proposal',
                style: Theme.of(context).textTheme.titleLarge,
              ),
            ),
          ],
        ),
        const SizedBox(height: 16),
        if (submission == null)
          const Text('You have not proposed a release name yet.')
        else
          SelectableText(
            submission.proposedName,
            key: const ValueKey('own-proposal-name'),
            style: Theme.of(context).textTheme.headlineSmall,
          ),
        const SizedBox(height: 16),
        if (value.canSubmit)
          Wrap(
            spacing: 12,
            runSpacing: 8,
            children: [
              FilledButton.icon(
                key: const ValueKey('edit-submission'),
                onPressed: () => _edit(context, ref, submission),
                icon: Icon(submission == null ? Icons.add : Icons.edit),
                label: Text(submission == null ? 'Propose a name' : 'Edit'),
              ),
              if (submission != null)
                TextButton.icon(
                  key: const ValueKey('delete-submission'),
                  onPressed: () => _delete(context, ref),
                  icon: const Icon(Icons.delete_outline),
                  label: const Text('Delete'),
                ),
            ],
          )
        else
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              const Icon(Icons.lock_outline, size: 20),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  value.readOnlyReason ?? 'Your proposal is read-only.',
                  key: const ValueKey('submission-read-only-reason'),
                ),
              ),
            ],
          ),
      ],
    );
  }

  Future<void> _edit(
    BuildContext context,
    WidgetRef ref,
    OwnSubmission? existing,
  ) async {
    final proposedName = await showDialog<String>(
      context: context,
      builder: (context) => _SubmissionDialog(
        requiredLetter: round.requiredLetter,
        initialValue: existing?.proposedName,
      ),
    );
    if (proposedName == null || !context.mounted) {
      return;
    }

    final result = await ref
        .read(submissionControllerProvider(round.id).notifier)
        .save(proposedName, existingSubmissionId: existing?.id);
    if (context.mounted) {
      _showResult(context, result);
    }
  }

  Future<void> _delete(BuildContext context, WidgetRef ref) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Delete your proposal?'),
        content: const Text(
          'You can submit another name while the round remains open.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialogContext, false),
            child: const Text('Keep proposal'),
          ),
          FilledButton(
            key: const ValueKey('confirm-delete-submission'),
            onPressed: () => Navigator.pop(dialogContext, true),
            child: const Text('Delete'),
          ),
        ],
      ),
    );
    if (confirmed != true || !context.mounted) {
      return;
    }

    final result = await ref
        .read(submissionControllerProvider(round.id).notifier)
        .delete();
    if (context.mounted) {
      _showResult(context, result);
    }
  }

  static void _showResult(
    BuildContext context,
    SubmissionMutationResult result,
  ) {
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(result.message),
        backgroundColor: result.status == SubmissionMutationStatus.failure
            ? Theme.of(context).colorScheme.error
            : null,
      ),
    );
  }
}

class _SubmissionDialog extends StatefulWidget {
  const _SubmissionDialog({
    required this.requiredLetter,
    required this.initialValue,
  });

  final String requiredLetter;
  final String? initialValue;

  @override
  State<_SubmissionDialog> createState() => _SubmissionDialogState();
}

class _SubmissionDialogState extends State<_SubmissionDialog> {
  late final TextEditingController _controller;
  final _formKey = GlobalKey<FormState>();

  @override
  void initState() {
    super.initState();
    _controller = TextEditingController(text: widget.initialValue);
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: Text(widget.initialValue == null ? 'Propose a name' : 'Edit name'),
      content: SizedBox(
        width: 440,
        child: Form(
          key: _formKey,
          child: TextFormField(
            key: const ValueKey('submission-name'),
            controller: _controller,
            autofocus: true,
            maxLength: 40,
            decoration: InputDecoration(
              labelText: 'Release name',
              helperText: 'Must start with ${widget.requiredLetter}.',
            ),
            validator: (value) =>
                validateSubmissionName(value ?? '', widget.requiredLetter),
            onFieldSubmitted: (_) => _submit(),
          ),
        ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.pop(context),
          child: const Text('Cancel'),
        ),
        FilledButton(
          key: const ValueKey('save-submission'),
          onPressed: _submit,
          child: const Text('Save'),
        ),
      ],
    );
  }

  void _submit() {
    if (_formKey.currentState?.validate() != true) {
      return;
    }
    Navigator.pop(context, _collapseWhitespace(_controller.text));
  }
}

String? validateSubmissionName(String value, String requiredLetter) {
  final normalized = _collapseWhitespace(value);
  final length = normalized.characters.length;
  if (length < 2 || length > 40) {
    return 'Enter between 2 and 40 characters.';
  }
  final allowed = RegExp(r"^[\p{L}\p{M}\p{Nd} '\u2019-]+$", unicode: true);
  if (!allowed.hasMatch(normalized)) {
    return 'Use letters, numbers, spaces, hyphens, or apostrophes only.';
  }
  if (normalized.characters.first.toUpperCase() !=
      requiredLetter.toUpperCase()) {
    return 'The name must start with ${requiredLetter.toUpperCase()}.';
  }
  return null;
}

String _collapseWhitespace(String value) {
  return value.trim().replaceAll(RegExp(r'\s+', unicode: true), ' ');
}

class _PanelMessage extends StatelessWidget {
  const _PanelMessage({required this.icon, required this.message});

  final IconData icon;
  final String message;

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Icon(icon),
        const SizedBox(width: 12),
        Expanded(child: Text(message)),
      ],
    );
  }
}

class _RetryMessage extends StatelessWidget {
  const _RetryMessage({required this.message, required this.onRetry});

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
