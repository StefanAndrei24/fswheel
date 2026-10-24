class ParticipationSummary {
  const ParticipationSummary({
    required this.roundId,
    required this.candidateCount,
    required this.submittedCount,
    required this.eligibleCount,
    required this.participants,
  });

  factory ParticipationSummary.fromJson(Map<String, dynamic> json) {
    final rawParticipants = json['participants'];
    if (rawParticipants is! List) {
      throw const FormatException('Invalid participation contract.');
    }
    return ParticipationSummary(
      roundId: _requiredString(json, 'roundId'),
      candidateCount: _requiredInt(json, 'candidateCount'),
      submittedCount: _requiredInt(json, 'submittedCount'),
      eligibleCount: _requiredInt(json, 'eligibleCount'),
      participants: List.unmodifiable(
        rawParticipants.map(
          (item) => ParticipationEntry.fromJson(item as Map<String, dynamic>),
        ),
      ),
    );
  }

  final String roundId;
  final int candidateCount;
  final int submittedCount;
  final int eligibleCount;
  final List<ParticipationEntry> participants;
}

class ParticipationEntry {
  const ParticipationEntry({
    required this.userId,
    required this.displayName,
    required this.email,
    required this.role,
    required this.hasSubmitted,
  });

  factory ParticipationEntry.fromJson(Map<String, dynamic> json) {
    final hasSubmitted = json['hasSubmitted'];
    if (hasSubmitted is! bool) {
      throw const FormatException('Participation status is required.');
    }
    return ParticipationEntry(
      userId: _requiredString(json, 'userId'),
      displayName: _requiredString(json, 'displayName'),
      email: _requiredString(json, 'email'),
      role: _requiredString(json, 'role'),
      hasSubmitted: hasSubmitted,
    );
  }

  final String userId;
  final String displayName;
  final String email;
  final String role;
  final bool hasSubmitted;
}

String _requiredString(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value is! String || value.trim().isEmpty) {
    throw FormatException('Participation field "$key" is required.');
  }
  return value;
}

int _requiredInt(Map<String, dynamic> json, String key) {
  final value = json[key];
  if (value is! int) {
    throw FormatException('Participation field "$key" is required.');
  }
  return value;
}
