import 'dart:async';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import '../../../core/errors/api_problem.dart';
import '../../../core/network/network_providers.dart';
import '../data/api_history_repository.dart';
import '../data/history_repository.dart';
import 'history_state.dart';

final historyRepositoryProvider = Provider<HistoryRepository>(
  (ref) => ApiHistoryRepository(ref.watch(apiClientProvider)),
);
final historyControllerProvider =
    NotifierProvider.family<HistoryController, HistoryState, String>(
      HistoryController.new,
    );

class HistoryController extends Notifier<HistoryState> {
  HistoryController(this.projectId);
  static const pageSize = 10;
  final String projectId;

  @override
  HistoryState build() {
    unawaited(Future<void>.microtask(() => loadPage(1)));
    return const HistoryLoading();
  }

  Future<void> loadPage(int page) async {
    if (!ref.mounted) return;
    state = const HistoryLoading();
    try {
      final result = await ref
          .read(historyRepositoryProvider)
          .getPage(projectId, page: page, pageSize: pageSize);
      if (!ref.mounted) return;
      state = HistoryData(result);
    } on ApiException catch (error) {
      if (!ref.mounted) return;
      state = error.problem.status == 403 || error.problem.status == 404
          ? const HistoryForbidden()
          : HistoryFailure(error.problem.title);
    } on ApiNetworkException {
      if (!ref.mounted) return;
      state = const HistoryOffline();
    } on Object {
      if (!ref.mounted) return;
      state = const HistoryFailure('History could not be loaded.');
    }
  }
}
