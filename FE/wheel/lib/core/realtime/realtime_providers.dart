import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../config/app_config.dart';
import 'round_realtime_client.dart';
import 'signalr_netcore_connection.dart';
import 'signalr_round_realtime_client.dart';

final roundRealtimeClientProvider = Provider<RoundRealtimeClient>((ref) {
  final config = ref.watch(appConfigProvider);
  final connection = SignalRNetCoreConnection.forHub(
    config.resolveApiPath('/hubs/development'),
  );
  final client = SignalRRoundRealtimeClient(signalRConnection: connection);
  ref.onDispose(() => unawaited(client.dispose()));
  return client;
});
