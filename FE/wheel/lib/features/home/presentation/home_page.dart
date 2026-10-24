import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../product_spaces/domain/product_space.dart';
import '../../product_spaces/presentation/product_spaces_controller.dart';
import '../../product_spaces/presentation/product_spaces_state.dart';
import '../../session/presentation/session_controller.dart';
import '../../session/presentation/session_state.dart';
import '../../members/presentation/invitations_panel.dart';

class HomePage extends ConsumerWidget {
  const HomePage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final session = ref.watch(sessionControllerProvider);
    final user = switch (session) {
      SessionAuthenticated(:final user) => user,
      _ => throw StateError('Home requires an authenticated session.'),
    };
    final productSpaces = ref.watch(productSpacesControllerProvider);
    final canCreate = switch (productSpaces) {
      ProductSpacesEmpty(:final canCreate) => canCreate,
      ProductSpacesData(:final value) => value.canCreate,
      _ => false,
    };

    return Scaffold(
      appBar: AppBar(
        title: const Text('Release Name Wheel'),
        actions: [
          if (user.systemRole == 'SystemAdmin')
            IconButton(
              tooltip: 'Accounts',
              onPressed: () => context.go('/admin/users'),
              icon: const Icon(Icons.manage_accounts_outlined),
            ),
          IconButton(
            tooltip: 'Change password',
            onPressed: () => context.go('/account/password'),
            icon: const Icon(Icons.password),
          ),
          if (MediaQuery.sizeOf(context).width > 600)
            Padding(
              padding: const EdgeInsets.symmetric(horizontal: 12),
              child: Center(child: Text(user.displayName)),
            ),
          IconButton(
            tooltip: 'Sign out',
            onPressed: ref.read(sessionControllerProvider.notifier).logout,
            icon: const Icon(Icons.logout),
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
              if (user.systemRole == 'Member' || user.systemRole == 'User')
                const InvitationsPanel(),
              Row(
                children: [
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(
                          'Product spaces',
                          style: Theme.of(context).textTheme.headlineMedium,
                        ),
                        const SizedBox(height: 4),
                        Text('${user.email} · ${user.systemRole}'),
                      ],
                    ),
                  ),
                  if (canCreate)
                    FilledButton.icon(
                      key: const ValueKey('create-product-space'),
                      onPressed: () => _showNameDialog(context, ref),
                      icon: const Icon(Icons.add),
                      label: const Text('Create'),
                    ),
                ],
              ),
              const SizedBox(height: 24),
              _ProductSpacesBody(state: productSpaces),
            ],
          ),
        ),
      ),
    );
  }

  static Future<void> _showNameDialog(
    BuildContext context,
    WidgetRef ref, {
    ProductSpace? productSpace,
  }) async {
    final controller = TextEditingController(text: productSpace?.name);
    final name = await showDialog<String>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: Text(productSpace == null ? 'Create product space' : 'Rename'),
        content: TextField(
          controller: controller,
          autofocus: true,
          maxLength: 120,
          decoration: const InputDecoration(labelText: 'Name'),
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialogContext),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () {
              final value = controller.text.trim();
              if (value.length >= 3) {
                Navigator.pop(dialogContext, value);
              }
            },
            child: const Text('Save'),
          ),
        ],
      ),
    );
    controller.dispose();
    if (name == null || !context.mounted) {
      return;
    }

    final result = productSpace == null
        ? await ref.read(productSpacesControllerProvider.notifier).create(name)
        : await ref
              .read(productSpacesControllerProvider.notifier)
              .rename(productSpace, name);
    if (context.mounted) {
      _showResult(context, result);
    }
  }

  static Future<void> _archive(
    BuildContext context,
    WidgetRef ref,
    ProductSpace productSpace,
  ) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Archive product space?'),
        content: Text('${productSpace.name} will become read-only in the MVP.'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(dialogContext, false),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(dialogContext, true),
            child: const Text('Archive'),
          ),
        ],
      ),
    );
    if (confirmed != true || !context.mounted) {
      return;
    }

    final result = await ref
        .read(productSpacesControllerProvider.notifier)
        .archive(productSpace);
    if (context.mounted) {
      _showResult(context, result);
    }
  }

  static void _showResult(
    BuildContext context,
    ProductSpaceMutationResult result,
  ) {
    ScaffoldMessenger.of(context).showSnackBar(
      SnackBar(
        content: Text(result.message),
        backgroundColor: result.status == ProductSpaceMutationStatus.failure
            ? Theme.of(context).colorScheme.error
            : null,
      ),
    );
  }
}

class _ProductSpacesBody extends ConsumerWidget {
  const _ProductSpacesBody({required this.state});

  final ProductSpacesState state;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return switch (state) {
      ProductSpacesLoading() => const Center(
        child: Padding(
          padding: EdgeInsets.all(48),
          child: CircularProgressIndicator(),
        ),
      ),
      ProductSpacesEmpty(:final canCreate) => _MessageCard(
        icon: Icons.dashboard_customize_outlined,
        title: 'No product spaces yet',
        message: canCreate
            ? 'Create your first Product Space.'
            : 'Your spaces appear here after you accept an invitation from a manager.',
      ),
      ProductSpacesForbidden() => const _MessageCard(
        icon: Icons.lock_outline,
        title: 'Access forbidden',
        message: 'Your account cannot list product spaces.',
      ),
      ProductSpacesOffline() => _RetryCard(
        title: 'You are offline',
        onRetry: ref.read(productSpacesControllerProvider.notifier).load,
      ),
      ProductSpacesFailure(:final message) => _RetryCard(
        title: message,
        onRetry: ref.read(productSpacesControllerProvider.notifier).load,
      ),
      ProductSpacesData(:final value) => Column(
        children: value.items
            .map(
              (productSpace) => Padding(
                padding: const EdgeInsets.only(bottom: 12),
                child: _ProductSpaceCard(
                  productSpace: productSpace,
                  onRename: () => HomePage._showNameDialog(
                    context,
                    ref,
                    productSpace: productSpace,
                  ),
                  onArchive: () =>
                      HomePage._archive(context, ref, productSpace),
                ),
              ),
            )
            .toList(),
      ),
    };
  }
}

class _ProductSpaceCard extends StatelessWidget {
  const _ProductSpaceCard({
    required this.productSpace,
    required this.onRename,
    required this.onArchive,
  });

  final ProductSpace productSpace;
  final VoidCallback onRename;
  final VoidCallback onArchive;

  @override
  Widget build(BuildContext context) {
    return Card(
      key: ValueKey('product-space-${productSpace.id}'),
      child: ListTile(
        contentPadding: const EdgeInsets.symmetric(
          horizontal: 20,
          vertical: 10,
        ),
        leading: Icon(
          productSpace.isArchived ? Icons.archive_outlined : Icons.hub_outlined,
        ),
        title: Text(productSpace.name),
        subtitle: Text(
          '${productSpace.managerName == null ? '' : 'Manager: ${productSpace.managerName}\n'}${productSpace.isArchived ? '${productSpace.slug} · Archived' : productSpace.slug}',
        ),
        onTap: productSpace.isArchived
            ? null
            : () => context.go('/projects/${productSpace.id}'),
        trailing: Wrap(
          spacing: 8,
          crossAxisAlignment: WrapCrossAlignment.center,
          children: [
            if (!productSpace.isArchived)
              TextButton(
                onPressed: () => context.go('/projects/${productSpace.id}'),
                child: const Text('Open'),
              ),
            if (productSpace.canManage)
              PopupMenuButton<String>(
                tooltip: 'Project actions',
                onSelected: (action) {
                  if (action == 'rename') {
                    onRename();
                  } else if (action == 'archive') {
                    onArchive();
                  }
                },
                itemBuilder: (context) => [
                  const PopupMenuItem(value: 'rename', child: Text('Rename')),
                  if (!productSpace.isArchived)
                    const PopupMenuItem(
                      value: 'archive',
                      child: Text('Archive'),
                    ),
                ],
              ),
          ],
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
            Text(title, textAlign: TextAlign.center),
            const SizedBox(height: 12),
            OutlinedButton(onPressed: onRetry, child: const Text('Retry')),
          ],
        ),
      ),
    );
  }
}
