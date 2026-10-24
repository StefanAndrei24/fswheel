import 'dart:async';

import 'round_realtime_client.dart';
import 'signalr_connection.dart';

class SignalRRoundRealtimeClient implements RoundRealtimeClient {
  SignalRRoundRealtimeClient({required this.signalRConnection}) {
    signalRConnection.on(_probeEventName, _handleProbe);
    signalRConnection.onClosed((error) {
      _emitStatus(RealtimeConnectionStatus.disconnected);
    });
    signalRConnection.onReconnecting((error) {
      _emitStatus(RealtimeConnectionStatus.reconnecting);
    });
    signalRConnection.onReconnected((connectionId) {
      _emitStatus(RealtimeConnectionStatus.connected);
    });
  }

  static const _probeEventName = 'RealtimeProbe';

  final SignalRConnection signalRConnection;
  final StreamController<RealtimeConnectionStatus> _statusController =
      StreamController<RealtimeConnectionStatus>.broadcast(sync: true);
  final StreamController<RealtimeProbeMessage> _probeController =
      StreamController<RealtimeProbeMessage>.broadcast(sync: true);

  RealtimeConnectionStatus _status = RealtimeConnectionStatus.disconnected;
  bool _disposed = false;

  @override
  Stream<RealtimeConnectionStatus> get connectionStatuses =>
      _statusController.stream;

  @override
  Stream<RealtimeProbeMessage> get probeMessages => _probeController.stream;

  @override
  Future<void> start() async {
    _ensureNotDisposed();
    if (_status == RealtimeConnectionStatus.connected ||
        _status == RealtimeConnectionStatus.connecting) {
      return;
    }

    _emitStatus(RealtimeConnectionStatus.connecting);
    try {
      await signalRConnection.start();
      _emitStatus(RealtimeConnectionStatus.connected);
    } on Object {
      _emitStatus(RealtimeConnectionStatus.disconnected);
      rethrow;
    }
  }

  @override
  Future<void> stop() async {
    if (_disposed) {
      return;
    }

    await signalRConnection.stop();
    _emitStatus(RealtimeConnectionStatus.disconnected);
  }

  @override
  Future<void> dispose() async {
    if (_disposed) {
      return;
    }

    await stop();
    _disposed = true;
    await _statusController.close();
    await _probeController.close();
  }

  void _handleProbe(List<Object?>? arguments) {
    if (_disposed || arguments == null || arguments.isEmpty) {
      return;
    }

    final value = arguments.first;
    if (value is! Map) {
      _probeController.addError(
        const FormatException('RealtimeProbe payload must be a JSON object.'),
      );
      return;
    }

    try {
      final json = value.map((key, value) => MapEntry(key.toString(), value));
      _probeController.add(RealtimeProbeMessage.fromJson(json));
    } on Object catch (error, stackTrace) {
      _probeController.addError(error, stackTrace);
    }
  }

  void _emitStatus(RealtimeConnectionStatus status) {
    if (_disposed || _status == status) {
      return;
    }

    _status = status;
    _statusController.add(status);
  }

  void _ensureNotDisposed() {
    if (_disposed) {
      throw StateError('The realtime client has been disposed.');
    }
  }
}
