import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import '../../session/presentation/account_form_page.dart';
import '../domain/project_membership.dart';
import 'members_controller.dart';
import 'members_state.dart';

class MembersPage extends ConsumerWidget {
  const MembersPage({required this.projectId, super.key});
  final String projectId;

  Future<void> _invite(
    BuildContext context,
    WidgetRef ref, [
    String? preset,
  ]) async {
    String? email = preset;
    email ??= await showDialog<String>(
      context: context,
      builder: (_) => const _InvitationDialog(),
    );
    if (email == null || !context.mounted) return;
    final result = await ref
        .read(membersControllerProvider(projectId).notifier)
        .add(email, 'Member');
    if (context.mounted) {
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(SnackBar(content: Text(result.message)));
    }
  }

  Future<void> _revoke(
    BuildContext context,
    WidgetRef ref,
    ProjectMembership member,
  ) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(member.isPending ? 'Cancel invitation?' : 'Revoke access?'),
        content: Text(
          '${member.email} will no longer have access to this Product Space.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Keep'),
          ),
          FilledButton(
            key: const ValueKey('confirm-revoke'),
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Confirm'),
          ),
        ],
      ),
    );
    if (confirmed != true || !context.mounted) return;
    final result = await ref
        .read(membersControllerProvider(projectId).notifier)
        .revoke(member);
    if (context.mounted) {
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(SnackBar(content: Text(result.message)));
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final provider = membersControllerProvider(projectId);
    final state = ref.watch(provider);
    return Scaffold(
      appBar: AppBar(
        title: const Text('Members'),
        leading: IconButton(
          tooltip: 'Manage round',
          onPressed: () => context.go('/projects/$projectId/manage'),
          icon: const Icon(Icons.arrow_back),
        ),
        actions: [
          IconButton(
            tooltip: 'Refresh',
            onPressed: ref.read(provider.notifier).load,
            icon: const Icon(Icons.refresh),
          ),
        ],
      ),
      body: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 950),
          child: ListView(
            padding: const EdgeInsets.all(24),
            children: [
              Row(
                children: [
                  Expanded(
                    child: Text(
                      'Project members',
                      style: Theme.of(context).textTheme.headlineMedium,
                    ),
                  ),
                  FilledButton.icon(
                    key: const ValueKey('invite-member'),
                    onPressed: () => _invite(context, ref),
                    icon: const Icon(Icons.person_add_outlined),
                    label: const Text('Invite'),
                  ),
                ],
              ),
              const SizedBox(height: 20),
              switch (state) {
                MembersLoading() => const Center(
                  child: CircularProgressIndicator(),
                ),
                MembersEmpty() => const Text(
                  'No participants yet. Invite a Member using their @foundationsoft.com email.',
                ),
                MembersForbidden() => const Text(
                  'Only the owner manager or administrator can manage members.',
                ),
                MembersOffline() => const Text(
                  'You are offline. Use Refresh to retry.',
                ),
                MembersFailure(:final message) => Text(message),
                MembersData(:final items) => Column(
                  children: [
                    for (final member in items)
                      Card(
                        key: ValueKey('membership-${member.id}'),
                        child: Padding(
                          padding: const EdgeInsets.all(16),
                          child: Column(
                            crossAxisAlignment: CrossAxisAlignment.stretch,
                            children: [
                              Text(
                                member.displayName ??
                                    (member.status == 'Declined'
                                        ? 'Declined invitation'
                                        : 'Pending invitation'),
                                style: Theme.of(context).textTheme.titleMedium,
                              ),
                              Text(member.email),
                              const SizedBox(height: 8),
                              Wrap(
                                spacing: 12,
                                crossAxisAlignment: WrapCrossAlignment.center,
                                children: [
                                  Chip(
                                    label: Text(
                                      member.role == 'Manager'
                                          ? 'Creator'
                                          : member.status == 'Active'
                                          ? 'Accepted'
                                          : member.status,
                                    ),
                                  ),
                                  if (member.role != 'Manager' &&
                                      member.status != 'Declined')
                                    TextButton(
                                      onPressed: () =>
                                          _revoke(context, ref, member),
                                      child: Text(
                                        member.isPending
                                            ? 'Cancel invitation'
                                            : 'Revoke access',
                                      ),
                                    ),
                                  if (member.status == 'Declined' &&
                                      !items.any(
                                        (item) =>
                                            item.email == member.email &&
                                            (item.status == 'Pending' ||
                                                item.status == 'Active'),
                                      ))
                                    TextButton(
                                      onPressed: () =>
                                          _invite(context, ref, member.email),
                                      child: const Text('Invite again'),
                                    ),
                                ],
                              ),
                            ],
                          ),
                        ),
                      ),
                  ],
                ),
              },
            ],
          ),
        ),
      ),
    );
  }
}

class _InvitationDialog extends StatefulWidget {
  const _InvitationDialog();
  @override
  State<_InvitationDialog> createState() => _InvitationDialogState();
}

class _InvitationDialogState extends State<_InvitationDialog> {
  final _email = TextEditingController();
  final _form = GlobalKey<FormState>();
  @override
  void dispose() {
    _email.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: const Text('Invite member'),
    content: Form(
      key: _form,
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const Text(
            'The member accepts the invitation in the application after signing up. No email is sent.',
          ),
          TextFormField(
            key: const ValueKey('invitation-email'),
            controller: _email,
            autofocus: true,
            decoration: const InputDecoration(labelText: 'Email'),
            validator: companyEmailError,
          ),
        ],
      ),
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: const Text('Cancel'),
      ),
      FilledButton(
        key: const ValueKey('save-invitation'),
        onPressed: () {
          if (_form.currentState!.validate()) {
            Navigator.pop(context, _email.text.trim());
          }
        },
        child: const Text('Invite'),
      ),
    ],
  );
}
