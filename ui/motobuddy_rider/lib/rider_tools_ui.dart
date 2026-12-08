import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'help.dart';
import 'widgets.dart';

Map<String, String> searchFilters(Json search) => {
  for (final key in [
    'name',
    'region',
    'styleId',
    'surfaceId',
    'difficultyId',
    'minKm',
    'maxKm',
    'minRating',
    'pace',
    'hasSpace',
  ])
    if (search[key] != null && search[key] != false) key: '${search[key]}',
};

Future<void> saveSearch(
  BuildContext context,
  Api api,
  String kind,
  Map<String, String> filters,
) async {
  final name = await _textDialog(
    context,
    'Save $kind search',
    'Search name',
    60,
  );
  if (name == null || !context.mounted) return;
  await perform(context, () async {
    final query = <String, dynamic>{};
    for (final entry in filters.entries) {
      query[entry.key] = switch (entry.key) {
        'styleId' || 'surfaceId' || 'difficultyId' => int.parse(entry.value),
        'minKm' || 'maxKm' || 'minRating' => double.parse(entry.value),
        'hasSpace' => entry.value == 'true',
        _ => entry.value,
      };
    }
    await api.request(
      'rider-tools/searches',
      method: 'POST',
      body: {'kind': kind, 'label': name, ...query},
    );
    if (context.mounted)
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(const SnackBar(content: Text('Search saved')));
  });
}

Future<String?> _textDialog(
  BuildContext context,
  String title,
  String label,
  int limit,
) => showDialog<String>(
  context: context,
  builder: (_) => _TextDialog(title, label, limit),
);

class _TextDialog extends StatefulWidget {
  const _TextDialog(this.title, this.label, this.limit);
  final String title, label;
  final int limit;
  @override
  State<_TextDialog> createState() => _TextDialogState();
}

class _TextDialogState extends State<_TextDialog> {
  final text = TextEditingController();
  @override
  void dispose() {
    text.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(widget.title),
    content: FormFieldText(text, widget.label, limit: widget.limit),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: const Text('Cancel'),
      ),
      FilledButton(
        onPressed: () {
          if (text.text.trim().isNotEmpty)
            Navigator.pop(context, text.text.trim());
        },
        child: const Text('Save'),
      ),
    ],
  );
}

class SavedSearchesScreen extends StatelessWidget {
  const SavedSearchesScreen(this.api, this.open, {super.key});
  final Api api;
  final Widget Function(String kind, String path) open;

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Saved searches')),
    body: Entries(
      empty: 'Save a search from Routes or Rides.',
      load: () async => await api.page('rider-tools/searches'),
      tile: (context, search, refresh) => ListTile(
        title: Text(search['label'] as String),
        subtitle: Text(search['kind'] == 'route' ? 'Routes' : 'Rides'),
        onTap: () {
          final kind = search['kind'] as String;
          final params = searchFilters(search);
          final path = Uri(
            path: '${kind}s',
            queryParameters: params,
          ).toString();
          Navigator.of(context).push(
            MaterialPageRoute(
              builder: (_) => Scaffold(
                appBar: AppBar(title: Text(search['label'] as String)),
                body: open(kind, path),
              ),
            ),
          );
        },
        trailing: IconButton(
          icon: const Icon(Icons.delete_outline),
          tooltip: 'Delete saved search',
          onPressed: () => perform(context, () async {
            final confirm = await showDialog<bool>(
              context: context,
              builder: (context) => AlertDialog(
                title: const Text('Delete this saved search?'),
                content: Text(search['label'] as String),
                actions: [
                  TextButton(
                    onPressed: () => Navigator.pop(context, false),
                    child: const Text('Cancel'),
                  ),
                  FilledButton(
                    onPressed: () => Navigator.pop(context, true),
                    child: const Text('Delete'),
                  ),
                ],
              ),
            );
            if (confirm != true || !context.mounted) return;
            await api.request(
              "rider-tools/searches/${search['id']}",
              method: 'DELETE',
            );
            if (context.mounted) refresh();
          }),
        ),
      ),
    ),
  );
}

class PreferencesScreen extends StatefulWidget {
  const PreferencesScreen(this.api, {super.key});
  final Api api;
  @override
  State<PreferencesScreen> createState() => _PreferencesScreenState();
}

class _PreferencesScreenState extends State<PreferencesScreen> {
  static const labels = {
    'rideRegistration': 'Ride registration',
    'rideChanges': 'Ride changes and cancellations',
    'messages': 'Messages',
    'savedSearches': 'Saved search matches',
    'announcements': 'System announcements',
  };
  late Future<Json> data = widget.api.object('rider-tools/preferences');
  bool busy = false;

  Future<void> update(Json values, String key, bool value) async {
    setState(() => busy = true);
    await perform(context, () async {
      final saved = await widget.api.object(
        'rider-tools/preferences',
        method: 'PUT',
        body: {
          for (final name in labels.keys)
            name: name == key ? value : values[name] == true,
        },
      );
      if (mounted) setState(() => data = Future.value(saved));
    });
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Notification preferences')),
    body: LoadView(
      data,
      (preferences) => ListView(
        children: [
          for (final entry in labels.entries)
            SwitchListTile(
              title: Text(entry.value),
              value: preferences[entry.key] == true,
              onChanged: busy
                  ? null
                  : (value) => update(preferences, entry.key, value),
            ),
        ],
      ),
      retry: () =>
          setState(() => data = widget.api.object('rider-tools/preferences')),
    ),
  );
}

class RoadAlertsScreen extends StatefulWidget {
  const RoadAlertsScreen(this.api, this.routeId, this.riderId, {super.key});
  final Api api;
  final int routeId, riderId;
  @override
  State<RoadAlertsScreen> createState() => _RoadAlertsScreenState();
}

class _RoadAlertsScreenState extends State<RoadAlertsScreen> {
  int revision = 0;
  String get path => 'rider-tools/routes/${widget.routeId}/alerts';

  Future<void> add() async {
    final result = await showDialog<Json>(
      context: context,
      builder: (_) => const _RoadAlertDialog(),
    );
    if (!mounted || result == null) return;
    await perform(context, () async {
      await widget.api.request(path, method: 'POST', body: result);
      if (mounted) setState(() => revision++);
    });
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: const Text('Road alerts'),
      actions: [TextButton(onPressed: add, child: const Text('Add alert'))],
    ),
    body: Column(
      children: [
        const Padding(
          padding: EdgeInsets.all(16),
          child: Text(
            'Rider reports may change. Check official road information before travelling.',
          ),
        ),
        Expanded(
          child: Entries(
            key: ValueKey(revision),
            empty: 'No active road alerts',
            load: () async => await widget.api.page(path),
            tile: (context, alert, _) => ListTile(
              title: Text(
                "${roadAlertKinds[alert['kind']] ?? alert['kind']} · ${alert['riderName']}",
              ),
              subtitle: Text(
                "${alert['text']}\nExpires ${localDate(context, alert['expiresAt'] as String)}",
              ),
              trailing: alert['riderId'] == widget.riderId
                  ? null
                  : IconButton(
                      icon: const Icon(Icons.flag_outlined),
                      tooltip: 'Report alert',
                      onPressed: () => reportContent(
                        context,
                        widget.api,
                        'roadAlert',
                        alert['id'] as int,
                      ),
                    ),
            ),
          ),
        ),
      ],
    ),
  );
}

const roadAlertKinds = {
  'Roadworks': 'Roadworks',
  'Closure': 'Closure',
  'SurfaceDamage': 'Surface damage',
  'Other': 'Other',
};

class _RoadAlertDialog extends StatefulWidget {
  const _RoadAlertDialog();
  @override
  State<_RoadAlertDialog> createState() => _RoadAlertDialogState();
}

class _RoadAlertDialogState extends State<_RoadAlertDialog> {
  String kind = 'Roadworks';
  int days = 1;
  final text = TextEditingController();
  @override
  void dispose() {
    text.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    scrollable: true,
    title: const Text('Add road alert'),
    content: Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        DropdownButtonFormField<String>(
          initialValue: kind,
          decoration: const InputDecoration(labelText: 'Type'),
          items: [
            for (final entry in roadAlertKinds.entries)
              DropdownMenuItem(value: entry.key, child: Text(entry.value)),
          ],
          onChanged: (value) => kind = value!,
        ),
        const SizedBox(height: 12),
        FormFieldText(text, 'Location and condition', limit: 1000),
        DropdownButtonFormField<int>(
          initialValue: days,
          decoration: const InputDecoration(labelText: 'Expires after'),
          items: [
            for (final option in [1, 3, 7, 14, 30])
              DropdownMenuItem(
                value: option,
                child: Text(option == 1 ? '1 day' : '$option days'),
              ),
          ],
          onChanged: (value) => days = value!,
        ),
      ],
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: const Text('Cancel'),
      ),
      FilledButton(
        onPressed: () {
          if (text.text.trim().isNotEmpty)
            Navigator.pop(context, <String, dynamic>{
              'kind': kind,
              'text': text.text.trim(),
              'expiresAt': DateTime.now()
                  .toUtc()
                  .add(Duration(days: days))
                  .toIso8601String(),
            });
        },
        child: const Text('Publish'),
      ),
    ],
  );
}

class AttendanceScreen extends StatefulWidget {
  const AttendanceScreen(
    this.api,
    this.rideId, {
    super.key,
    this.completed = false,
  });
  final Api api;
  final int rideId;
  final bool completed;
  @override
  State<AttendanceScreen> createState() => _AttendanceScreenState();
}

class _AttendanceScreenState extends State<AttendanceScreen> {
  final selected = <int>{};
  late Future<List<Json>> data = load();
  bool busy = false;
  Future<List<Json>> load() async =>
      await widget.api.page('rides/${widget.rideId}/attendance');

  Future<void> complete() async {
    final confirm = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Complete this ride?'),
        content: Text(
          'Confirm ${selected.length} attendees. Confirmed riders can submit one verified review.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Go back'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Complete ride'),
          ),
        ],
      ),
    );
    if (confirm != true || !mounted) return;
    setState(() => busy = true);
    await perform(context, () async {
      await widget.api.request(
        'rides/${widget.rideId}/complete',
        method: 'POST',
        body: {'attendedRiderIds': selected.toList()},
      );
      if (mounted) Navigator.pop(context, true);
    });
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Ride attendance')),
    body: LoadView(
      data,
      (rows) => ListView(
        padding: const EdgeInsets.all(16),
        children: [
          if (rows.isEmpty) const Text('There are no accepted participants.'),
          for (final row in rows)
            CheckboxListTile(
              title: Text(row['riderName'] as String),
              value: widget.completed
                  ? row['attended'] == true
                  : selected.contains(row['riderId']),
              onChanged: busy || widget.completed
                  ? null
                  : (value) => setState(() {
                      final id = row['riderId'] as int;
                      if (value == true) {
                        selected.add(id);
                      } else {
                        selected.remove(id);
                      }
                    }),
            ),
          if (!widget.completed)
            FilledButton(
              onPressed: busy ? null : complete,
              child: const Text('Confirm attendance'),
            ),
        ],
      ),
      retry: () => setState(() => data = load()),
    ),
  );
}

class RideWeather extends StatefulWidget {
  const RideWeather(this.api, this.rideId, {super.key});
  final Api api;
  final int rideId;
  @override
  State<RideWeather> createState() => _RideWeatherState();
}

class _RideWeatherState extends State<RideWeather> {
  Future<Json>? forecast;
  void load() => setState(
    () => forecast = widget.api.object('rides/${widget.rideId}/weather'),
  );

  @override
  Widget build(BuildContext context) => forecast == null
      ? OutlinedButton.icon(
          onPressed: load,
          icon: const Icon(Icons.cloud_outlined),
          label: const Text('Show forecast'),
        )
      : Card(
          child: Padding(
            padding: const EdgeInsets.all(12),
            child: LoadView(forecast!, (data) {
              final weather = data['forecast'] as Json?;
              return weather == null
                  ? const Text('Forecast unavailable for this ride.')
                  : ListTile(
                      title: Text(
                        "Route start forecast · ${weather['temperatureC']} °C",
                      ),
                      subtitle: Text(
                        "${localDate(context, weather['forecastAt'] as String)} · "
                        "${weather['precipitationMm']} mm rain · ${weather['windKmh']} km/h wind · Open-Meteo",
                      ),
                    );
            }, retry: load),
          ),
        );
}

class RatingDialog extends StatefulWidget {
  const RatingDialog(this.rating, {super.key});
  final Json? rating;
  @override
  State<RatingDialog> createState() => _RatingDialogState();
}

class _RatingDialogState extends State<RatingDialog> {
  late final review = TextEditingController(
    text: widget.rating?['review'] as String?,
  );
  late int stars = widget.rating?['stars'] as int? ?? 5;

  @override
  void dispose() {
    review.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: const Text('Rate route'),
    content: Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        DropdownButtonFormField(
          initialValue: stars,
          decoration: const InputDecoration(labelText: 'Stars'),
          items: [
            for (var score = 1; score <= 5; score++)
              DropdownMenuItem(value: score, child: Text('$score / 5')),
          ],
          onChanged: (value) => setState(() => stars = value!),
        ),
        const SizedBox(height: 12),
        FormFieldText(review, 'Review', required: false, limit: 1000),
      ],
    ),
    actions: [
      FilledButton(
        onPressed: () => Navigator.pop(context, <String, dynamic>{
          'stars': stars,
          'review': review.text.trim(),
        }),
        child: const Text('Save rating'),
      ),
    ],
  );
}

class VerifiedReviewsScreen extends StatelessWidget {
  const VerifiedReviewsScreen(this.api, this.path, {super.key});
  final Api api;
  final String path;

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Verified ride reviews')),
    body: Entries(
      load: () => api.page(path),
      empty: 'No verified reviews yet',
      tile: (_, review, __) => ListTile(
        title: Text("${review['riderName']} · ${review['stars']} / 5"),
        subtitle: Text(review['review'] as String? ?? ''),
      ),
    ),
  );
}
