class ReleaseRound {
  const ReleaseRound({
    required this.id,
    required this.productSpaceId,
    required this.sequence,
    required this.requiredLetter,
    required this.status,
    this.stateVersion = 1,
    required this.spinDurationMs,
    required this.createdAtUtc,
    required this.updatedAtUtc,
    required this.canConfigure,
    required this.canOpen,
    required this.canLock,
    required this.canCancel,
    required this.etag,
    this.canStartDraw = false,
    this.candidateCount = 0,
    this.prompt,
    this.deadlineAtUtc,
    this.openedAtUtc,
    this.lockedAtUtc,
    this.startedAtUtc,
    this.spinEndsAtUtc,
    this.completedAtUtc,
    this.cancelledAtUtc,
    this.winningName,
  });

  factory ReleaseRound.fromJson(Map<String, dynamic> json) {
    return ReleaseRound(
      id: _requiredString(json, 'id'),
      productSpaceId: _requiredString(json, 'productSpaceId'),
      sequence: _requiredInt(json, 'sequence'),
      requiredLetter: _requiredString(json, 'requiredLetter'),
      prompt: _optionalString(json, 'prompt'),
      status: _requiredString(json, 'status'),
      stateVersion: _requiredInt(json, 'stateVersion'),
      spinDurationMs: _requiredInt(json, 'spinDurationMs'),
      deadlineAtUtc: _optionalDateTime(json, 'deadlineAtUtc'),
      openedAtUtc: _optionalDateTime(json, 'openedAtUtc'),
      lockedAtUtc: _optionalDateTime(json, 'lockedAtUtc'),
      startedAtUtc: _optionalDateTime(json, 'startedAtUtc'),
      spinEndsAtUtc: _optionalDateTime(json, 'spinEndsAtUtc'),
      completedAtUtc: _optionalDateTime(json, 'completedAtUtc'),
      cancelledAtUtc: _optionalDateTime(json, 'cancelledAtUtc'),
      createdAtUtc: _requiredDateTime(json, 'createdAtUtc'),
      updatedAtUtc: _requiredDateTime(json, 'updatedAtUtc'),
      canConfigure: _requiredBool(json, 'canConfigure'),
      canOpen: _requiredBool(json, 'canOpen'),
      canLock: _requiredBool(json, 'canLock'),
      canStartDraw: _optionalBool(json, 'canStartDraw') ?? false,
      canCancel: _requiredBool(json, 'canCancel'),
      candidateCount: _optionalInt(json, 'candidateCount') ?? 0,
      winningName: _optionalString(json, 'winningName'),
      etag: _requiredString(json, 'eTag'),
    );
  }

  final String id;
  final String productSpaceId;
  final int sequence;
  final String requiredLetter;
  final String? prompt;
  final String status;
  final int stateVersion;
  final int spinDurationMs;
  final DateTime? deadlineAtUtc;
  final DateTime? openedAtUtc;
  final DateTime? lockedAtUtc;
  final DateTime? startedAtUtc;
  final DateTime? spinEndsAtUtc;
  final DateTime? completedAtUtc;
  final DateTime? cancelledAtUtc;
  final DateTime createdAtUtc;
  final DateTime updatedAtUtc;
  final bool canConfigure;
  final bool canOpen;
  final bool canLock;
  final bool canStartDraw;
  final bool canCancel;
  final int candidateCount;
  final String? winningName;
  final String etag;
}

class RoundStateSnapshot {
  const RoundStateSnapshot({
    required this.round,
    required this.stateVersion,
    required this.candidateCount,
    required this.submittedCount,
    required this.eligibleCount,
    required this.ownSubmission,
    required this.canSubmit,
    required this.canManage,
    required this.canDraw,
  });

  factory RoundStateSnapshot.fromJson(Map<String, dynamic> json) {
    final rawRound = json['round'];
    final rawSubmission = json['ownSubmission'];
    if (rawRound is! Map<String, dynamic>) {
      throw const FormatException('Authoritative round state is required.');
    }
    if (rawSubmission != null && rawSubmission is! Map<String, dynamic>) {
      throw const FormatException('Invalid own submission state.');
    }
    return RoundStateSnapshot(
      round: ReleaseRound.fromJson(rawRound),
      stateVersion: _requiredInt(json, 'stateVersion'),
      candidateCount: _requiredInt(json, 'candidateCount'),
      submittedCount: _requiredInt(json, 'submittedCount'),
      eligibleCount: _requiredInt(json, 'eligibleCount'),
      ownSubmission: rawSubmission == null
          ? null
          : RoundOwnSubmission.fromJson(rawSubmission),
      canSubmit: _requiredBool(json, 'canSubmit'),
      canManage: _requiredBool(json, 'canManage'),
      canDraw: _requiredBool(json, 'canDraw'),
    );
  }

  final ReleaseRound round;
  final int stateVersion;
  final int candidateCount;
  final int submittedCount;
  final int eligibleCount;
  final RoundOwnSubmission? ownSubmission;
  final bool canSubmit;
  final bool canManage;
  final bool canDraw;
}

class RoundOwnSubmission {
  const RoundOwnSubmission({
    required this.id,
    required this.proposedName,
    required this.createdAtUtc,
    required this.updatedAtUtc,
  });

  factory RoundOwnSubmission.fromJson(Map<String, dynamic> json) {
    return RoundOwnSubmission(
      id: _requiredString(json, 'id'),
      proposedName: _requiredString(json, 'proposedName'),
      createdAtUtc: _requiredDateTime(json, 'createdAtUtc'),
      updatedAtUtc: _requiredDateTime(json, 'updatedAtUtc'),
    );
  }

  final String id;
  final String proposedName;
  final DateTime createdAtUtc;
  final DateTime updatedAtUtc;
}

class RoundOverview {
  const RoundOverview({
    required this.activeRound,
    required this.suggestedLetter,
    required this.canManage,
  });

  factory RoundOverview.fromJson(Map<String, dynamic> json) {
    final rawRound = json['activeRound'];
    final rawSuggestion = json['suggestedLetter'];
    return RoundOverview(
      activeRound: rawRound == null
          ? null
          : ReleaseRound.fromJson(rawRound as Map<String, dynamic>),
      suggestedLetter: rawSuggestion == null
          ? null
          : _requiredString(json, 'suggestedLetter'),
      canManage: _requiredBool(json, 'canManage'),
    );
  }

  final ReleaseRound? activeRound;
  final String? suggestedLetter;
  final bool canManage;
}

class RoundConfiguration {
  const RoundConfiguration({
    required this.requiredLetter,
    required this.prompt,
    required this.spinDurationMs,
    required this.deadlineAtUtc,
  });

  final String requiredLetter;
  final String? prompt;
  final int spinDurationMs;
  final DateTime? deadlineAtUtc;

  Map<String, Object?> toJson() => {
    'requiredLetter': requiredLetter,
    'prompt': prompt,
    'spinDurationMs': spinDurationMs,
    'deadlineAtUtc': deadlineAtUtc?.toUtc().toIso8601String(),
  };
}

String _requiredString(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value is! String || value.trim().isEmpty) {
    throw FormatException('Round field "$key" is required.');
  }
  return value;
}

String? _optionalString(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value == null) {
    return null;
  }
  if (value is! String) {
    throw FormatException('Round field "$key" must be a string.');
  }
  return value;
}

int _requiredInt(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value is! int) {
    throw FormatException('Round field "$key" is required.');
  }
  return value;
}

bool _requiredBool(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value is! bool) {
    throw FormatException('Round field "$key" is required.');
  }
  return value;
}

bool? _optionalBool(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value == null) {
    return null;
  }
  if (value is! bool) {
    throw FormatException('Round field "$key" must be a boolean.');
  }
  return value;
}

int? _optionalInt(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value == null) {
    return null;
  }
  if (value is! int) {
    throw FormatException('Round field "$key" must be an integer.');
  }
  return value;
}

DateTime _requiredDateTime(Map<String, dynamic> json, String key) {
  final value = _optionalDateTime(json, key);
  if (value == null) {
    throw FormatException('Round field "$key" is required.');
  }
  return value;
}

DateTime? _optionalDateTime(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value == null) {
    return null;
  }
  if (value is! String) {
    throw FormatException('Round field "$key" must be a timestamp.');
  }
  final parsed = DateTime.tryParse(value);
  if (parsed == null) {
    throw FormatException('Round field "$key" is invalid.');
  }
  return parsed;
}
