import 'dart:async';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/network/network_providers.dart';
import '../../../core/errors/api_problem.dart';
import '../../product_spaces/presentation/product_spaces_controller.dart';

final invitationsProvider =
    FutureProvider.autoDispose<List<Map<String, dynamic>>>((ref) async {
      final response = await ref
          .watch(apiClientProvider)
          .get('/api/v1/me/invitations');
      return (response.body as List)
          .map((item) => Map<String, dynamic>.from(item as Map))
          .toList();
    });

class InvitationsPanel extends ConsumerStatefulWidget {
  const InvitationsPanel({super.key});
  @override
  ConsumerState<InvitationsPanel> createState() => _InvitationsPanelState();
}

class _InvitationsPanelState extends ConsumerState<InvitationsPanel> {
  Timer? _timer;
  String? _busy;
  @override
  void initState() {
    super.initState();
    _timer = Timer.periodic(const Duration(seconds: 5), (_) {
      if (mounted &&
          _busy == null &&
          !ref.read(invitationsProvider).isLoading) {
        ref.invalidate(invitationsProvider);
      }
    });
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  Future<void> _respond(String id, bool accept) async {
    if (_busy != null) return;
    setState(() => _busy = id);
    try {
      await ref
          .read(apiClientProvider)
          .post('/api/v1/me/invitations/$id/${accept ? 'accept' : 'decline'}');
      if (!mounted) return;
      ref.invalidate(invitationsProvider);
      await ref.read(productSpacesControllerProvider.notifier).load();
    } on Object catch (error) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text(
              error is ApiException
                  ? error.problem.title
                  : 'Could not respond. Try again.',
            ),
          ),
        );
      }
    } finally {
      if (mounted) setState(() => _busy = null);
    }
  }

  @override
  Widget build(BuildContext context) => ref
      .watch(invitationsProvider)
      .when(
        loading: () => const Padding(
          padding: EdgeInsets.all(12),
          child: LinearProgressIndicator(),
        ),
        error: (error, _) => Card(
          child: ListTile(
            title: const Text('Invitations unavailable'),
            trailing: IconButton(
              tooltip: 'Retry invitations',
              onPressed: () => ref.invalidate(invitationsProvider),
              icon: const Icon(Icons.refresh),
            ),
          ),
        ),
        data: (invitations) => invitations.isEmpty
            ? const SizedBox.shrink()
            : Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Text(
                    'Invitations',
                    style: Theme.of(context).textTheme.titleLarge,
                  ),
                  const Text(
                    'Accept to join a Product Space. No invitation emails are sent.',
                  ),
                  for (final invitation in invitations)
                    Card(
                      child: Padding(
                        padding: const EdgeInsets.all(16),
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(
                              invitation['productSpaceName'] as String,
                              style: Theme.of(context).textTheme.titleMedium,
                            ),
                            Text('Manager: ${invitation['managerName']}'),
                            const SizedBox(height: 8),
                            Wrap(
                              spacing: 12,
                              children: [
                                FilledButton(
                                  onPressed: _busy != null
                                      ? null
                                      : () => _respond(
                                          invitation['id'] as String,
                                          true,
                                        ),
                                  child: const Text('Accept'),
                                ),
                                OutlinedButton(
                                  onPressed: _busy != null
                                      ? null
                                      : () => _respond(
                                          invitation['id'] as String,
                                          false,
                                        ),
                                  child: const Text('Decline'),
                                ),
                              ],
                            ),
                          ],
                        ),
                      ),
                    ),
                  const SizedBox(height: 24),
                ],
              ),
      );
}
