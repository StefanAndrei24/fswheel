import 'package:flutter_test/flutter_test.dart';
import 'package:wheel/core/config/app_config.dart';

void main() {
  test('resolves API paths below a configured base URI', () {
    final config = AppConfig(
      apiBaseUri: Uri.parse('https://api.test/application'),
    );

    expect(
      config.resolveApiPath('/api/v1/version'),
      Uri.parse('https://api.test/application/api/v1/version'),
    );
  });

  test('uses the origin root when the browser is on a deep link', () {
    final config = AppConfig.sameOrigin(
      Uri.parse('https://wheel.test/projects/project-42?tab=round#details'),
    );

    expect(
      config.resolveApiPath('/api/v1/version'),
      Uri.parse('https://wheel.test/api/v1/version'),
    );
  });
}
