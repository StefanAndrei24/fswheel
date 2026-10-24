import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'router.dart';
import 'theme.dart';

class ReleaseNameWheelApp extends ConsumerWidget {
  const ReleaseNameWheelApp({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return MaterialApp.router(
      title: 'Release Name Wheel',
      debugShowCheckedModeBanner: false,
      theme: buildApplicationTheme(),
      routerConfig: ref.watch(routerProvider),
    );
  }
}
