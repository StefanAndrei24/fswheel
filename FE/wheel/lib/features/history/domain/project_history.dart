class ProjectHistoryPage {
  const ProjectHistoryPage({
    required this.page,
    required this.pageSize,
    required this.totalCount,
    required this.totalPages,
    required this.items,
  });

  factory ProjectHistoryPage.fromJson(Map<String, dynamic> json) {
    final rawItems = json['items'];
    if (rawItems is! List) {
      throw const FormatException('History items are required.');
    }
    return ProjectHistoryPage(
      page: _requiredInt(json, 'page'),
      pageSize: _requiredInt(json, 'pageSize'),
      totalCount: _requiredInt(json, 'totalCount'),
      totalPages: _requiredInt(json, 'totalPages'),
      items: List.unmodifiable(
        rawItems.map(
          (item) => ProjectHistoryItem.fromJson(item as Map<String, dynamic>),
        ),
      ),
    );
  }

  final int page;
  final int pageSize;
  final int totalCount;
  final int totalPages;
  final List<ProjectHistoryItem> items;
}

class ProjectHistoryItem {
  const ProjectHistoryItem({
    required this.roundId,
    required this.sequence,
    required this.requiredLetter,
    required this.stateVersion,
    required this.completedAtUtc,
    required this.candidateCount,
    required this.winningName,
    this.prompt,
    this.startedAtUtc,
  });

  factory ProjectHistoryItem.fromJson(Map<String, dynamic> json) =>
      ProjectHistoryItem(
        roundId: _requiredString(json, 'roundId'),
        sequence: _requiredInt(json, 'sequence'),
        requiredLetter: _requiredString(json, 'requiredLetter'),
        prompt: _optionalString(json, 'prompt'),
        stateVersion: _requiredInt(json, 'stateVersion'),
        startedAtUtc: _optionalDateTime(json, 'startedAtUtc'),
        completedAtUtc: _requiredDateTime(json, 'completedAtUtc'),
        candidateCount: _requiredInt(json, 'candidateCount'),
        winningName: _requiredString(json, 'winningName'),
      );

  final String roundId;
  final int sequence;
  final String requiredLetter;
  final String? prompt;
  final int stateVersion;
  final DateTime? startedAtUtc;
  final DateTime completedAtUtc;
  final int candidateCount;
  final String winningName;
}

String _requiredString(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value is! String || value.trim().isEmpty) {
    throw FormatException('History field "$key" is required.');
  }
  return value;
}

String? _optionalString(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value == null) {
    return null;
  }
  if (value is! String) {
    throw FormatException('History field "$key" must be a string.');
  }
  return value;
}

int _requiredInt(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value is! int) {
    throw FormatException('History field "$key" is required.');
  }
  return value;
}

DateTime _requiredDateTime(Map<String, dynamic> json, String key) {
  final value = _optionalDateTime(json, key);
  if (value == null) {
    throw FormatException('History field "$key" is required.');
  }
  return value;
}

DateTime? _optionalDateTime(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value == null) {
    return null;
  }
  if (value is! String) {
    throw FormatException('History field "$key" must be a timestamp.');
  }
  final parsed = DateTime.tryParse(value);
  if (parsed == null) {
    throw FormatException('History field "$key" is invalid.');
  }
  return parsed;
}
