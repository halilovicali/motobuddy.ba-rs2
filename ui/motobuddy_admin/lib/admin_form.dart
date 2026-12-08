import 'package:material_ui/material_ui.dart';
import 'package:motobuddy_rider/api.dart';
import 'package:motobuddy_rider/widgets.dart';

class Field {
  const Field(
    this.key,
    this.label, {
    this.options = const [],
    this.choices,
    this.required = false,
    this.number = false,
    this.date = false,
    this.flag = false,
    this.long = false,
  });
  final String key;
  final String label;
  final List<String> options;
  final Map<String, String>? choices;
  Map<String, String> get labels =>
      choices ?? {for (final option in options) option: option};
  final bool required, number, date, flag, long;
}

Future<Json?> adminForm(
  BuildContext context,
  String title,
  List<Field> fields, {
  Json initial = const {},
  Future<void> Function(Json)? save,
}) => showDialog<Json>(
  context: context,
  builder: (_) => _Editor(title, fields, initial, save),
);

class _Editor extends StatefulWidget {
  const _Editor(this.title, this.fields, this.initial, this.save);
  final String title;
  final List<Field> fields;
  final Json initial;
  final Future<void> Function(Json)? save;
  @override
  State<_Editor> createState() => _EditorState();
}

class _EditorState extends State<_Editor> {
  final form = GlobalKey<FormState>();
  ApiError? failure;
  bool saving = false;

  String? errorFor(Field field) =>
      failure?.fieldErrors[field.key.toLowerCase()];
  late final Json values = Map.of(widget.initial);
  late final controllers = {
    for (final field in widget.fields.where(
      (field) =>
          field.choices == null &&
          field.options.isEmpty &&
          !field.flag &&
          !field.date,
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

  Future<void> submit() async {
    if (!form.currentState!.validate()) return;
    final result = <String, dynamic>{};
    for (final field in widget.fields) {
      final text = controllers[field.key]?.text.trim();
      if (field.flag) {
        result[field.key] = values[field.key] == true;
      } else if (field.choices != null || field.options.isNotEmpty) {
        if (field.labels.containsKey(values[field.key]?.toString())) {
          final value = values[field.key].toString();
          result[field.key] = field.number ? int.parse(value) : value;
        }
      } else if (field.date) {
        if (values[field.key] case final String timestamp) {
          result[field.key] = DateTime.parse(
            timestamp,
          ).toUtc().toIso8601String();
        }
      } else if (text != null && text.isNotEmpty) {
        result[field.key] = field.number ? int.parse(text) : text;
      }
    }
    final save = widget.save;
    if (save != null) {
      setState(() {
        saving = true;
        failure = null;
      });
      try {
        await save(result);
      } on ApiError catch (error) {
        if (mounted)
          setState(() {
            failure = error;
            saving = false;
          });
        return;
      }
    }
    if (mounted) Navigator.pop(context, result);
  }

  Future<DateTime?> _pickDateTime(String? previous) async {
    final start =
        DateTime.tryParse(previous ?? '')?.toLocal() ?? DateTime.now();
    final day = await showDatePicker(
      context: context,
      initialDate: start,
      firstDate: DateTime(1900),
      lastDate: DateTime(2200),
    );
    if (day == null || !mounted) return null;
    final time = await showTimePicker(
      context: context,
      initialTime: TimeOfDay.fromDateTime(start),
    );
    return time == null
        ? null
        : DateTime(day.year, day.month, day.day, time.hour, time.minute);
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
                  Field(date: true) => FormField<String>(
                    initialValue: values[field.key] as String?,
                    validator: (value) => field.required && value == null
                        ? 'Choose a date and time'
                        : null,
                    builder: (state) => InputDecorator(
                      decoration: InputDecoration(
                        labelText: field.label,
                        errorText: state.errorText ?? errorFor(field),
                      ),
                      child: Row(
                        children: [
                          Expanded(
                            child: TextButton.icon(
                              icon: const Icon(Icons.event_outlined),
                              label: Text(
                                state.value == null
                                    ? 'Choose'
                                    : localDate(context, state.value!),
                              ),
                              onPressed: () async {
                                final date = await _pickDateTime(state.value);
                                if (date == null || !state.mounted) return;
                                final value = date.toIso8601String();
                                values[field.key] = value;
                                state.didChange(value);
                              },
                            ),
                          ),
                          if (!field.required && state.value != null)
                            IconButton(
                              tooltip: 'Clear date',
                              icon: const Icon(Icons.clear),
                              onPressed: () {
                                values.remove(field.key);
                                state.didChange(null);
                              },
                            ),
                        ],
                      ),
                    ),
                  ),
                  Field()
                      when field.choices != null || field.options.isNotEmpty =>
                    DropdownButtonFormField<String>(
                      initialValue:
                          field.labels.containsKey(
                            values[field.key]?.toString(),
                          )
                          ? values[field.key]?.toString()
                          : null,
                      isExpanded: true,
                      decoration: InputDecoration(
                        labelText: field.label,
                        errorText: errorFor(field),
                      ),
                      items: [
                        if (!field.required)
                          const DropdownMenuItem(child: Text('Any')),
                        for (final option in field.labels.entries)
                          DropdownMenuItem(
                            value: option.key,
                            child: Text(option.value),
                          ),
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
                      errorText: errorFor(field),
                    ),
                    validator: (value) {
                      final text = value?.trim() ?? '';
                      if (text.isEmpty)
                        return field.required ? 'Required' : null;
                      if (field.number && int.tryParse(text) == null)
                        return 'Enter a whole number';
                      return null;
                    },
                  ),
                },
              ),
            if (failure case final error?
                when !widget.fields.any((field) => errorFor(field) != null))
              Text(
                error.message,
                style: TextStyle(color: Theme.of(context).colorScheme.error),
              ),
          ],
        ),
      ),
    ),
    actions: [
      TextButton(
        onPressed: saving ? null : () => Navigator.pop(context),
        child: const Text('Cancel'),
      ),
      FilledButton(
        onPressed: saving ? null : submit,
        child: Text(
          saving
              ? 'Saving…'
              : widget.save == null
              ? 'Continue'
              : 'Save',
        ),
      ),
    ],
  );
}
