import 'package:flutter_riverpod/flutter_riverpod.dart';

const _apiBaseUrl = String.fromEnvironment('API_BASE_URL');

final appConfigProvider = Provider<AppConfig>((ref) {
  throw StateError('AppConfig must be overridden at application bootstrap.');
});

class AppConfig {
  AppConfig({required Uri apiBaseUri}) : apiBaseUri = _normalize(apiBaseUri);

  factory AppConfig.fromEnvironment() {
    final configuredBaseUrl = _apiBaseUrl.trim();
    return configuredBaseUrl.isEmpty
        ? AppConfig.sameOrigin(Uri.base)
        : AppConfig(apiBaseUri: Uri.parse(configuredBaseUrl));
  }

  factory AppConfig.sameOrigin(Uri currentLocation) =>
      AppConfig(apiBaseUri: currentLocation.resolve('/'));

  final Uri apiBaseUri;

  Uri resolveApiPath(String path) {
    final normalizedPath = path.startsWith('/') ? path.substring(1) : path;
    return apiBaseUri.resolve(normalizedPath);
  }

  static Uri _normalize(Uri uri) {
    final path = uri.path.isEmpty || uri.path.endsWith('/')
        ? uri.path
        : '${uri.path}/';
    return uri.replace(path: path);
  }
}
