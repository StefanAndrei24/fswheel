import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../core/network/network_providers.dart';
import '../../../core/errors/api_problem.dart';
import 'session_controller.dart';

String? companyEmailError(String? value) =>
    RegExp(
      r'^[^@\s]+@foundationsoft\.com$',
      caseSensitive: false,
    ).hasMatch(value?.trim() ?? '')
    ? null
    : 'Use your @foundationsoft.com email.';

class AccountFormPage extends ConsumerStatefulWidget {
  const AccountFormPage({
    this.changePassword = false,
    this.forced = false,
    super.key,
  });
  final bool changePassword;
  final bool forced;
  @override
  ConsumerState<AccountFormPage> createState() => _AccountFormPageState();
}

class _AccountFormPageState extends ConsumerState<AccountFormPage> {
  final _form = GlobalKey<FormState>();
  final _name = TextEditingController();
  final _email = TextEditingController();
  final _current = TextEditingController();
  final _password = TextEditingController();
  final _confirm = TextEditingController();
  String _role = 'Member';
  String? _error;
  bool _busy = false;

  @override
  void dispose() {
    for (final field in [_name, _email, _current, _password, _confirm]) {
      field.dispose();
    }
    super.dispose();
  }

  Future<void> _submit() async {
    if (_busy || !_form.currentState!.validate()) return;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final api = ref.read(apiClientProvider);
      final csrf = await api.get('/api/v1/auth/csrf');
      await api.post(
        widget.changePassword
            ? '/api/v1/auth/change-password'
            : '/api/v1/auth/register',
        headers: {'X-CSRF-TOKEN': (csrf.body as Map)['token'] as String},
        body: widget.changePassword
            ? {'currentPassword': _current.text, 'newPassword': _password.text}
            : {
                'displayName': _name.text.trim(),
                'email': _email.text.trim(),
                'password': _password.text,
                'role': _role,
              },
      );
      if (!mounted) return;
      if (widget.changePassword) {
        ref.read(sessionControllerProvider.notifier).passwordChanged();
        context.go('/');
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content: Text('Password changed. Sign in with your new password.'),
          ),
        );
      } else {
        final error = await ref
            .read(sessionControllerProvider.notifier)
            .login(_email.text, _password.text);
        if (!mounted) return;
        if (error == null) {
          context.go('/');
        } else {
          setState(() => _error = error);
        }
      }
    } on ApiException catch (error) {
      if (mounted) setState(() => _error = error.problem.title);
    } on Object {
      if (mounted) setState(() => _error = 'Could not connect. Try again.');
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: Text(widget.changePassword ? 'Change password' : 'Create account'),
      leading: widget.forced
          ? null
          : IconButton(
              tooltip: 'Back',
              onPressed: () => context.go('/'),
              icon: const Icon(Icons.arrow_back),
            ),
      automaticallyImplyLeading: false,
      actions: [
        if (widget.forced)
          TextButton(
            onPressed: _busy
                ? null
                : ref.read(sessionControllerProvider.notifier).logout,
            child: const Text('Sign out'),
          ),
      ],
    ),
    body: Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(24),
        child: SizedBox(
          width: 460,
          child: Card(
            child: Padding(
              padding: const EdgeInsets.all(28),
              child: Form(
                key: _form,
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    if (widget.forced)
                      const Padding(
                        padding: EdgeInsets.only(bottom: 20),
                        child: Text('Choose a new password before continuing.'),
                      ),
                    if (!widget.changePassword) ...[
                      TextFormField(
                        controller: _name,
                        enabled: !_busy,
                        decoration: const InputDecoration(
                          labelText: 'Full name',
                        ),
                        validator: (value) =>
                            value == null || value.trim().isEmpty
                            ? 'Enter your full name.'
                            : null,
                      ),
                      const SizedBox(height: 16),
                      TextFormField(
                        controller: _email,
                        enabled: !_busy,
                        keyboardType: TextInputType.emailAddress,
                        decoration: const InputDecoration(labelText: 'Email'),
                        validator: companyEmailError,
                      ),
                      const SizedBox(height: 16),
                      DropdownButtonFormField<String>(
                        initialValue: _role,
                        decoration: const InputDecoration(
                          labelText: 'Account role',
                        ),
                        items: const [
                          DropdownMenuItem(
                            value: 'Member',
                            child: Text('Member'),
                          ),
                          DropdownMenuItem(
                            value: 'Manager',
                            child: Text('Manager'),
                          ),
                        ],
                        onChanged: _busy
                            ? null
                            : (value) => setState(() => _role = value!),
                      ),
                      const SizedBox(height: 8),
                      const Text(
                        'Members join invited spaces. Managers create and manage their own spaces.',
                      ),
                    ] else
                      TextFormField(
                        controller: _current,
                        enabled: !_busy,
                        obscureText: true,
                        decoration: const InputDecoration(
                          labelText: 'Current password',
                        ),
                        validator: (value) => value == null || value.isEmpty
                            ? 'Enter your current password.'
                            : null,
                      ),
                    const SizedBox(height: 16),
                    TextFormField(
                      controller: _password,
                      enabled: !_busy,
                      obscureText: true,
                      decoration: InputDecoration(
                        labelText: widget.changePassword
                            ? 'New password'
                            : 'Password',
                      ),
                      validator: (value) => value == null || value.length < 8
                          ? 'Use at least 8 characters.'
                          : null,
                    ),
                    const SizedBox(height: 16),
                    TextFormField(
                      controller: _confirm,
                      enabled: !_busy,
                      obscureText: true,
                      decoration: const InputDecoration(
                        labelText: 'Confirm password',
                      ),
                      onFieldSubmitted: (_) => _submit(),
                      validator: (value) => value != _password.text
                          ? 'Passwords do not match.'
                          : null,
                    ),
                    if (_error != null)
                      Padding(
                        padding: const EdgeInsets.only(top: 16),
                        child: Semantics(
                          liveRegion: true,
                          child: Text(
                            _error!,
                            style: TextStyle(
                              color: Theme.of(context).colorScheme.error,
                            ),
                          ),
                        ),
                      ),
                    const SizedBox(height: 24),
                    FilledButton(
                      onPressed: _busy ? null : _submit,
                      child: Text(
                        _busy
                            ? 'Saving…'
                            : widget.changePassword
                            ? 'Change password'
                            : 'Create account',
                      ),
                    ),
                    if (!widget.changePassword)
                      TextButton(
                        onPressed: _busy ? null : () => context.go('/'),
                        child: const Text('Already have an account? Sign in'),
                      ),
                  ],
                ),
              ),
            ),
          ),
        ),
      ),
    ),
  );
}
