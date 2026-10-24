typedef SignalRMessageHandler = void Function(List<Object?>? arguments);
typedef SignalRClosedHandler = void Function(Object? error);
typedef SignalRReconnectingHandler = void Function(Object? error);
typedef SignalRReconnectedHandler = void Function(String? connectionId);

abstract interface class SignalRConnection {
  void on(String methodName, SignalRMessageHandler handler);

  void onClosed(SignalRClosedHandler handler);

  void onReconnecting(SignalRReconnectingHandler handler);

  void onReconnected(SignalRReconnectedHandler handler);

  Future<void> start();

  Future<void> stop();
}
