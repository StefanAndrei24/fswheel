import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../session/presentation/session_controller.dart';
import '../../session/presentation/session_state.dart';
import 'round_controller.dart';

// Owned by the visible page: leaving it or signing out stops requests.
final roundPollingProvider = Provider.autoDispose.family<void, String>((
  ref,
  projectId,
) {
  var busy = false;
  final timer = Timer.periodic(const Duration(seconds: 3), (_) async {
    if (busy || ref.read(sessionControllerProvider) is! SessionAuthenticated) {
      return;
    }
    busy = true;
    try {
      await ref.read(roundControllerProvider(projectId).notifier).poll();
    } finally {
      busy = false;
    }
  });
  ref.onDispose(timer.cancel);
});
