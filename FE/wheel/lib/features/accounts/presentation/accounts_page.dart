import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import '../../../core/network/network_providers.dart';
import '../../../core/errors/api_problem.dart';
import '../../session/presentation/session_controller.dart';
import '../../session/presentation/session_state.dart';

final accountsProvider = FutureProvider.autoDispose<List<Map<String, dynamic>>>(
  (ref) async {
    final response = await ref
        .watch(apiClientProvider)
        .get('/api/v1/admin/users');
    return (response.body as List)
        .map((item) => Map<String, dynamic>.from(item as Map))
        .toList();
  },
);

class AccountsPage extends ConsumerWidget {
  const AccountsPage({super.key});

  Future<void> _update(
    BuildContext context,
    WidgetRef ref,
    Map<String, dynamic> user,
    String action,
  ) async {
    String? role;
    String? password;
    if (action == 'role') {
      role = user['role'] == 'Member' ? 'Manager' : 'Member';
      final confirmed = await showDialog<bool>(
        context: context,
        builder: (context) => AlertDialog(
          title: Text('Change role to $role?'),
          content: Text(
            role == 'Manager'
                ? 'This withdraws all participation access and pending invitations in other spaces.'
                : 'All Product Spaces created by this manager must first be archived.',
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(context, false),
              child: const Text('Cancel'),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(context, true),
              child: const Text('Change role'),
            ),
          ],
        ),
      );
      if (confirmed != true) return;
    } else if (action == 'reset') {
      password = await showDialog<String>(
        context: context,
        builder: (_) => const _TemporaryPasswordDialog(),
      );
      if (password == null) return;
      if (password.length < 8) {
        if (context.mounted) {
          ScaffoldMessenger.of(context).showSnackBar(
            const SnackBar(content: Text('Use at least 8 characters.')),
          );
        }
        return;
      }
    } else {
      final confirmed = await showDialog<bool>(
        context: context,
        builder: (context) => AlertDialog(
          title: Text(
            user['isActive'] == true
                ? 'Deactivate account?'
                : 'Activate account?',
          ),
          content: const Text(
            'Existing results and history are preserved. Account access changes immediately.',
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(context, false),
              child: const Text('Cancel'),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(context, true),
              child: const Text('Confirm'),
            ),
          ],
        ),
      );
      if (confirmed != true) return;
    }
    try {
      final api = ref.read(apiClientProvider);
      if (action == 'reset') {
        await api.post(
          '/api/v1/admin/users/${user['id']}/reset-password',
          body: {'temporaryPassword': password},
        );
      } else {
        await api.patch(
          '/api/v1/admin/users/${user['id']}',
          body: action == 'role'
              ? {'role': role}
              : {'isActive': user['isActive'] != true},
        );
      }
      ref.invalidate(accountsProvider);
      if (context.mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content: Text(
              'Account updated. Existing sessions were invalidated.',
            ),
          ),
        );
      }
    } on Object catch (error) {
      if (context.mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text(
              error is ApiException
                  ? error.problem.title
                  : 'Could not update account. Try again.',
            ),
          ),
        );
      }
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final session = ref.watch(sessionControllerProvider);
    if (session is! SessionAuthenticated ||
        session.user.systemRole != 'SystemAdmin') {
      return Scaffold(
        appBar: AppBar(title: const Text('Accounts')),
        body: const Center(child: Text('Administrator access required.')),
      );
    }
    return Scaffold(
      appBar: AppBar(
        title: const Text('Accounts'),
        leading: IconButton(
          tooltip: 'Home',
          onPressed: () => context.go('/'),
          icon: const Icon(Icons.home_outlined),
        ),
        actions: [
          IconButton(
            tooltip: 'Refresh',
            onPressed: () => ref.invalidate(accountsProvider),
            icon: const Icon(Icons.refresh),
          ),
        ],
      ),
      body: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 960),
          child: ref
              .watch(accountsProvider)
              .when(
                loading: () => const Center(child: CircularProgressIndicator()),
                error: (error, _) => Center(
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Text(
                        error is ApiException
                            ? error.problem.title
                            : 'Accounts unavailable.',
                      ),
                      TextButton(
                        onPressed: () => ref.invalidate(accountsProvider),
                        child: const Text('Retry'),
                      ),
                    ],
                  ),
                ),
                data: (users) => ListView(
                  padding: const EdgeInsets.all(24),
                  children: [
                    Text(
                      'Application accounts',
                      style: Theme.of(context).textTheme.headlineMedium,
                    ),
                    const Padding(
                      padding: EdgeInsets.symmetric(vertical: 12),
                      child: Text(
                        'Users register with their @foundationsoft.com email. Manage their role, access and password here.',
                      ),
                    ),
                    for (final user in users)
                      Card(
                        child: ListTile(
                          title: Text(user['displayName'] as String),
                          subtitle: Text(
                            '${user['email']}\n${user['role']} · ${user['isActive'] == true ? 'Active' : 'Inactive'}${user['mustChangePassword'] == true ? ' · Password change required' : ''}',
                          ),
                          isThreeLine: true,
                          trailing: user['role'] == 'SystemAdmin'
                              ? const Tooltip(
                                  message: 'Unique administrator',
                                  child: Icon(Icons.verified_user_outlined),
                                )
                              : PopupMenuButton<String>(
                                  tooltip: 'Account actions',
                                  onSelected: (action) =>
                                      _update(context, ref, user, action),
                                  itemBuilder: (_) => [
                                    const PopupMenuItem(
                                      value: 'role',
                                      child: Text('Change role'),
                                    ),
                                    PopupMenuItem(
                                      value: 'active',
                                      child: Text(
                                        user['isActive'] == true
                                            ? 'Deactivate'
                                            : 'Activate',
                                      ),
                                    ),
                                    const PopupMenuItem(
                                      value: 'reset',
                                      child: Text('Reset password'),
                                    ),
                                  ],
                                ),
                        ),
                      ),
                  ],
                ),
              ),
        ),
      ),
    );
  }
}

class _TemporaryPasswordDialog extends StatefulWidget {
  const _TemporaryPasswordDialog();
  @override
  State<_TemporaryPasswordDialog> createState() =>
      _TemporaryPasswordDialogState();
}

class _TemporaryPasswordDialogState extends State<_TemporaryPasswordDialog> {
  final _password = TextEditingController();
  final _form = GlobalKey<FormState>();
  @override
  void dispose() {
    _password.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: const Text('Set temporary password'),
    content: Form(
      key: _form,
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const Text(
            'Communicate it separately. A new password will be required at the next login.',
          ),
          TextFormField(
            controller: _password,
            obscureText: true,
            decoration: const InputDecoration(labelText: 'Temporary password'),
            validator: (value) => value == null || value.length < 8
                ? 'Use at least 8 characters.'
                : null,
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
        onPressed: () {
          if (_form.currentState!.validate()) {
            Navigator.pop(context, _password.text);
          }
        },
        child: const Text('Reset password'),
      ),
    ],
  );
}
