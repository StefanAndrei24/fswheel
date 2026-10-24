class SessionUser {
  const SessionUser({
    required this.id,
    required this.email,
    required this.displayName,
    required this.systemRole,
    this.mustChangePassword = false,
  });

  factory SessionUser.fromJson(Map<String, dynamic> json) {
    return SessionUser(
      id: _requiredString(json, 'id'),
      email: _requiredString(json, 'email'),
      displayName: _requiredString(json, 'displayName'),
      systemRole: _requiredString(json, 'systemRole'),
      mustChangePassword: json['mustChangePassword'] == true,
    );
  }

  final String id;
  final String email;
  final String displayName;
  final String systemRole;
  final bool mustChangePassword;

  static String _requiredString(Map<String, dynamic> json, String key) {
    final value = json[key];
    if (value is! String || value.trim().isEmpty) {
      throw FormatException('Session profile field "$key" is required.');
    }

    return value;
  }
}
