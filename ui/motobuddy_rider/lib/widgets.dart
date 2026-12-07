import 'package:material_ui/material_ui.dart';

import 'api.dart';

void showError(BuildContext context, Object error) => ScaffoldMessenger.of(
  context,
).showSnackBar(SnackBar(content: Text('$error')));

Future<void> perform(
  BuildContext context,
  Future<void> Function() action,
) async {
  try {
    await action();
  } catch (error) {
    if (context.mounted) showError(context, error);
  }
}

class LoadView<T> extends StatelessWidget {
  const LoadView(this.future, this.builder, {super.key, this.retry});

  final Future<T> future;
  final Widget Function(T value) builder;
  final VoidCallback? retry;

  @override
  Widget build(BuildContext context) => FutureBuilder<T>(
    future: future,
    builder: (context, snapshot) {
      if (snapshot.connectionState != ConnectionState.done) {
        return const Center(child: CircularProgressIndicator());
      }
      if (snapshot.hasError) {
        return Center(
          child: Padding(
            padding: const EdgeInsets.all(24),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text('${snapshot.error}'),
                if (retry != null)
                  TextButton(onPressed: retry, child: const Text('Retry')),
              ],
            ),
          ),
        );
      }
      return builder(snapshot.data as T);
    },
  );
}

class Entries extends StatefulWidget {
  const Entries({
    super.key,
    required this.load,
    required this.tile,
    required this.empty,
  });

  final Future<List<Json>> Function() load;
  final Widget Function(BuildContext, Json, VoidCallback) tile;
  final String empty;

  @override
  State<Entries> createState() => _EntriesState();
}

class _EntriesState extends State<Entries> {
  late Future<List<Json>> items = widget.load();

  void reload() => setState(() => items = widget.load());

  @override
  Widget build(BuildContext context) => LoadView(items, (rows) {
    if (rows.isEmpty) {
      return Center(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(widget.empty),
            TextButton(onPressed: reload, child: const Text('Refresh')),
          ],
        ),
      );
    }
    return RefreshIndicator(
      onRefresh: () async {
        reload();
        try {
          await items;
        } catch (_) {
          /* The load view displays the error. */
        }
      },
      child: ListView.builder(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 8),
        itemCount: rows.length,
        itemBuilder: (context, index) =>
            widget.tile(context, rows[index], reload),
      ),
    );
  }, retry: reload);
}

String distance(Json route) =>
    '${((route['distanceMeters'] as num) / 1000).toStringAsFixed(1)} km';

String localDate(BuildContext context, String stamp) {
  final date = DateTime.parse(stamp).toLocal();
  final material = MaterialLocalizations.of(context);
  return '${material.formatShortDate(date)} · ${material.formatTimeOfDay(TimeOfDay.fromDateTime(date))}';
}

class FormFieldText extends StatelessWidget {
  const FormFieldText(
    this.controller,
    this.label, {
    super.key,
    this.required = true,
    this.secret = false,
    this.numeric = false,
    this.limit,
  });
  final TextEditingController controller;
  final String label;
  final bool required;
  final bool secret;
  final bool numeric;
  final int? limit;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(bottom: 12),
    child: TextFormField(
      controller: controller,
      decoration: InputDecoration(labelText: label),
      obscureText: secret,
      maxLength: limit,
      keyboardType: numeric
          ? const TextInputType.numberWithOptions(decimal: true)
          : secret
          ? TextInputType.visiblePassword
          : TextInputType.text,
      validator: (value) => required && (value == null || value.trim().isEmpty)
          ? 'Required'
          : null,
    ),
  );
}
