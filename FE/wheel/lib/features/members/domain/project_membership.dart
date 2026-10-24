class ProjectMembership {
  const ProjectMembership({
    required this.id,
    required this.productSpaceId,
    required this.email,
    required this.role,
    required this.status,
    required this.createdAtUtc,
    required this.updatedAtUtc,
    this.userId,
    this.displayName,
  });

  factory ProjectMembership.fromJson(Map<String, dynamic> json) {
    return ProjectMembership(
      id: _requiredString(json, 'id'),
      productSpaceId: _requiredString(json, 'productSpaceId'),
      userId: _optionalString(json, 'userId'),
      email: _requiredString(json, 'email'),
      displayName: _optionalString(json, 'displayName'),
      role: _requiredString(json, 'role'),
      status: _requiredString(json, 'status'),
      createdAtUtc: _requiredDateTime(json, 'createdAtUtc'),
      updatedAtUtc: _requiredDateTime(json, 'updatedAtUtc'),
    );
  }

  final String id;
  final String productSpaceId;
  final String? userId;
  final String email;
  final String? displayName;
  final String role;
  final String status;
  final DateTime createdAtUtc;
  final DateTime updatedAtUtc;

  bool get isPending => status == 'Pending';

  static String _requiredString(Map<String, dynamic> json, String key) {
    final value = json[key];
    if (value is! String || value.trim().isEmpty) {
      throw FormatException('Membership field "$key" is required.');
    }

    return value;
  }

  static String? _optionalString(Map<String, dynamic> json, String key) {
    final value = json[key];
    if (value == null) {
      return null;
    }
    if (value is! String) {
      throw FormatException('Membership field "$key" must be a string.');
    }

    return value;
  }

  static DateTime _requiredDateTime(Map<String, dynamic> json, String key) {
    final value = json[key];
    if (value is! String) {
      throw FormatException('Membership field "$key" is required.');
    }
    final parsed = DateTime.tryParse(value);
    if (parsed == null) {
      throw FormatException('Membership field "$key" is invalid.');
    }

    return parsed;
  }
}
