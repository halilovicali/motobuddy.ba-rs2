import 'package:material_ui/material_ui.dart';
import 'package:motobuddy_rider/api.dart';
import 'package:motobuddy_rider/main.dart' show AuthScreen;
import 'package:motobuddy_rider/widgets.dart';

import 'admin_form.dart';
import 'recommendation_models.dart';
import 'save_csv.dart';

void main() => runApp(const AdminApp());

class AdminApp extends StatefulWidget {
  const AdminApp({super.key});
  @override
  State<AdminApp> createState() => _AdminAppState();
}

class _AdminAppState extends State<AdminApp> {
  final api = Api();
  bool authenticated = false;
  @override
  void dispose() {
    api.close();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => MaterialApp(
    title: 'motobuddy.ba Administration',
    theme: ThemeData(
      colorScheme: ColorScheme.fromSeed(seedColor: const Color(0xff585035)),
      inputDecorationTheme: const InputDecorationTheme(
        border: OutlineInputBorder(),
      ),
    ),
    home: authenticated
        ? Console(
            api,
            () => setState(() {
              api.token = null;
              authenticated = false;
            }),
          )
        : Builder(
            builder: (context) => AuthScreen(api, (profile) {
              if (profile['role'] != 'Administrator') {
                api.token = null;
                showError(context, 'An administrator account is required.');
                return;
              }
              setState(() => authenticated = true);
            }, allowRegistration: false),
          ),
  );
}

class Console extends StatefulWidget {
  const Console(this.api, this.signOut, {super.key});
  final Api api;
  final VoidCallback signOut;
  @override
  State<Console> createState() => _ConsoleState();
}

class _ConsoleState extends State<Console> {
  static const sections = [
    'Dashboard',
    'Users',
    'Routes',
    'Rides',
    'Categories',
    'Reports',
    'Support',
    'Announcements',
    'Settings',
    'Recommendations',
  ];
  int selected = 0;
  int revision = 0;
  Json filters = {};
  Api get api => widget.api;

  String endpoint(String path) => Uri(
    path: path,
    queryParameters: filters.isEmpty
        ? null
        : filters.map((key, value) => MapEntry(key, value.toString())),
  ).toString();

  void select(int index, [Json selectedFilters = const {}]) => setState(() {
    selected = index;
    filters = Map.of(selectedFilters);
    revision++;
  });

  void reload() => setState(() => revision++);

  Future<void> edit(
    String title,
    List<Field> fields,
    String path, {
    String method = 'PUT',
    Json initial = const {},
  }) async {
    final body = await adminForm(context, title, fields, initial: initial);
    if (body == null || !mounted) return;
    await perform(context, () async {
      await api.request(path, method: method, body: body);
      if (mounted) reload();
    });
  }

  Future<void> editFilters() async {
    final fields = <Field>[
      if (selected != 0) const Field('search', 'Search'),
      if ([1, 2, 3, 5, 6].contains(selected))
        Field(
          'status',
          'Status',
          options: switch (selected) {
            1 => ['Active', 'Suspended', 'Deactivated'],
            2 => ['Public', 'Hidden', 'Removed'],
            3 => [
              'Upcoming',
              'Started',
              'Cancelled',
              'Completed',
              'Hidden',
              'Removed',
            ],
            5 => ['Open', 'Closed', 'Merged'],
            _ => ['Open', 'InProgress', 'Resolved', 'Unresolved'],
          },
        ),
      if (selected == 2 || selected == 3) ...[
        const Field('authorId', 'Author ID', number: true),
        const Field('categoryId', 'Category ID', number: true),
        const Field('region', 'Exact region'),
        const Field('categoryName', 'Category (for example Style: Touring)'),
        const Field('minReports', 'Minimum report count', number: true),
      ],
      const Field('from', 'From (local date and time)', date: true),
      const Field('to', 'Through (local date and time)', date: true),
    ];
    final result = await adminForm(
      context,
      'Filters',
      fields,
      initial: filters,
    );
    if (result != null && mounted) select(selected, result);
  }

  void detail(String title, String path, Widget Function(Json) content) {
    Navigator.of(context).push(
      MaterialPageRoute(
        builder: (_) => _DetailPage(
          title: title,
          load: () => api.object(path),
          content: content,
        ),
      ),
    );
  }

  void history(String kind, int id) {
    Navigator.of(context).push(
      MaterialPageRoute(
        builder: (_) => Scaffold(
          appBar: AppBar(title: Text('History for $kind #$id')),
          body: Entries(
            load: () => api.page('admin/history/$kind/$id'),
            empty: 'No recorded actions',
            tile: (context, row, _) => ListTile(
              title: Text(
                '${row['action']} · Admin #${row['administratorId']}',
              ),
              subtitle: Text(
                "${row['reason']}\n${localDate(context, row['createdAt'] as String)}",
              ),
            ),
          ),
        ),
      ),
    );
  }

  Widget list(
    String path,
    String empty,
    Widget Function(Json) tile, {
    bool paged = true,
  }) => Entries(
    key: ValueKey(revision),
    empty: empty,
    load: paged
        ? () => api.page(endpoint(path))
        : () async => (await api.request(path) as List).cast<Json>(),
    tile: (_, row, __) => tile(row),
  );

  Widget row(
    String title,
    String subtitle,
    Map<String, VoidCallback> actions,
  ) => Card(
    child: ListTile(
      title: Text(title),
      subtitle: Text(subtitle),
      trailing: PopupMenuButton<String>(
        tooltip: 'Actions',
        onSelected: (item) => actions[item]!(),
        itemBuilder: (_) => [
          for (final key in actions.keys)
            PopupMenuItem(value: key, child: Text(key)),
        ],
      ),
    ),
  );

  Widget riders() => list('admin/riders', 'No matching accounts', (rider) {
    final id = rider['id'] as int;
    return row(
      "${rider['displayName']} (#$id)",
      "${rider['email']} · ${rider['role']} · ${rider['status']}",
      {
        'View profile': () => showDialog<void>(
          context: context,
          builder: (context) => AlertDialog(
            title: Text(rider['displayName'] as String),
            scrollable: true,
            content: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(rider['email'] as String),
                Text("Motorcycle: ${rider['motorcycleType'] ?? 'Unspecified'}"),
                Text("Interests: ${rider['interests'] ?? 'Unspecified'}"),
                Text(
                  "Joined ${localDate(context, rider['createdAt'] as String)}",
                ),
                if (rider['suspendedUntil'] case final String until)
                  Text('Suspended until ${localDate(context, until)}'),
              ],
            ),
            actions: [
              TextButton(
                onPressed: () => Navigator.pop(context),
                child: const Text('Close'),
              ),
            ],
          ),
        ),
        'History': () => history('rider', id),
        'Change status': () => edit('Account #$id', const [
          Field(
            'action',
            'Action',
            options: ['Suspend', 'Deactivate', 'Restore'],
            required: true,
          ),
          Field(
            'reason',
            'Reason',
            required: true,
            options: [
              'Conduct',
              'Abuse',
              'Account request',
              'Administrative review',
              'Other',
            ],
          ),
          Field('note', 'Administrative note', required: true, long: true),
          Field('until', 'Suspended until (local time)', date: true),
        ], 'admin/riders/$id'),
      },
    );
  });

  Widget content(String kind) =>
      list('admin/content/$kind', 'No matching content', (item) {
        final id = item['id'] as int;
        return row(
          "${item['name']} (#$id)",
          "${item['author']} · ${item['status']} · ${item['reports']} reports",
          {
            'History': () => history(kind, id),
            if (item['status'] != 'Removed')
              'Moderate': () => edit('Moderate $kind #$id', [
                Field(
                  'action',
                  'Action',
                  options: [
                    'Hide',
                    'Restore',
                    'Remove',
                    if (kind == 'ride') 'Cancel',
                  ],
                  required: true,
                ),
                Field('reason', 'Reason', required: true, long: true),
              ], 'admin/content/$kind/$id'),
          },
        );
      });

  Future<void> category([Json? existing]) => edit(
    existing == null ? 'Create category' : 'Edit category',
    const [
      Field(
        'kind',
        'Type',
        options: ['RidingStyle', 'Surface', 'Difficulty'],
        required: true,
      ),
      Field('name', 'Name', required: true),
      Field('isActive', 'Active', flag: true),
    ],
    existing == null ? 'categories' : "categories/${existing['id']}",
    method: existing == null ? 'POST' : 'PUT',
    initial: existing ?? {'isActive': true},
  );

  Widget reports() => list('admin/reports', 'No matching reports', (report) {
    final id = report['id'] as int;
    final target = report['target'] as String;
    final options = [
      'Close',
      'Merge',
      if (target == 'rider')
        'Suspend'
      else ...[
        'Hide',
        'Restore',
        if (target == 'route' || target == 'ride') 'Remove',
      ],
    ];
    return row(
      "Report #$id · $target #${report['targetId']}",
      "${report['status']} · Rider #${report['reporterId']} · ${report['reason']}"
          "${report['mergedIntoId'] == null ? '' : ' · Merged into #${report['mergedIntoId']}'}"
          "${report['description'] == null ? '' : '\n${report['description']}'}",
      {
        'Review content': () =>
            detail('Report #$id', 'admin/reports/$id', (data) {
              final content = data['content'] as Json?;
              return Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  if (content == null)
                    const Text('The reported content is unavailable.')
                  else ...[
                    Text(content['title'] as String),
                    Text(content['text'] as String? ?? ''),
                  ],
                  Text(report['reason'] as String),
                  if (report['description'] != null)
                    Text(report['description'] as String),
                ],
              );
            }),
        'History': () => history('report', id),
        if (report['status'] == 'Open')
          'Record decision': () => edit('Report #$id', [
            Field('action', 'Action', options: options, required: true),
            const Field(
              'reason',
              'Decision and notes',
              required: true,
              long: true,
            ),
            const Field(
              'mergeIntoId',
              'Merge into open report ID',
              number: true,
            ),
            const Field('until', 'Suspend until (local time)', date: true),
          ], 'admin/reports/$id'),
      },
    );
  });

  Widget support() => list('admin/support', 'No matching tickets', (ticket) {
    final id = ticket['id'] as int;
    return row(
      "Ticket #$id · ${ticket['title']}",
      "${ticket['priority']} · ${ticket['status']} · ${ticket['category']}",
      {
        'View ticket': () => detail(
          'Ticket #$id',
          'admin/support/$id',
          (data) => Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(data['ticket']['description'] as String),
              Text(
                "Assigned administrator: ${data['ticket']['administratorId'] ?? 'None'}",
              ),
              for (final reply in (data['replies'] as List).cast<Json>())
                ListTile(
                  title: Text(reply['text'] as String),
                  subtitle: Text(
                    reply['internal'] == true
                        ? 'Internal note'
                        : 'Rider-visible reply',
                  ),
                ),
            ],
          ),
        ),
        'Assign, reply, or resolve': () => edit(
          'Update ticket #$id',
          const [
            Field(
              'status',
              'Status',
              options: ['Open', 'InProgress', 'Resolved'],
              required: true,
            ),
            Field(
              'priority',
              'Priority',
              options: ['Low', 'Normal', 'High', 'Urgent'],
              required: true,
            ),
            Field('assignToMe', 'Assign to me', flag: true),
            Field('reply', 'Reply to rider', long: true),
            Field('internalNote', 'Internal note', long: true),
            Field('resolution', 'Resolution explanation', long: true),
          ],
          'admin/support/$id',
          initial: ticket,
        ),
      },
    );
  });

  Future<void> announcement() async {
    final body = await adminForm(
      context,
      'Schedule announcement',
      const [
        Field('title', 'Title', required: true),
        Field('body', 'Message', required: true, long: true),
        Field(
          'audience',
          'Audience',
          options: ['All', 'Riders', 'Administrators'],
          required: true,
        ),
        Field(
          'startsAt',
          'Publish at (local time)',
          date: true,
          required: true,
        ),
        Field('expiresAt', 'Expires at (local time)', date: true),
      ],
      initial: {
        'audience': 'All',
        'startsAt': DateTime.now().toIso8601String(),
      },
    );
    if (body == null || !mounted) return;
    await perform(context, () async {
      final preview = await api.object(
        'admin/announcements/preview',
        method: 'POST',
        body: body,
      );
      if (!mounted) return;
      final confirm = await showDialog<bool>(
        context: context,
        builder: (context) => AlertDialog(
          title: Text(preview['title'] as String),
          content: Text(
            "${preview['body']}\n\nAudience: ${preview['audience']}\nStarts: "
            "${localDate(context, preview['startsAt'] as String)}",
          ),
          actions: [
            TextButton(
              onPressed: () => Navigator.pop(context, false),
              child: const Text('Cancel'),
            ),
            FilledButton(
              onPressed: () => Navigator.pop(context, true),
              child: const Text('Publish'),
            ),
          ],
        ),
      );
      if (confirm != true || !mounted) return;
      await api.request('admin/announcements', method: 'POST', body: body);
      if (mounted) reload();
    });
  }

  Future<void> setting([Json? existing]) async {
    final form = await adminForm(context, 'Platform setting', [
      if (existing == null) const Field('key', 'Setting key', required: true),
      const Field('value', 'Value', required: true, long: true),
    ], initial: existing ?? const {});
    if (form == null || !mounted) return;
    final key = Uri.encodeComponent((existing ?? form)['key'] as String);
    await perform(context, () async {
      await api.request(
        'admin/settings/$key',
        method: 'PUT',
        body: {'value': form['value']},
      );
      if (mounted) reload();
    });
  }

  Widget dashboard() => _DetailPage(
    key: ValueKey(revision),
    load: () => api.object(endpoint('admin/analytics')),
    content: (data) => Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        for (final (key, label) in [
          ('metrics', 'Overview'),
          ('regions', 'Route regions'),
          ('categories', 'Routes and rides by category'),
          ('userGrowth', 'User growth by month'),
        ]) ...[
          Text(label, style: Theme.of(context).textTheme.titleLarge),
          for (final metric in (data[key] as List).cast<Json>())
            ListTile(
              title: Text(metric['name'] as String),
              trailing: Text('${metric['value']}'),
              onTap: () {
                final destination = sections.indexOf(
                  metric['drilldown'] as String,
                );
                final next = <String, dynamic>{
                  for (final key in ['from', 'to'])
                    if (filters.containsKey(key)) key: filters[key],
                };
                final status = switch (metric['name']) {
                  'Active accounts' => 'Active',
                  'Suspended accounts' => 'Suspended',
                  'Public routes' => 'Public',
                  'Upcoming rides' => 'Upcoming',
                  'Open reports' => 'Open',
                  'Unresolved tickets' => 'Unresolved',
                  _ => null,
                };
                if (status != null) next['status'] = status;
                if (metric['filterKey'] case final String filterKey) {
                  next[filterKey] = metric['filterValue'];
                }
                if (key == 'userGrowth') {
                  final parts = (metric['name'] as String).split('-');
                  final year = int.parse(parts[0]);
                  final month = int.parse(parts[1]);
                  final start = DateTime.utc(year, month);
                  final end = DateTime.utc(
                    year,
                    month + 1,
                  ).subtract(const Duration(microseconds: 1));
                  final previousStart = DateTime.tryParse(
                    next['from'] as String? ?? '',
                  );
                  final previousEnd = DateTime.tryParse(
                    next['to'] as String? ?? '',
                  );
                  if (previousStart == null || previousStart.isBefore(start)) {
                    next['from'] = start.toIso8601String();
                  }
                  if (previousEnd == null || previousEnd.isAfter(end)) {
                    next['to'] = end.toIso8601String();
                  }
                }
                if (destination >= 0) select(destination, next);
              },
            ),
        ],
      ],
    ),
  );

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: Text(sections[selected]),
      actions: [
        if ([0, 1, 2, 3, 5, 6].contains(selected)) ...[
          IconButton(
            icon: const Icon(Icons.filter_list),
            tooltip: 'Filters',
            onPressed: editFilters,
          ),
          if (filters.isNotEmpty)
            TextButton(
              onPressed: () => select(selected),
              child: const Text('Clear filters'),
            ),
        ],
        if (selected == 0)
          TextButton.icon(
            icon: const Icon(Icons.download),
            label: const Text('Export CSV'),
            onPressed: () => perform(
              context,
              () async => saveCsv(
                await api.request(endpoint('admin/analytics/export')) as String,
              ),
            ),
          ),
        if (selected == 4)
          TextButton(
            onPressed: () => category(),
            child: const Text('Add category'),
          ),
        if (selected == 7)
          TextButton(
            onPressed: announcement,
            child: const Text('New announcement'),
          ),
        if (selected == 8)
          TextButton(
            onPressed: () => setting(),
            child: const Text('Add setting'),
          ),
        IconButton(
          icon: const Icon(Icons.logout),
          tooltip: 'Sign out',
          onPressed: widget.signOut,
        ),
      ],
    ),
    body: Row(
      children: [
        NavigationRail(
          scrollable: true,
          selectedIndex: selected,
          onDestinationSelected: (index) => select(index),
          extended: MediaQuery.sizeOf(context).width > 850,
          destinations: [
            for (final (index, icon) in [
              Icons.dashboard,
              Icons.people,
              Icons.route,
              Icons.groups,
              Icons.category,
              Icons.flag,
              Icons.support_agent,
              Icons.campaign,
              Icons.settings,
              Icons.model_training,
            ].indexed)
              NavigationRailDestination(
                icon: Icon(icon),
                label: Text(sections[index]),
              ),
          ],
        ),
        const VerticalDivider(width: 1),
        Expanded(
          child: switch (selected) {
            0 => dashboard(),
            1 => riders(),
            2 => content('route'),
            3 => content('ride'),
            4 => list(
              'categories/admin',
              'No categories',
              (item) => row(
                item['name'] as String,
                "${item['kind']} · #${item['id']} · ${item['isActive'] == true ? 'Active' : 'Inactive'}",
                {'Edit': () => category(item)},
              ),
              paged: false,
            ),
            5 => reports(),
            6 => support(),
            7 => list(
              'admin/announcements',
              'No announcements',
              (item) => Card(
                child: ListTile(
                  title: Text(item['title'] as String),
                  subtitle: Text(
                    "${item['body']}\n${item['audience']} · Starts "
                    "${localDate(context, item['startsAt'] as String)}"
                    "${item['expiresAt'] == null ? '' : ' · Expires ${localDate(context, item['expiresAt'] as String)}'}",
                  ),
                ),
              ),
              paged: false,
            ),
            8 => list(
              'admin/settings',
              'No platform settings',
              (item) => row(item['key'] as String, item['value'] as String, {
                'Edit': () => setting(item),
              }),
              paged: false,
            ),
            _ => RecommendationModels(api),
          },
        ),
      ],
    ),
  );
}

class _DetailPage extends StatefulWidget {
  const _DetailPage({
    super.key,
    this.title,
    required this.load,
    required this.content,
  });
  final String? title;
  final Future<Json> Function() load;
  final Widget Function(Json) content;
  @override
  State<_DetailPage> createState() => _DetailPageState();
}

class _DetailPageState extends State<_DetailPage> {
  late Future<Json> data = widget.load();

  @override
  Widget build(BuildContext context) {
    final body = LoadView(
      data,
      (value) => ListView(
        padding: const EdgeInsets.all(20),
        children: [widget.content(value)],
      ),
      retry: () => setState(() => data = widget.load()),
    );
    return widget.title == null
        ? body
        : Scaffold(
            appBar: AppBar(title: Text(widget.title!)),
            body: body,
          );
  }
}
