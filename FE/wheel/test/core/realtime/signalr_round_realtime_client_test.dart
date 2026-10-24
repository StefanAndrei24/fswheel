import 'package:flutter_test/flutter_test.dart';
import 'package:wheel/core/realtime/round_realtime_client.dart';
import 'package:wheel/core/realtime/signalr_connection.dart';
import 'package:wheel/core/realtime/signalr_round_realtime_client.dart';

void main() {
  test('maps connection lifecycle events and stops cleanly', () async {
    final connection = _FakeSignalRConnection();
    final client = SignalRRoundRealtimeClient(signalRConnection: connection);
    final statuses = <RealtimeConnectionStatus>[];
    final subscription = client.connectionStatuses.listen(statuses.add);

    await client.start();
    connection.emitReconnecting();
    connection.emitReconnected('connection-2');
    connection.emitClosed();
    await client.stop();

    expect(connection.startCalls, 1);
    expect(connection.stopCalls, 1);
    expect(statuses, [
      RealtimeConnectionStatus.connecting,
      RealtimeConnectionStatus.connected,
      RealtimeConnectionStatus.reconnecting,
      RealtimeConnectionStatus.connected,
      RealtimeConnectionStatus.disconnected,
    ]);

    await subscription.cancel();
    await client.dispose();
  });

  test('parses the separate realtime probe contract', () async {
    final connection = _FakeSignalRConnection();
    final client = SignalRRoundRealtimeClient(signalRConnection: connection);
    final probeFuture = client.probeMessages.first;

    connection.emit('RealtimeProbe', <String, Object?>{
      'eventId': 'event-42',
      'message': 'hello from server',
      'sentAtUtc': '2026-08-30T12:00:00Z',
    });

    final probe = await probeFuture;
    expect(probe.eventId, 'event-42');
    expect(probe.message, 'hello from server');
    expect(probe.sentAtUtc, DateTime.utc(2026, 8, 30, 12));

    await client.dispose();
  });

  test('cannot restart after dispose', () async {
    final connection = _FakeSignalRConnection();
    final client = SignalRRoundRealtimeClient(signalRConnection: connection);

    await client.dispose();

    await expectLater(client.start(), throwsStateError);
    expect(connection.stopCalls, 1);
  });
}

class _FakeSignalRConnection implements SignalRConnection {
  final Map<String, SignalRMessageHandler> _handlers = {};
  SignalRClosedHandler? _closedHandler;
  SignalRReconnectingHandler? _reconnectingHandler;
  SignalRReconnectedHandler? _reconnectedHandler;

  int startCalls = 0;
  int stopCalls = 0;

  @override
  void on(String methodName, SignalRMessageHandler handler) {
    _handlers[methodName] = handler;
  }

  @override
  void onClosed(SignalRClosedHandler handler) {
    _closedHandler = handler;
  }

  @override
  void onReconnected(SignalRReconnectedHandler handler) {
    _reconnectedHandler = handler;
  }

  @override
  void onReconnecting(SignalRReconnectingHandler handler) {
    _reconnectingHandler = handler;
  }

  @override
  Future<void> start() async {
    startCalls += 1;
  }

  @override
  Future<void> stop() async {
    stopCalls += 1;
  }

  void emit(String methodName, Object? payload) {
    _handlers[methodName]?.call([payload]);
  }

  void emitReconnecting() {
    _reconnectingHandler?.call(null);
  }

  void emitReconnected(String connectionId) {
    _reconnectedHandler?.call(connectionId);
  }

  void emitClosed() {
    _closedHandler?.call(null);
  }
}
