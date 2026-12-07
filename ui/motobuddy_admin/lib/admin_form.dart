import 'package:material_ui/material_ui.dart';
import 'package:motobuddy_rider/api.dart';

class Field {
  const Field(
    this.key,
    this.label, {
    this.options = const [],
    this.required = false,
    this.number = false,
    this.date = false,
    this.flag = false,
    this.long = false,
  });
  final String key;
  final String label;
  final List<String> options;
  final bool required, number, date, flag, long;
}

Future<Json?> adminForm(
  BuildContext context,
  String title,
  List<Field> fields, {
  Json initial = const {},
}) => showDialog<Json>(
  context: context,
  builder: (_) => _Editor(title, fields, initial),
);

class _Editor extends StatefulWidget {
  const _Editor(this.title, this.fields, this.initial);
  final String title;
  final List<Field> fields;
  final Json initial;
  @override
  State<_Editor> createState() => _EditorState();
}

class _EditorState extends State<_Editor> {
  final form = GlobalKey<FormState>();
  late final Json values = Map.of(widget.initial);
  late final controllers = {
    for (final field in widget.fields.where(
      (field) => field.options.isEmpty && !field.flag,
    ))
      field.key: TextEditingController(
        text: widget.initial[field.key]?.toString(),
      ),
  };

  @override
  void dispose() {
    for (final field in controllers.values) {
      field.dispose();
    }
    super.dispose();
  }

  void submit() {
    if (!form.currentState!.validate()) return;
    final result = <String, dynamic>{};
    for (final field in widget.fields) {
      final text = controllers[field.key]?.text.trim();
      if (field.flag) {
        result[field.key] = values[field.key] == true;
      } else if (field.options.isNotEmpty) {
        if (values[field.key] != null) result[field.key] = values[field.key];
      } else if (text != null && text.isNotEmpty) {
        result[field.key] = field.number
            ? int.parse(text)
            : field.date
            ? DateTime.parse(text).toUtc().toIso8601String()
            : text;
      }
    }
    Navigator.pop(context, result);
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(widget.title),
    scrollable: true,
    content: SizedBox(
      width: 490,
      child: Form(
        key: form,
        child: Column(
          children: [
            for (final field in widget.fields)
              Padding(
                padding: const EdgeInsets.only(bottom: 12),
                child: switch (field) {
                  Field(flag: true) => SwitchListTile(
                    title: Text(field.label),
                    value: values[field.key] == true,
                    onChanged: (value) =>
                        setState(() => values[field.key] = value),
                  ),
                  Field(options: final options) when options.isNotEmpty =>
                    DropdownButtonFormField<String>(
                      initialValue: values[field.key] as String?,
                      decoration: InputDecoration(labelText: field.label),
                      items: [
                        for (final option in options)
                          DropdownMenuItem(value: option, child: Text(option)),
                      ],
                      onChanged: (value) => values[field.key] = value,
                      validator: (value) =>
                          field.required && value == null ? 'Required' : null,
                    ),
                  _ => TextFormField(
                    controller: controllers[field.key],
                    keyboardType: field.number
                        ? TextInputType.number
                        : TextInputType.text,
                    minLines: field.long ? 3 : 1,
                    maxLines: field.long ? 6 : 1,
                    decoration: InputDecoration(
                      labelText: field.label,
                      hintText: field.date ? '2026-12-07 14:30' : null,
                    ),
                    validator: (value) {
                      final text = value?.trim() ?? '';
                      if (text.isEmpty)
                        return field.required ? 'Required' : null;
                      if (field.number && int.tryParse(text) == null)
                        return 'Enter a whole number';
                      if (field.date && DateTime.tryParse(text) == null)
                        return 'Enter a date and time';
                      return null;
                    },
                  ),
                },
              ),
          ],
        ),
      ),
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: const Text('Cancel'),
      ),
      FilledButton(onPressed: submit, child: const Text('Continue')),
    ],
  );
}
