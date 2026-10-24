sealed class UiState<T> {
  const UiState();
}

final class UiInitial<T> extends UiState<T> {
  const UiInitial();
}

final class UiLoading<T> extends UiState<T> {
  const UiLoading();
}

final class UiData<T> extends UiState<T> {
  const UiData(this.value);

  final T value;
}

final class UiEmpty<T> extends UiState<T> {
  const UiEmpty([this.message]);

  final String? message;
}

final class UiError<T> extends UiState<T> {
  const UiError({required this.message, this.code, this.traceId});

  final String message;
  final String? code;
  final String? traceId;
}

final class UiForbidden<T> extends UiState<T> {
  const UiForbidden([this.message]);

  final String? message;
}

final class UiConflict<T> extends UiState<T> {
  const UiConflict({required this.message, this.code});

  final String message;
  final String? code;
}

final class UiOffline<T> extends UiState<T> {
  const UiOffline([this.message]);

  final String? message;
}
