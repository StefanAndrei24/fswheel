import '../domain/project_history.dart';

sealed class HistoryState {
  const HistoryState();
}

final class HistoryLoading extends HistoryState {
  const HistoryLoading();
}

final class HistoryData extends HistoryState {
  const HistoryData(this.value);
  final ProjectHistoryPage value;
}

final class HistoryForbidden extends HistoryState {
  const HistoryForbidden();
}

final class HistoryOffline extends HistoryState {
  const HistoryOffline();
}

final class HistoryFailure extends HistoryState {
  const HistoryFailure(this.message);
  final String message;
}
