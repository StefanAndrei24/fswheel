import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../core/config/app_config.dart';
import 'release_name_wheel_app.dart';

void bootstrapApplication({AppConfig? config}) {
  runApp(
    ProviderScope(
      overrides: [
        appConfigProvider.overrideWithValue(
          config ?? AppConfig.fromEnvironment(),
        ),
      ],
      child: const ReleaseNameWheelApp(),
    ),
  );
}
