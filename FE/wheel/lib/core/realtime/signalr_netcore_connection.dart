import 'package:signalr_netcore/signalr_client.dart';

import 'signalr_connection.dart';

class SignalRNetCoreConnection implements SignalRConnection {
  SignalRNetCoreConnection._(this._connection);

  factory SignalRNetCoreConnection.forHub(Uri hubUri) {
    final options = HttpConnectionOptions(
      transport: HttpTransportType.WebSockets,
      skipNegotiation: false,
      requestTimeout: 15000,
    );
    final connection = HubConnectionBuilder()
        .withUrl(hubUri.toString(), options: options)
        .withAutomaticReconnect(retryDelays: [0, 2000, 5000, 10000])
        .build();

    return SignalRNetCoreConnection._(connection);
  }

  final HubConnection _connection;

  @override
  void on(String methodName, SignalRMessageHandler handler) {
    _connection.on(methodName, handler);
  }

  @override
  void onClosed(SignalRClosedHandler handler) {
    _connection.onclose(({error}) => handler(error));
  }

  @override
  void onReconnected(SignalRReconnectedHandler handler) {
    _connection.onreconnected(({connectionId}) => handler(connectionId));
  }

  @override
  void onReconnecting(SignalRReconnectingHandler handler) {
    _connection.onreconnecting(({error}) => handler(error));
  }

  @override
  Future<void> start() async {
    await _connection.start();
  }

  @override
  Future<void> stop() async {
    await _connection.stop();
  }
}
