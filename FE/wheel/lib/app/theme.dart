import 'package:flutter/material.dart';

ThemeData buildApplicationTheme() {
  final colorScheme = ColorScheme.fromSeed(
    seedColor: const Color(0xFF3156D3),
    brightness: Brightness.light,
  );

  return ThemeData(
    colorScheme: colorScheme,
    useMaterial3: true,
    scaffoldBackgroundColor: colorScheme.surfaceContainerLowest,
    appBarTheme: AppBarTheme(
      backgroundColor: colorScheme.surface,
      foregroundColor: colorScheme.onSurface,
      centerTitle: false,
    ),
    cardTheme: const CardThemeData(margin: EdgeInsets.zero),
  );
}
