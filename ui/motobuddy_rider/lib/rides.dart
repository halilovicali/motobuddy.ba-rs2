import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'help.dart';
import 'discussion.dart';
import 'messages.dart';
import 'route_map.dart';
import 'rider_tools_ui.dart';
import 'routes.dart' show RoutePlanner;
import 'widgets.dart';

class RidesView extends StatefulWidget {
  const RidesView(this.api, this.riderId, {super.key});
  final Api api;
  final int riderId;

  @override
  State<RidesView> createState() => _RidesViewState();
}

class _RidesViewState extends State<RidesView> {
  int revision = 0;
  Map<String, String> filters = {};

  Future<void> editFilters() async {
    final all = await widget.api.page('categories');
    if (!mounted) return;
    final result = await showDialog<Map<String, String>>(
      context: context,
      builder: (_) => _RideFilters(filters, all),
    );
    if (result != null && mounted)
      setState(() {
        filters = result;
        revision++;
      });
  }

  @override
  Widget build(BuildContext context) => Column(
    children: [
      Padding(
        padding: const EdgeInsets.all(12),
        child: Wrap(
          spacing: 8,
          runSpacing: 8,
          children: [
            OutlinedButton(
              onPressed: () => perform(context, editFilters),
              child: Text(
                filters.isEmpty ? 'Filters' : 'Filters (${filters.length})',
              ),
            ),
            OutlinedButton(
              onPressed: () => saveSearch(context, widget.api, 'ride', filters),
              child: const Text('Save search'),
            ),
            FilledButton.icon(
              icon: const Icon(Icons.add),
              label: const Text('Schedule ride'),
              onPressed: () async {
                final saved = await Navigator.of(context).push<bool>(
                  MaterialPageRoute(builder: (_) => RideEditor(widget.api)),
                );
                if (saved == true && mounted) setState(() => revision++);
              },
            ),
          ],
        ),
      ),
      Expanded(
        child: RideEntries(
          widget.api,
          widget.riderId,
          Uri(path: 'rides', queryParameters: filters).toString(),
          key: ValueKey(revision),
        ),
      ),
    ],
  );
}

class RideEntries extends StatelessWidget {
  const RideEntries(this.api, this.riderId, this.path, {super.key});
  final Api api;
  final int riderId;
  final String path;

  @override
  Widget build(BuildContext context) => Entries(
    load: () => api.page(path),
    empty: 'No rides found',
    tile: (context, ride, refresh) =>
        RideTile(api, riderId, ride, refresh: refresh),
  );
}

class RideTile extends StatelessWidget {
  const RideTile(this.api, this.riderId, this.ride, {super.key, this.refresh});
  final Api api;
  final int riderId;
  final Json ride;
  final VoidCallback? refresh;

  @override
  Widget build(BuildContext context) => Card(
    child: ListTile(
      title: Text(ride['title'] as String),
      subtitle: Text(
        '${localDate(context, ride['startsAt'] as String)} · ${ride['meetingPlace']}',
      ),
      trailing: const Icon(Icons.chevron_right),
      onTap: () async {
        await Navigator.of(context).push(
          MaterialPageRoute(
            builder: (_) => RideDetailsScreen(api, riderId, ride['id'] as int),
          ),
        );
        if (context.mounted) refresh?.call();
      },
    ),
  );
}

class RideDetailsScreen extends StatefulWidget {
  const RideDetailsScreen(this.api, this.riderId, this.id, {super.key});
  final Api api;
  final int riderId;
  final int id;

  @override
  State<RideDetailsScreen> createState() => _RideDetailsScreenState();
}

class _RideDetailsScreenState extends State<RideDetailsScreen> {
  String get endpoint => 'rides/${widget.id}';
  late Future<Json> data = widget.api.object(endpoint);
  Future<Json>? path;
  bool busy = false;

  void refresh() => setState(() {
    data = widget.api.object(endpoint);
    path = null;
  });

  Future<void> change(String suffix, String method, {Json? body}) async {
    setState(() => busy = true);
    await perform(context, () async {
      await widget.api.request('$endpoint/$suffix', method: method, body: body);
      if (mounted) refresh();
    });
    if (mounted) setState(() => busy = false);
  }

  Future<void> cancel() async {
    final confirm = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Cancel this ride?'),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Keep ride'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Cancel ride'),
          ),
        ],
      ),
    );
    if (confirm == true && mounted) await change('cancel', 'POST');
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Ride details')),
    body: LoadView(data, (details) {
      final ride = details['ride'] as Json;
      final own = ride['organizerId'] == widget.riderId;
      final canChange =
          ride['status'] == 'Scheduled' &&
          DateTime.parse(ride['startsAt'] as String).isAfter(DateTime.now());
      final participation = details['myParticipation'];
      final registered =
          participation == 'Pending' || participation == 'Accepted';
      return ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Text(
            ride['title'] as String,
            style: Theme.of(context).textTheme.headlineSmall,
          ),
          Text('Organized by ${ride['organizerName']}'),
          Text(localDate(context, ride['startsAt'] as String)),
          Text(ride['meetingPlace'] as String),
          Text(
            '${ride['pace']} pace · ${ride['acceptedCount']} / ${ride['capacity']} booked',
          ),
          Text(
            '${ride['status']}${participation == null ? '' : ' · Your registration: $participation'}',
          ),
          const SizedBox(height: 12),
          if (canChange && !own && participation != 'Removed')
            FilledButton(
              onPressed: busy
                  ? null
                  : () =>
                        change('registration', registered ? 'DELETE' : 'POST'),
              child: Text(
                registered
                    ? 'Withdraw'
                    : ride['approval'] == 'Manual'
                    ? 'Request a spot'
                    : 'Join ride',
              ),
            ),
          if (own)
            Wrap(
              spacing: 12,
              children: [
                if (canChange) ...[
                  OutlinedButton(
                    onPressed: busy
                        ? null
                        : () async {
                            final saved = await Navigator.of(context)
                                .push<bool>(
                                  MaterialPageRoute(
                                    builder: (_) =>
                                        RideEditor(widget.api, existing: ride),
                                  ),
                                );
                            if (saved == true && mounted) refresh();
                          },
                    child: const Text('Edit ride'),
                  ),
                  TextButton(
                    onPressed: busy ? null : cancel,
                    child: const Text('Cancel ride'),
                  ),
                ],
                TextButton(
                  onPressed: busy
                      ? null
                      : () async {
                          await Navigator.of(context).push(
                            MaterialPageRoute(
                              builder: (_) => ParticipantsScreen(
                                widget.api,
                                widget.id,
                                canChange,
                              ),
                            ),
                          );
                          if (mounted) refresh();
                        },
                  child: const Text('Participants'),
                ),
              ],
            ),
          Wrap(
            spacing: 12,
            children: [
              TextButton.icon(
                icon: const Icon(Icons.forum_outlined),
                label: const Text('Discussion'),
                onPressed: () => Navigator.of(context).push(
                  MaterialPageRoute(
                    builder: (_) => DiscussionScreen(
                      widget.api,
                      widget.riderId,
                      'ride',
                      widget.id,
                    ),
                  ),
                ),
              ),
              TextButton(
                onPressed: () =>
                    reportContent(context, widget.api, 'ride', widget.id),
                child: const Text('Report ride'),
              ),
              if (own || participation == 'Accepted')
                FilledButton.tonalIcon(
                  icon: const Icon(Icons.chat_bubble_outline),
                  label: const Text('Ride chat'),
                  onPressed: () => Navigator.of(context).push(
                    MaterialPageRoute(
                      builder: (_) => ConversationScreen(
                        widget.api,
                        widget.riderId,
                        'ride',
                        widget.id,
                        ride['title'] as String,
                      ),
                    ),
                  ),
                ),
            ],
          ),
          if (canChange &&
              (ride['routeId'] != null || participation == 'Accepted'))
            RideWeather(widget.api, widget.id),
          if (own && !canChange && ride['status'] != 'Cancelled')
            OutlinedButton(
              onPressed: () async {
                final saved = await Navigator.of(context).push<bool>(
                  MaterialPageRoute(
                    builder: (_) => AttendanceScreen(
                      widget.api,
                      widget.id,
                      completed: ride['status'] == 'Completed',
                    ),
                  ),
                );
                if (saved == true && mounted) refresh();
              },
              child: Text(
                ride['status'] == 'Completed'
                    ? 'View attendance'
                    : 'Complete ride and confirm attendance',
              ),
            ),
          if (ride['status'] == 'Completed') ...[
            if (details['attended'] == true && details['hasReviewed'] != true)
              FilledButton(
                onPressed: busy
                    ? null
                    : () async {
                        final review = await showDialog<Json>(
                          context: context,
                          builder: (_) => const RatingDialog(null),
                        );
                        if (review != null && mounted)
                          await change(
                            'verified-reviews',
                            'POST',
                            body: review,
                          );
                      },
                child: const Text('Leave a verified route review'),
              ),
            TextButton(
              onPressed: () => Navigator.of(context).push(
                MaterialPageRoute(
                  builder: (_) => VerifiedReviewsScreen(
                    widget.api,
                    '$endpoint/verified-reviews',
                  ),
                ),
              ),
              child: const Text('Verified route reviews'),
            ),
          ],
          if (ride['routeId'] != null || participation == 'Accepted') ...[
            if (path == null)
              OutlinedButton(
                onPressed: () =>
                    setState(() => path = widget.api.object('$endpoint/path')),
                child: const Text('Show route map'),
              )
            else
              LoadView(
                path!,
                (value) => RouteMap(
                  geometry: coordinates(value['geometry']),
                  waypoints: coordinates(value['waypoints']),
                ),
                retry: () =>
                    setState(() => path = widget.api.object('$endpoint/path')),
              ),
          ],
        ],
      );
    }, retry: refresh),
  );
}

class ParticipantsScreen extends StatefulWidget {
  const ParticipantsScreen(this.api, this.rideId, this.canChange, {super.key});
  final Api api;
  final int rideId;
  final bool canChange;

  @override
  State<ParticipantsScreen> createState() => _ParticipantsScreenState();
}

class _ParticipantsScreenState extends State<ParticipantsScreen> {
  String get path => 'rides/${widget.rideId}/participants';
  bool busy = false;

  Future<void> change(Json entry, VoidCallback refresh, bool? accept) async {
    final reason = accept == false
        ? await showDialog<String>(
            context: context,
            builder: (_) => const _DeclineRegistrationDialog(),
          )
        : null;
    if (!mounted || (accept == false && reason == null)) return;
    setState(() => busy = true);
    await perform(context, () async {
      await widget.api.request(
        '$path/${entry['riderId']}',
        method: accept == null ? 'DELETE' : 'PUT',
        body: accept == null ? null : {'accept': accept, 'reason': reason},
      );
      if (mounted) refresh();
    });
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Participants')),
    body: Entries(
      load: () => widget.api.page(path),
      empty: 'No registrations yet',
      tile: (context, entry, refresh) => ListTile(
        title: Text(entry['riderName'] as String),
        subtitle: Text(
          [
            entry['status'],
            if (entry['decisionReason'] != null) entry['decisionReason'],
          ].join(' · '),
        ),
        onTap: () => Navigator.of(context).push(
          MaterialPageRoute(
            builder: (_) => Scaffold(
              appBar: AppBar(
                title: Text("${entry['riderName']}'s registration"),
              ),
              body: Entries(
                load: () =>
                    widget.api.page('$path/${entry['riderId']}/history'),
                empty: 'No recorded changes',
                tile: (context, event, _) => ListTile(
                  title: Text("${event['status']} · ${event['actor']}"),
                  subtitle: Text(
                    [
                      localDate(context, event['createdAt'] as String),
                      if (event['reason'] != null) event['reason'],
                    ].join(' · '),
                  ),
                ),
              ),
            ),
          ),
        ),
        trailing:
            !widget.canChange ||
                !['Pending', 'Accepted'].contains(entry['status'])
            ? null
            : PopupMenuButton<String>(
                enabled: !busy,
                onSelected: (choice) => change(
                  entry,
                  refresh,
                  choice == 'Remove' ? null : choice == 'Approve',
                ),
                itemBuilder: (_) => [
                  for (final choice
                      in entry['status'] == 'Pending'
                          ? ['Approve', 'Decline']
                          : ['Remove'])
                    PopupMenuItem(value: choice, child: Text(choice)),
                ],
              ),
      ),
    ),
  );
}

class _DeclineRegistrationDialog extends StatefulWidget {
  const _DeclineRegistrationDialog();

  @override
  State<_DeclineRegistrationDialog> createState() =>
      _DeclineRegistrationDialogState();
}

class _DeclineRegistrationDialogState
    extends State<_DeclineRegistrationDialog> {
  final form = GlobalKey<FormState>();
  final reason = TextEditingController();

  @override
  void dispose() {
    reason.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: const Text('Decline registration'),
    content: Form(
      key: form,
      child: FormFieldText(reason, 'Reason for the rider', limit: 500),
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: const Text('Back'),
      ),
      FilledButton(
        onPressed: () {
          if (form.currentState!.validate())
            Navigator.pop(context, reason.text.trim());
        },
        child: const Text('Decline'),
      ),
    ],
  );
}

class RideEditor extends StatefulWidget {
  const RideEditor(this.api, {super.key, this.existing});
  final Api api;
  final Json? existing;

  @override
  State<RideEditor> createState() => _RideEditorState();
}

class _RideEditorState extends State<RideEditor> {
  final form = GlobalKey<FormState>();
  late final title = TextEditingController(
    text: widget.existing?['title'] as String?,
  );
  late final place = TextEditingController(
    text: widget.existing?['meetingPlace'] as String?,
  );
  late final capacity = TextEditingController(
    text: '${widget.existing?['capacity'] ?? 5}',
  );
  late String pace = widget.existing?['pace'] as String? ?? 'Relaxed';
  late String approval = widget.existing?['approval'] as String? ?? 'Open';
  late int? routeId = widget.existing?['routeId'] as int?;
  late DateTime? starts = widget.existing == null
      ? null
      : DateTime.parse(widget.existing!['startsAt'] as String).toLocal();
  late Future<Map<int, Json>> routes = loadRoutes();
  bool busy = false;

  Future<Map<int, Json>> loadRoutes() async {
    final pages = await Future.wait([
      widget.api.page('routes/mine'),
      widget.api.page('routes'),
    ]);
    return {
      for (final page in pages)
        for (final route in page) route['id'] as int: route,
    };
  }

  @override
  void dispose() {
    for (final field in [title, place, capacity]) {
      field.dispose();
    }
    super.dispose();
  }

  Future<void> chooseTime() async {
    final now = DateTime.now();
    final day = await showDatePicker(
      context: context,
      initialDate: starts ?? now,
      firstDate: now,
      lastDate: DateTime(now.year + 10),
    );
    if (day == null || !mounted) return;
    final time = await showTimePicker(
      context: context,
      initialTime: TimeOfDay.fromDateTime(
        starts ?? now.add(const Duration(hours: 1)),
      ),
    );
    if (time != null && mounted)
      setState(
        () => starts = DateTime(
          day.year,
          day.month,
          day.day,
          time.hour,
          time.minute,
        ),
      );
  }

  Future<void> save() async {
    if (!form.currentState!.validate()) return;
    final count = int.parse(capacity.text.trim());
    setState(() => busy = true);
    await perform(context, () async {
      final id = widget.existing?['id'];
      await widget.api.request(
        id == null ? 'rides' : 'rides/$id',
        method: id == null ? 'POST' : 'PUT',
        body: {
          'routeId': routeId,
          'title': title.text.trim(),
          'meetingPlace': place.text.trim(),
          'startsAt': starts!.toUtc().toIso8601String(),
          'pace': pace,
          'approval': approval,
          'capacity': count,
        },
      );
      if (mounted) Navigator.pop(context, true);
    });
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: Text(widget.existing == null ? 'Schedule ride' : 'Edit ride'),
    ),
    body: LoadView(
      routes,
      (items) => items.isEmpty
          ? Center(
              child: Padding(
                padding: const EdgeInsets.all(24),
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    const Text(
                      'A route is required before you can schedule a ride.',
                    ),
                    const SizedBox(height: 12),
                    OutlinedButton(
                      onPressed: () async {
                        final saved = await Navigator.of(context).push<bool>(
                          MaterialPageRoute(
                            builder: (_) => RoutePlanner(widget.api),
                          ),
                        );
                        if (saved == true && mounted)
                          setState(() => routes = loadRoutes());
                      },
                      child: const Text('Plan a route'),
                    ),
                  ],
                ),
              ),
            )
          : Form(
              key: form,
              child: ListView(
                padding: const EdgeInsets.all(16),
                children: [
                  DropdownButtonFormField<int>(
                    initialValue: items.containsKey(routeId) ? routeId : null,
                    isExpanded: true,
                    decoration: const InputDecoration(labelText: 'Route'),
                    items: [
                      for (final route in items.entries)
                        DropdownMenuItem(
                          value: route.key,
                          child: Text(
                            '${route.value['name']} · ${route.value['region']}',
                            overflow: TextOverflow.ellipsis,
                          ),
                        ),
                    ],
                    onChanged: busy
                        ? null
                        : (value) => setState(() => routeId = value),
                    validator: (value) =>
                        value == null ? 'Choose a route first' : null,
                  ),
                  const SizedBox(height: 16),
                  FormFieldText(title, 'Ride title', limit: 100),
                  FormFieldText(place, 'Meeting place', limit: 200),
                  FormFieldText(
                    capacity,
                    'Participant capacity',
                    numeric: true,
                    validator: (value) {
                      final count = int.tryParse(value?.trim() ?? '');
                      return count == null || count < 1 || count > 100
                          ? 'Enter a whole number between 1 and 100.'
                          : null;
                    },
                  ),
                  FormField<DateTime>(
                    initialValue: starts,
                    validator: (value) =>
                        value == null || !value.isAfter(DateTime.now())
                        ? 'Choose a start time in the future.'
                        : null,
                    builder: (state) => InputDecorator(
                      decoration: InputDecoration(
                        labelText: 'Departure',
                        errorText: state.errorText,
                      ),
                      child: TextButton.icon(
                        onPressed: busy
                            ? null
                            : () async {
                                await chooseTime();
                                if (state.mounted) state.didChange(starts);
                              },
                        icon: const Icon(Icons.calendar_today),
                        label: Text(
                          starts == null
                              ? 'Choose date and time'
                              : localDate(context, starts!.toIso8601String()),
                        ),
                      ),
                    ),
                  ),
                  const SizedBox(height: 12),
                  DropdownButtonFormField<String>(
                    initialValue: pace,
                    decoration: const InputDecoration(labelText: 'Pace'),
                    items: [
                      for (final value in ['Relaxed', 'Moderate', 'Brisk'])
                        DropdownMenuItem(value: value, child: Text(value)),
                    ],
                    onChanged: busy
                        ? null
                        : (value) => setState(() => pace = value!),
                  ),
                  const SizedBox(height: 12),
                  DropdownButtonFormField<String>(
                    initialValue: approval,
                    decoration: const InputDecoration(
                      labelText: 'Registration',
                    ),
                    items: const [
                      DropdownMenuItem(
                        value: 'Open',
                        child: Text('Open registration'),
                      ),
                      DropdownMenuItem(
                        value: 'Manual',
                        child: Text('Organizer approval'),
                      ),
                    ],
                    onChanged: busy
                        ? null
                        : (value) => setState(() => approval = value!),
                  ),
                  const SizedBox(height: 16),
                  FilledButton(
                    onPressed: busy ? null : save,
                    child: Text(busy ? 'Saving…' : 'Save ride'),
                  ),
                ],
              ),
            ),
      retry: () => setState(() => routes = loadRoutes()),
    ),
  );
}

class _RideFilters extends StatefulWidget {
  const _RideFilters(this.filters, this.categories);
  final List<Json> categories;
  final Map<String, String> filters;
  @override
  State<_RideFilters> createState() => _RideFiltersState();
}

class _RideFiltersState extends State<_RideFilters> {
  late final name = TextEditingController(text: widget.filters['name']);
  late String? region = widget.filters['region'];
  late var pace = widget.filters['pace'] ?? '';
  late bool space = widget.filters['hasSpace'] == 'true';

  @override
  void dispose() {
    name.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: const Text('Filter rides'),
    scrollable: true,
    content: Column(
      mainAxisSize: MainAxisSize.min,
      children: [
        FormFieldText(name, 'Ride title', required: false, limit: 100),
        RegionPicker(widget.categories, region, (value) => region = value),
        DropdownButtonFormField<String>(
          initialValue: pace,
          decoration: const InputDecoration(labelText: 'Pace'),
          items: [
            for (final value in ['', 'Relaxed', 'Moderate', 'Brisk'])
              DropdownMenuItem(
                value: value,
                child: Text(value.isEmpty ? 'Any' : value),
              ),
          ],
          onChanged: (value) => pace = value!,
        ),
        SwitchListTile(
          title: const Text('Has open spaces'),
          value: space,
          onChanged: (value) => setState(() => space = value),
        ),
      ],
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context, <String, String>{}),
        child: const Text('Clear'),
      ),
      FilledButton(
        onPressed: () => Navigator.pop(context, <String, String>{
          if (name.text.trim().isNotEmpty) 'name': name.text.trim(),
          if (region != null) 'region': region!,
          if (pace.isNotEmpty) 'pace': pace,
          if (space) 'hasSpace': 'true',
        }),
        child: const Text('Apply'),
      ),
    ],
  );
}
