class OwnSubmission {
  const OwnSubmission({
    required this.id,
    required this.roundId,
    required this.proposedName,
    required this.createdAtUtc,
    required this.updatedAtUtc,
  });

  factory OwnSubmission.fromJson(Map<String, dynamic> json) {
    return OwnSubmission(
      id: _requiredString(json, 'id'),
      roundId: _requiredString(json, 'roundId'),
      proposedName: _requiredString(json, 'proposedName'),
      createdAtUtc: _requiredDateTime(json, 'createdAtUtc'),
      updatedAtUtc: _requiredDateTime(json, 'updatedAtUtc'),
    );
  }

  final String id;
  final String roundId;
  final String proposedName;
  final DateTime createdAtUtc;
  final DateTime updatedAtUtc;
}

class OwnSubmissionState {
  const OwnSubmissionState({
    required this.submission,
    required this.canSubmit,
    required this.readOnlyReason,
  });

  factory OwnSubmissionState.fromJson(Map<String, dynamic> json) {
    final rawSubmission = json['submission'];
    final readOnlyReason = json['readOnlyReason'];
    if (rawSubmission != null && rawSubmission is! Map<String, dynamic>) {
      throw const FormatException('Invalid submission contract.');
    }
    if (json['canSubmit'] is! bool) {
      throw const FormatException('Submission capability is required.');
    }
    if (readOnlyReason != null && readOnlyReason is! String) {
      throw const FormatException('Invalid read-only reason.');
    }

    return OwnSubmissionState(
      submission: rawSubmission == null
          ? null
          : OwnSubmission.fromJson(rawSubmission),
      canSubmit: json['canSubmit'] as bool,
      readOnlyReason: readOnlyReason as String?,
    );
  }

  final OwnSubmission? submission;
  final bool canSubmit;
  final String? readOnlyReason;
}

String _requiredString(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value is! String || value.trim().isEmpty) {
    throw FormatException('Submission field "$key" is required.');
  }
  return value;
}

DateTime _requiredDateTime(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value is! String) {
    throw FormatException('Submission field "$key" is required.');
  }
  final parsed = DateTime.tryParse(value);
  if (parsed == null) {
    throw FormatException('Submission field "$key" is invalid.');
  }
  return parsed;
}
