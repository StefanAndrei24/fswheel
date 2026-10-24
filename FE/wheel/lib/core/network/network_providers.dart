import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:http/http.dart' as http;

import '../config/app_config.dart';
import 'api_client.dart';
import 'http_api_client.dart';
import '../../features/session/presentation/session_controller.dart';

final httpClientProvider = Provider<http.Client>((ref) {
  final client = http.Client();
  ref.onDispose(client.close);
  return client;
});

final apiClientProvider = Provider<ApiClient>((ref) {
  return HttpApiClient(
    client: ref.watch(httpClientProvider),
    config: ref.watch(appConfigProvider),
    onUnauthorized: () => ref.read(sessionControllerProvider.notifier).expire(),
  );
});
