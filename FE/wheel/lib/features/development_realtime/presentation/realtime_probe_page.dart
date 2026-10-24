import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/network/network_providers.dart';
import '../../../core/realtime/realtime_providers.dart';
import '../../../core/realtime/round_realtime_client.dart';

class RealtimeProbePage extends ConsumerStatefulWidget {
  const RealtimeProbePage({super.key});

  @override
  ConsumerState<RealtimeProbePage> createState() => _RealtimeProbePageState();
}

class _RealtimeProbePageState extends ConsumerState<RealtimeProbePage> {
  late final RoundRealtimeClient _client;
  late final StreamSubscription<RealtimeConnectionStatus> _statusSubscription;
  late final StreamSubscription<RealtimeProbeMessage> _probeSubscription;

  RealtimeConnectionStatus _status = RealtimeConnectionStatus.disconnected;
  RealtimeProbeMessage? _lastProbe;
  int _receivedCount = 0;
  String? _error;
  bool _busy = false;

  @override
  void initState() {
    super.initState();
    _client = ref.read(roundRealtimeClientProvider);
    _statusSubscription = _client.connectionStatuses.listen((status) {
      if (mounted) {
        setState(() => _status = status);
      }
    });
    _probeSubscription = _client.probeMessages.listen(
      (probe) {
        if (mounted) {
          setState(() {
            _lastProbe = probe;
            _receivedCount += 1;
            _error = null;
          });
        }
      },
      onError: (Object error) {
        if (mounted) {
          setState(() => _error = error.toString());
        }
      },
    );

    WidgetsBinding.instance.addPostFrameCallback((_) => _connect());
  }

  @override
  void dispose() {
    unawaited(_statusSubscription.cancel());
    unawaited(_probeSubscription.cancel());
    unawaited(_client.stop());
    super.dispose();
  }

  Future<void> _connect() => _run(_client.start);

  Future<void> _disconnect() => _run(_client.stop);

  Future<void> _publish() async {
    await _run(() async {
      await ref
          .read(apiClientProvider)
          .post(
            '/api/v1/development/realtime/publish',
            body: {
              'message':
                  'browser-probe-${DateTime.now().toUtc().toIso8601String()}',
            },
          );
    });
  }

  Future<void> _run(Future<void> Function() operation) async {
    if (_busy) {
      return;
    }

    setState(() {
      _busy = true;
      _error = null;
    });

    try {
      await operation();
    } on Object catch (error) {
      if (mounted) {
        setState(() => _error = error.toString());
      }
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Realtime diagnostics')),
      body: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 720),
          child: Padding(
            padding: const EdgeInsets.all(24),
            child: Card(
              child: Padding(
                padding: const EdgeInsets.all(24),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    Text(
                      'SignalR Web spike',
                      style: Theme.of(context).textTheme.headlineMedium,
                    ),
                    const SizedBox(height: 16),
                    Text(
                      'Status: ${_status.name}',
                      key: const ValueKey('realtime-status'),
                    ),
                    const Text('Transport: WebSocket after negotiate'),
                    Text(
                      'Received: $_receivedCount',
                      key: const ValueKey('realtime-received-count'),
                    ),
                    if (_lastProbe case final probe?)
                      Text(
                        'Last event: ${probe.message}',
                        key: const ValueKey('realtime-last-event'),
                      ),
                    if (_error case final error?) ...[
                      const SizedBox(height: 12),
                      Text(
                        error,
                        key: const ValueKey('realtime-error'),
                        style: TextStyle(
                          color: Theme.of(context).colorScheme.error,
                        ),
                      ),
                    ],
                    const SizedBox(height: 20),
                    Wrap(
                      spacing: 12,
                      runSpacing: 12,
                      children: [
                        FilledButton(
                          onPressed: _busy ? null : _connect,
                          child: const Text('Connect'),
                        ),
                        OutlinedButton(
                          onPressed: _busy ? null : _disconnect,
                          child: const Text('Disconnect'),
                        ),
                        FilledButton.tonal(
                          onPressed:
                              _busy ||
                                  _status != RealtimeConnectionStatus.connected
                              ? null
                              : _publish,
                          child: const Text('Publish probe'),
                        ),
                      ],
                    ),
                  ],
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
