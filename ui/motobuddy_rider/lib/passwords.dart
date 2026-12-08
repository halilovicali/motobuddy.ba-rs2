import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'widgets.dart';

String? validateEmail(String? value) =>
    RegExp(r'^[^\s@]+@[^\s@]+\.[^\s@]+$').hasMatch(value?.trim() ?? '')
    ? null
    : 'Enter an email address such as name@example.com.';

String? validatePassword(String? value) =>
    value != null && value.length >= 8 && value.length <= 128
    ? null
    : 'Enter between 8 and 128 characters.';

class PasswordScreen extends StatefulWidget {
  const PasswordScreen(this.api, {this.change = false, super.key});
  final Api api;
  final bool change;

  @override
  State<PasswordScreen> createState() => _PasswordScreenState();
}

class _PasswordScreenState extends State<PasswordScreen> {
  final form = GlobalKey<FormState>();
  final email = TextEditingController();
  final code = TextEditingController();
  final current = TextEditingController();
  final password = TextEditingController();
  final confirmation = TextEditingController();
  bool sent = false;
  bool busy = false;

  @override
  void dispose() {
    for (final controller in [email, code, current, password, confirmation]) {
      controller.dispose();
    }
    super.dispose();
  }

  Future<void> submit() async {
    if (!form.currentState!.validate()) return;
    setState(() => busy = true);
    await perform(context, () async {
      if (!widget.change && !sent) {
        await widget.api.request(
          'accounts/login/recovery',
          method: 'POST',
          body: {'email': email.text.trim()},
        );
        if (mounted) setState(() => sent = true);
        return;
      }
      await widget.api.request(
        widget.change ? 'accounts/me/password' : 'accounts/login/reset',
        method: widget.change ? 'PUT' : 'POST',
        body: {
          if (widget.change)
            'currentPassword': current.text
          else
            'code': code.text.trim(),
          'newPassword': password.text,
          'confirmPassword': confirmation.text,
        },
      );
      if (!mounted) return;
      if (widget.change) widget.api.expireSession();
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(
          content: Text('Password saved. Sign in with your new password.'),
        ),
      );
      if (!widget.change) Navigator.of(context).pop();
    });
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: Text(widget.change ? 'Change password' : 'Reset password'),
    ),
    body: Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(24),
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 440),
          child: Form(
            key: form,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                if (widget.change)
                  FormFieldText(current, 'Current password', secret: true)
                else if (!sent)
                  FormFieldText(
                    email,
                    'Account email',
                    validator: validateEmail,
                  )
                else ...[
                  const Text(
                    'If the account exists, its recovery code will arrive by email.',
                  ),
                  FormFieldText(
                    code,
                    'Recovery code',
                    validator: (value) =>
                        RegExp(
                          r'^[a-fA-F0-9]{64}$',
                        ).hasMatch(value?.trim() ?? '')
                        ? null
                        : 'Enter the 64-character code from the email.',
                  ),
                ],
                if (widget.change || sent) ...[
                  FormFieldText(
                    password,
                    'New password',
                    secret: true,
                    validator: validatePassword,
                  ),
                  FormFieldText(
                    confirmation,
                    'Confirm password',
                    secret: true,
                    validator: (value) => value == password.text
                        ? null
                        : 'The passwords must match.',
                  ),
                ],
                FilledButton(
                  onPressed: busy ? null : submit,
                  child: Text(
                    widget.change || sent
                        ? 'Save password'
                        : 'Send recovery code',
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    ),
  );
}
