enum RealtimeConnectionStatus {
  disconnected,
  connecting,
  connected,
  reconnecting,
}

class RealtimeProbeMessage {
  const RealtimeProbeMessage({
    required this.eventId,
    required this.message,
    required this.sentAtUtc,
  });

  factory RealtimeProbeMessage.fromJson(Map<String, dynamic> json) {
    return RealtimeProbeMessage(
      eventId: json['eventId'] as String,
      message: json['message'] as String,
      sentAtUtc: DateTime.parse(json['sentAtUtc'] as String).toUtc(),
    );
  }

  final String eventId;
  final String message;
  final DateTime sentAtUtc;
}

abstract interface class RoundRealtimeClient {
  Stream<RealtimeConnectionStatus> get connectionStatuses;

  Stream<RealtimeProbeMessage> get probeMessages;

  Future<void> start();

  Future<void> stop();

  Future<void> dispose();
}
