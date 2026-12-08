import 'dart:convert';

import 'package:file_selector/file_selector.dart';
import 'package:material_ui/material_ui.dart';
import 'package:latlong2/latlong.dart';

import 'api.dart';
import 'download.dart';
import 'rider_tools_ui.dart';
import 'help.dart';
import 'discussion.dart';
import 'rides.dart';
import 'route_map.dart';
import 'widgets.dart';

const categoryKinds = {
  'styleId': 'RidingStyle',
  'surfaceId': 'Surface',
  'difficultyId': 'Difficulty',
};
const categoryLabels = {
  'styleId': 'Riding style',
  'surfaceId': 'Surface',
  'difficultyId': 'Difficulty',
};

Future<List<Json>> categories(Api api) async => await api.page('categories');

class RoutesView extends StatefulWidget {
  const RoutesView(this.api, this.riderId, {super.key});
  final Api api;
  final int riderId;

  @override
  State<RoutesView> createState() => _RoutesViewState();
}

class _RoutesViewState extends State<RoutesView> {
  Map<String, String> filters = {};
  int revision = 0;

  Future<void> openFilters() async {
    await perform(context, () async {
      final items = await categories(widget.api);
      if (!mounted) return;
      final result = await showDialog<Map<String, String>>(
        context: context,
        builder: (_) => RouteFilters(items, filters),
      );
      if (result != null && mounted) setState(() => filters = result);
    });
  }

  Future<void> importGpx() async {
    await perform(context, () async {
      final file = await openFile(
        acceptedTypeGroups: const [
          XTypeGroup(
            label: 'GPX',
            extensions: ['gpx'],
            mimeTypes: ['application/gpx+xml', 'application/xml', 'text/xml'],
          ),
        ],
      );
      if (file == null || !mounted) return;
      if (await file.length() > 2000000)
        throw ApiError('Choose a GPX file of up to 2 MB.');
      final gpx = utf8.decode(await file.readAsBytes());
      final preview = await widget.api.object(
        'routes/gpx/preview',
        method: 'POST',
        body: {'gpx': gpx},
      );
      if (!mounted) return;
      final saved = await Navigator.of(context).push<bool>(
        MaterialPageRoute(
          builder: (_) => RoutePlanner(widget.api, imported: preview, gpx: gpx),
        ),
      );
      if (saved == true && mounted) setState(() => revision++);
    });
  }

  @override
  Widget build(BuildContext context) => Column(
    children: [
      Padding(
        padding: const EdgeInsets.all(12),
        child: Wrap(
          spacing: 12,
          runSpacing: 8,
          children: [
            OutlinedButton.icon(
              onPressed: openFilters,
              icon: const Icon(Icons.tune),
              label: Text(
                filters.isEmpty ? 'Filters' : 'Filters (${filters.length})',
              ),
            ),
            OutlinedButton(
              onPressed: () =>
                  saveSearch(context, widget.api, 'route', filters),
              child: const Text('Save search'),
            ),
            OutlinedButton(
              onPressed: importGpx,
              child: const Text('Import GPX'),
            ),
            FilledButton.icon(
              icon: const Icon(Icons.add),
              label: const Text('Plan route'),
              onPressed: () async {
                final saved = await Navigator.of(context).push<bool>(
                  MaterialPageRoute(builder: (_) => RoutePlanner(widget.api)),
                );
                if (saved == true && mounted) setState(() => revision++);
              },
            ),
          ],
        ),
      ),
      Expanded(
        child: RouteEntries(
          widget.api,
          widget.riderId,
          Uri(
            path: 'routes',
            queryParameters: filters.isEmpty ? null : filters,
          ).toString(),
          key: ValueKey((revision, filters)),
        ),
      ),
    ],
  );
}

class RouteEntries extends StatelessWidget {
  const RouteEntries(this.api, this.riderId, this.path, {super.key});
  final Api api;
  final int riderId;
  final String path;

  @override
  Widget build(BuildContext context) => Entries(
    load: () => api.page(path),
    empty: 'No routes found',
    tile: (context, route, refresh) => Card(
      child: ListTile(
        title: Text(route['name'] as String),
        subtitle: Text('${route['region']} · ${distance(route)}'),
        trailing: const Icon(Icons.chevron_right),
        onTap: () async {
          await Navigator.of(context).push(
            MaterialPageRoute(
              builder: (_) =>
                  RouteDetailsScreen(api, riderId, route['id'] as int),
            ),
          );
          if (context.mounted) refresh();
        },
      ),
    ),
  );
}

List<DropdownMenuItem<int>> categoryItems(List<Json> all, String key) => [
  for (final category in all.where(
    (category) =>
        category['kind'] == (key == 'regionId' ? 'Region' : categoryKinds[key]),
  ))
    DropdownMenuItem(
      value: category['id'] as int,
      child: Text(category['name'] as String),
    ),
];

class RouteFilters extends StatefulWidget {
  const RouteFilters(this.categories, this.filters, {super.key});
  final List<Json> categories;
  final Map<String, String> filters;
  @override
  State<RouteFilters> createState() => _RouteFiltersState();
}

class _RouteFiltersState extends State<RouteFilters> {
  static const labels = {
    'name': 'Name',
    'minKm': 'Minimum km',
    'maxKm': 'Maximum km',
    'minRating': 'Minimum rating',
  };
  late final fields = labels.map(
    (key, _) => MapEntry(key, TextEditingController(text: widget.filters[key])),
  );
  late final selected = Map<String, String>.of(widget.filters);

  @override
  void dispose() {
    for (final field in fields.values) {
      field.dispose();
    }
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: const Text('Filter routes'),
    scrollable: true,
    content: SizedBox(
      width: 420,
      child: Column(
        children: [
          for (final item in labels.entries)
            FormFieldText(
              fields[item.key]!,
              item.value,
              required: false,
              numeric: item.key != 'name',
            ),
          RegionPicker(
            widget.categories,
            selected['region'],
            (value) => setState(() {
              if (value == null) {
                selected.remove('region');
              } else {
                selected['region'] = value;
              }
            }),
          ),
          for (final key in categoryKinds.keys)
            Padding(
              padding: const EdgeInsets.only(bottom: 12),
              child: DropdownButtonFormField<int>(
                initialValue: int.tryParse(selected[key] ?? ''),
                decoration: InputDecoration(labelText: categoryLabels[key]),
                items: [
                  const DropdownMenuItem(child: Text('Any')),
                  ...categoryItems(widget.categories, key),
                ],
                onChanged: (id) => setState(() {
                  if (id == null) {
                    selected.remove(key);
                  } else {
                    selected[key] = '$id';
                  }
                }),
              ),
            ),
        ],
      ),
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context, <String, String>{}),
        child: const Text('Clear'),
      ),
      FilledButton(
        onPressed: () {
          for (final item in fields.entries) {
            final value = item.value.text.trim();
            if (value.isEmpty) {
              selected.remove(item.key);
            } else {
              selected[item.key] = value;
            }
          }
          Navigator.pop(context, selected);
        },
        child: const Text('Apply'),
      ),
    ],
  );
}

class RoutePlanner extends StatefulWidget {
  const RoutePlanner(
    this.api, {
    super.key,
    this.existing,
    this.imported,
    this.gpx,
  });
  final Json? imported;
  final String? gpx;
  final Api api;
  final Json? existing;
  @override
  State<RoutePlanner> createState() => _RoutePlannerState();
}

class _RoutePlannerState extends State<RoutePlanner> {
  final form = GlobalKey<FormState>();
  Json? get route => widget.existing?['route'] as Json?;
  late final name = TextEditingController(
    text: (route?['name'] ?? widget.imported?['name']) as String?,
  );
  late final description = TextEditingController(
    text: widget.existing?['description'] as String?,
  );
  late Json? path =
      (widget.existing?['path'] ?? widget.imported?['path']) as Json?;
  late final points = path == null
      ? <LatLng>[]
      : coordinates(path!['waypoints']);
  late final selected = <String, int>{
    if (route != null) 'regionId': route!['regionCategory']['id'] as int,
    if (route != null)
      for (final key in categoryKinds.keys)
        key: route![key.replaceFirst('Id', '')]['id'] as int,
  };
  late String visibility = route?['visibility'] as String? ?? 'Private';
  late Future<List<Json>> all = categories(widget.api);
  bool busy = false;
  int preview = 0;

  @override
  void dispose() {
    for (final field in [name, description]) {
      field.dispose();
    }
    super.dispose();
  }

  List<Json> get waypoints => [
    for (final point in points)
      {'latitude': point.latitude, 'longitude': point.longitude},
  ];

  Future<void> submit({required bool save}) async {
    if (points.length < 2 || (save && !form.currentState!.validate())) return;
    setState(() => busy = true);
    await perform(context, () async {
      if (!save) {
        final result = await widget.api.object(
          'routes/plan',
          method: 'POST',
          body: {'waypoints': waypoints},
        );
        if (mounted)
          setState(() {
            path = result;
            preview++;
          });
        return;
      }
      final fields = <String, dynamic>{
        'name': name.text.trim(),
        'description': description.text.trim(),
        'visibility': visibility,
        'waypoints': waypoints,
        ...selected,
      };
      if (widget.gpx != null) {
        await widget.api.request(
          'routes/gpx/import',
          method: 'POST',
          body: {'gpx': widget.gpx, 'route': fields},
        );
      } else {
        await widget.api.request(
          route == null ? 'routes' : 'routes/${route!['id']}',
          method: route == null ? 'POST' : 'PUT',
          body: fields,
        );
      }
      if (mounted) Navigator.pop(context, true);
    });
    if (mounted) setState(() => busy = false);
  }

  List<Json> withPreviousCategory(List<Json> list, String key) {
    final previous =
        route?[key == 'regionId'
                ? 'regionCategory'
                : key.replaceFirst('Id', '')]
            as Json?;
    return previous != null &&
            !list.any((value) => value['id'] == previous['id'])
        ? [...list, previous]
        : list;
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: Text(
        widget.gpx != null
            ? 'Preview GPX import'
            : route == null
            ? 'Plan a route'
            : 'Edit route',
      ),
    ),
    body: LoadView(
      all,
      (list) =>
          ['regionId', ...categoryKinds.keys].any(
            (key) =>
                categoryItems(withPreviousCategory(list, key), key).isEmpty,
          )
          ? const Center(
              child: Padding(
                padding: EdgeInsets.all(24),
                child: Text(
                  'Ask an administrator to add an active region, riding style, surface, and difficulty.',
                ),
              ),
            )
          : Form(
              key: form,
              child: ListView(
                padding: const EdgeInsets.all(16),
                children: [
                  Text(
                    widget.gpx == null
                        ? 'Tap the map to add your start, destination, and any waypoints.'
                        : 'Review the GPX path, add the route details, and choose who can see it.',
                  ),
                  const SizedBox(height: 12),
                  RouteMap(
                    key: ValueKey(preview),
                    waypoints: points,
                    geometry: path == null
                        ? []
                        : coordinates(path!['geometry']),
                    onTap: widget.gpx != null || busy || points.length >= 25
                        ? null
                        : (point) => setState(() {
                            points.add(point);
                            path = null;
                          }),
                  ),
                  if (widget.gpx == null)
                    Wrap(
                      spacing: 8,
                      crossAxisAlignment: WrapCrossAlignment.center,
                      children: [
                        Text('${points.length} / 25 points'),
                        TextButton(
                          onPressed: busy || points.isEmpty
                              ? null
                              : () => setState(() {
                                  points.removeLast();
                                  path = null;
                                }),
                          child: const Text('Undo point'),
                        ),
                        OutlinedButton(
                          onPressed: busy || points.length < 2
                              ? null
                              : () => submit(save: false),
                          child: const Text('Preview route'),
                        ),
                      ],
                    ),
                  if (path != null)
                    Text(
                      '${distance(path!)} · ${((path!['durationSeconds'] as num) / 60).round()} min',
                    ),
                  const SizedBox(height: 16),
                  FormFieldText(name, 'Route name', limit: 100),
                  FormFieldText(
                    description,
                    'Description',
                    required: false,
                    limit: 2000,
                  ),
                  for (final key in ['regionId', ...categoryKinds.keys])
                    Padding(
                      padding: const EdgeInsets.only(bottom: 12),
                      child: DropdownButtonFormField<int>(
                        initialValue: selected[key],
                        decoration: InputDecoration(
                          labelText: key == 'regionId'
                              ? 'Region'
                              : categoryLabels[key],
                        ),
                        items: categoryItems(
                          withPreviousCategory(list, key),
                          key,
                        ),
                        onChanged: busy
                            ? null
                            : (value) => setState(() => selected[key] = value!),
                        validator: (value) => value == null ? 'Required' : null,
                      ),
                    ),
                  SwitchListTile(
                    title: const Text('Public route'),
                    subtitle: Text(visibility),
                    value: visibility == 'Public',
                    onChanged: busy
                        ? null
                        : (value) => setState(
                            () => visibility = value ? 'Public' : 'Private',
                          ),
                  ),
                  FilledButton(
                    onPressed: busy || path == null
                        ? null
                        : () => submit(save: true),
                    child: Text(busy ? 'Please wait…' : 'Save route'),
                  ),
                ],
              ),
            ),
      retry: () => setState(() => all = categories(widget.api)),
    ),
  );
}

class RouteDetailsScreen extends StatefulWidget {
  const RouteDetailsScreen(this.api, this.riderId, this.id, {super.key});
  final Api api;
  final int riderId;
  final int id;
  @override
  State<RouteDetailsScreen> createState() => _RouteDetailsScreenState();
}

class _RouteDetailsScreenState extends State<RouteDetailsScreen> {
  late Future<(Json, List<Json>)> data = load();
  bool busy = false;
  String get endpoint => 'routes/${widget.id}';

  Future<(Json, List<Json>)> load() async {
    final results = await Future.wait([
      widget.api.object(endpoint),
      widget.api.page('$endpoint/ratings'),
    ]);
    return (results[0] as Json, results[1] as List<Json>);
  }

  Future<void> change(Future<void> Function() action) async {
    setState(() => busy = true);
    await perform(context, () async {
      await action();
      if (mounted) setState(() => data = load());
    });
    if (mounted) setState(() => busy = false);
  }

  Future<void> rate(Json? current) async {
    final result = await showDialog<Json>(
      context: context,
      builder: (_) => RatingDialog(current),
    );
    if (result != null && mounted) {
      await change(() async {
        await widget.api.request(
          '$endpoint/rating',
          method: 'PUT',
          body: result,
        );
      });
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Route details')),
    body: LoadView(data, (value) {
      final (details, reviews) = value;
      final route = details['route'] as Json;
      final path = details['path'] as Json;
      final favorite = details['isFavorite'] == true;
      final own = route['authorId'] == widget.riderId;
      return ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Text(
            route['name'] as String,
            style: Theme.of(context).textTheme.headlineSmall,
          ),
          Text(
            '${route['region']} · ${route['authorName']} · ${route['visibility']}',
          ),
          Text(
            '${distance(route)} · ${((route['durationSeconds'] as num) / 60).round()} min',
          ),
          Text(
            [
              'style',
              'surface',
              'difficulty',
            ].map((key) => route[key]['name']).join(' · '),
          ),
          if ((details['description'] as String?)?.isNotEmpty ?? false)
            Text(details['description'] as String),
          const SizedBox(height: 12),
          if (details['sourceRouteId'] case final int source)
            TextButton(
              onPressed: () => Navigator.of(context).push(
                MaterialPageRoute(
                  builder: (_) =>
                      RouteDetailsScreen(widget.api, widget.riderId, source),
                ),
              ),
              child: const Text('View original route'),
            ),
          RouteMap(
            key: ObjectKey(path),
            geometry: coordinates(path['geometry']),
            waypoints: coordinates(path['waypoints']),
          ),
          Wrap(
            spacing: 12,
            children: [
              TextButton(
                onPressed: busy
                    ? null
                    : () => perform(context, () async {
                        final gpx =
                            await widget.api.request('$endpoint/gpx') as String;
                        await downloadGpx(
                          'motobuddy-route-${widget.id}.gpx',
                          gpx,
                        );
                      }),
                child: const Text('Export GPX'),
              ),
              if (route['visibility'] == 'Public') ...[
                TextButton(
                  onPressed: busy
                      ? null
                      : () => change(() async {
                          final clone = await widget.api.object(
                            '$endpoint/clone',
                            method: 'POST',
                          );
                          if (!mounted) return;
                          final id = clone['route']['id'] as int;
                          await Navigator.of(context).push(
                            MaterialPageRoute(
                              builder: (_) => RouteDetailsScreen(
                                widget.api,
                                widget.riderId,
                                id,
                              ),
                            ),
                          );
                        }),
                  child: const Text('Clone privately'),
                ),
                TextButton(
                  onPressed: () => Navigator.of(context).push(
                    MaterialPageRoute(
                      builder: (_) => RoadAlertsScreen(
                        widget.api,
                        widget.id,
                        widget.riderId,
                      ),
                    ),
                  ),
                  child: const Text('Road alerts'),
                ),
              ],

              if (route['visibility'] == 'Public')
                TextButton.icon(
                  icon: const Icon(Icons.forum_outlined),
                  label: const Text('Discussion'),
                  onPressed: () => Navigator.of(context).push(
                    MaterialPageRoute(
                      builder: (_) => DiscussionScreen(
                        widget.api,
                        widget.riderId,
                        'route',
                        widget.id,
                      ),
                    ),
                  ),
                ),
              if (route['visibility'] == 'Public')
                TextButton(
                  onPressed: () =>
                      reportContent(context, widget.api, 'route', widget.id),
                  child: const Text('Report route'),
                ),
              TextButton.icon(
                icon: Icon(favorite ? Icons.favorite : Icons.favorite_border),
                onPressed: busy
                    ? null
                    : () => change(() async {
                        await widget.api.request(
                          '$endpoint/favorite',
                          method: favorite ? 'DELETE' : 'PUT',
                        );
                      }),
                label: Text(favorite ? 'Remove favorite' : 'Favorite'),
              ),
              if (!own && route['visibility'] == 'Public')
                TextButton(
                  onPressed: busy
                      ? null
                      : () => rate(details['myRating'] as Json?),
                  child: const Text('Rate route'),
                ),
              if (own)
                TextButton(
                  onPressed: busy
                      ? null
                      : () async {
                          final saved = await Navigator.of(context).push<bool>(
                            MaterialPageRoute(
                              builder: (_) =>
                                  RoutePlanner(widget.api, existing: details),
                            ),
                          );
                          if (saved == true && mounted)
                            setState(() => data = load());
                        },
                  child: const Text('Edit route'),
                ),
            ],
          ),
          Text(
            'Upcoming rides',
            style: Theme.of(context).textTheme.titleMedium,
          ),
          for (final ride in (details['upcomingRides'] as List).cast<Json>())
            RideTile(widget.api, widget.riderId, ride),
          if ((details['upcomingRides'] as List).isEmpty)
            const Text('No upcoming rides'),
          const SizedBox(height: 12),
          TextButton(
            onPressed: () => Navigator.of(context).push(
              MaterialPageRoute(
                builder: (_) => VerifiedReviewsScreen(
                  widget.api,
                  '$endpoint/verified-reviews',
                ),
              ),
            ),
            child: const Text('Verified ride reviews'),
          ),
          Text(
            'Ratings (${route['ratingCount']})',
            style: Theme.of(context).textTheme.titleMedium,
          ),
          if (route['averageRating'] != null)
            Text('${(route['averageRating'] as num).toStringAsFixed(1)} / 5'),
          for (final review in reviews)
            ListTile(
              title: Text('${review['riderName']} · ${review['stars']} / 5'),
              subtitle: Text(review['review'] as String? ?? ''),
            ),
        ],
      );
    }, retry: () => setState(() => data = load())),
  );
}
