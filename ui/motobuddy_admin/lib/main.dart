import 'dart:convert';
import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';
import 'package:motobuddy_rider/api.dart';
import 'package:motobuddy_rider/main.dart' show AuthScreen;
import 'package:motobuddy_rider/photos.dart';
import 'package:motobuddy_rider/widgets.dart';
import 'package:printing/printing.dart';

import 'admin_form.dart';
import 'recommendation_models.dart';
import 'save_report.dart';

void main() => runApp(const AdminApp());

class AdminApp extends StatefulWidget {
  const AdminApp({super.key});
  @override
  State<AdminApp> createState() => _AdminAppState();
}

class _AdminAppState extends State<AdminApp> {
  final api = Api();
  final navigator = GlobalKey<NavigatorState>();
  bool authenticated = false;
  @override
  void initState() {
    super.initState();
    api.onSignedOut = () {
      if (!mounted) return;
      navigator.currentState?.popUntil((route) => route.isFirst);
      setState(() => authenticated = false);
    };
  }

  @override
  void dispose() {
    api.close();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => MaterialApp(
    navigatorKey: navigator,
    title: 'motobuddy.ba Administration',
    theme: ThemeData(
      colorScheme: ColorScheme.fromSeed(seedColor: const Color(0xff585035)),
      inputDecorationTheme: const InputDecorationTheme(
        border: OutlineInputBorder(),
      ),
    ),
    home: authenticated
        ? Console(api)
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
  const Console(this.api, {super.key});
  final Api api;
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
    final body = await adminForm(
      context,
      title,
      fields,
      initial: initial,
      save: (body) async {
        await api.request(path, method: method, body: body);
      },
    );
    if (body == null || !mounted) return;
    reload();
    ScaffoldMessenger.of(
      context,
    ).showSnackBar(SnackBar(content: Text('$title saved.')));
  }

  Future<void> editFilters() async {
    final section = selected;
    final content = section == 2 || section == 3;
    final references = content
        ? await Future.wait([
            api.page('admin/riders'),
            api.page('categories/admin'),
          ])
        : const <List<Json>>[];
    if (!mounted || section != selected) return;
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
      if (content) ...[
        Field(
          'authorId',
          'Author',
          number: true,
          choices: {
            for (final rider in references[0])
              rider['id'].toString():
                  "${rider['displayName']} · ${rider['email']}",
          },
        ),
        Field(
          'categoryId',
          'Category',
          number: true,
          choices: {
            for (final category in references[1].where(
              (row) => [
                'RidingStyle',
                'Surface',
                'Difficulty',
              ].contains(row['kind']),
            ))
              category['id'].toString():
                  "${category['name']} · ${category['kind']}",
          },
        ),
        Field(
          'region',
          'Region',
          options: [
            for (final category in references[1].where(
              (row) => row['kind'] == 'Region',
            ))
              category['name'] as String,
          ],
        ),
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
          load: () => path.startsWith('admin/support/')
              ? api.ticket(path)
              : api.object(path),
          content: content,
        ),
      ),
    );
  }

  void history(String kind, int id, String name) {
    Navigator.of(context).push(
      MaterialPageRoute(
        builder: (_) => Scaffold(
          appBar: AppBar(title: Text('$name history')),
          body: Entries(
            load: () => api.page('admin/history/$kind/$id'),
            empty: 'No recorded actions',
            tile: (context, row, _) => ListTile(
              title: Text('${row['action']} · ${row['administratorName']}'),
              subtitle: Text(
                "${row['reason']}\n${localDate(context, row['createdAt'] as String)}",
              ),
            ),
          ),
        ),
      ),
    );
  }

  Widget list(String path, String empty, Widget Function(Json) tile) => Entries(
    key: ValueKey(revision),
    empty: empty,
    load: () => api.page(endpoint(path)),
    tile: (_, row, __) => tile(row),
  );

  Widget row(
    String title,
    String subtitle,
    Map<String, VoidCallback> actions, {
    Widget? leading,
  }) => Card(
    child: ListTile(
      leading: leading,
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
      rider['displayName'] as String,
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
                ApiPhoto(
                  api,
                  rider['hasPhoto'] == true ? 'accounts/$id/photo' : null,
                  width: 64,
                  height: 64,
                  circle: true,
                ),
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
        'History': () => history('rider', id, rider['displayName'] as String),
        'Change status': () => edit('Account status', const [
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
      leading: ApiPhoto(
        api,
        rider['hasPhoto'] == true ? 'accounts/$id/photo' : null,
        width: 40,
        height: 40,
        circle: true,
      ),
    );
  });

  Widget content(String kind) =>
      list('admin/content/$kind', 'No matching content', (item) {
        final id = item['id'] as int;
        return row(
          item['name'] as String,
          "${item['author']} · ${item['status']} · ${item['reports']} reports",
          {
            'History': () => history(kind, id, item['name'] as String),
            if (item['status'] != 'Removed')
              'Moderate': () => edit("Moderate ${item['name']}", [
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
        options: [
          'RidingStyle',
          'Surface',
          'Difficulty',
          'Region',
          'SupportTopic',
        ],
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
      "Report about a $target",
      "${report['status']} · ${report['reporterName']} · ${report['reason']}"
          "${report['mergedIntoId'] == null ? '' : ' · Duplicate merged'}"
          "${report['description'] == null ? '' : '\n${report['description']}'}",
      {
        'Review content': () =>
            detail('Reported content', 'admin/reports/$id', (data) {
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
        'History': () => history('report', id, 'Report'),
        if (report['status'] == 'Open')
          'Record decision': () => perform(context, () async {
            final mergeTargets = await api.page(
              'admin/reports?status=Open&sameTargetAs=$id',
            );
            if (!mounted) return;
            await edit('Record report decision', [
              Field(
                'action',
                'Action',
                options: [
                  for (final option in options)
                    if (option != 'Merge' || mergeTargets.isNotEmpty) option,
                ],
                required: true,
              ),
              const Field(
                'reason',
                'Decision and notes',
                required: true,
                long: true,
              ),
              if (mergeTargets.isNotEmpty)
                Field(
                  'mergeIntoId',
                  'Merge into open report',
                  number: true,
                  choices: {
                    for (final target in mergeTargets)
                      target['id'].toString():
                          "${target['reporterName']} · ${target['reason']}",
                  },
                ),
              const Field('until', 'Suspend until (local time)', date: true),
            ], 'admin/reports/$id');
          }),
      },
    );
  });

  Widget support() => list('admin/support', 'No matching tickets', (ticket) {
    final id = ticket['id'] as int;
    return row(
      ticket['title'] as String,
      "${ticket['priority']} · ${ticket['status']} · ${ticket['category']}",
      {
        'View ticket': () => detail(
          ticket['title'] as String,
          'admin/support/$id',
          (data) => Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(data['ticket']['description'] as String),
              Text(
                "Assigned administrator: ${data['ticket']['administratorName'] ?? 'None'}",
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
          'Update support ticket',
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
      final image = await pickPhoto();
      if (image == null || !mounted) return;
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
          scrollable: true,
          content: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Image.memory(image.bytes, height: 106, fit: BoxFit.contain),
              const SizedBox(height: 12),
              Text(
                "${preview['body']}\n\nAudience: ${preview['audience']}\nStarts: "
                "${localDate(context, preview['startsAt'] as String)}",
              ),
            ],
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
      await api.uploadPhoto(
        'admin/announcements/with-image',
        image.bytes,
        image.mimeType,
        fields: {
          for (final entry in body.entries)
            if (entry.value != null) entry.key: entry.value.toString(),
        },
      );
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
        if ([0, 1, 2, 3, 4, 5, 6, 7, 8].contains(selected)) ...[
          IconButton(
            icon: const Icon(Icons.filter_list),
            tooltip: 'Filters',
            onPressed: () => perform(context, editFilters),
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
            onPressed: () => perform(context, () async {
              final csv =
                  await api.request(endpoint('admin/analytics/export'))
                      as String;
              await saveReport(
                'motobuddy-analytics.csv',
                'text/csv',
                Uint8List.fromList(utf8.encode(csv)),
              );
            }),
          ),
        if (selected == 0)
          PopupMenuButton<(String, bool)>(
            tooltip: 'PDF reports',
            icon: const Icon(Icons.picture_as_pdf_outlined),
            itemBuilder: (_) => [
              for (final (kind, label) in [
                ('routes-and-rides', 'Routes and group rides'),
                ('membership', 'Membership and support'),
              ]) ...[
                PopupMenuItem(
                  value: (kind, false),
                  child: Text('Download $label'),
                ),
                PopupMenuItem(value: (kind, true), child: Text('Print $label')),
              ],
            ],
            onSelected: (selection) => perform(context, () async {
              final (kind, printReport) = selection;
              final bytes =
                  await api.request(endpoint('admin/analytics/pdf/$kind'))
                      as Uint8List;
              final name = 'motobuddy-$kind.pdf';
              if (printReport) {
                await Printing.layoutPdf(name: name, onLayout: (_) => bytes);
              } else {
                await saveReport(name, 'application/pdf', bytes);
              }
            }),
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
          onPressed: () => perform(context, api.signOut),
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
                "${item['kind']} · ${item['isActive'] == true ? 'Active' : 'Inactive'}",
                {'Edit': () => category(item)},
              ),
            ),
            5 => reports(),
            6 => support(),
            7 => list(
              'admin/announcements',
              'No announcements',
              (item) => Card(
                child: ListTile(
                  leading: ApiPhoto(
                    api,
                    "admin/announcements/${item['id']}/image",
                    width: 64,
                    height: 48,
                    icon: Icons.campaign_outlined,
                  ),
                  title: Text(item['title'] as String),
                  subtitle: Text(
                    "${item['body']}\n${item['audience']} · Starts "
                    "${localDate(context, item['startsAt'] as String)}"
                    "${item['expiresAt'] == null ? '' : ' · Expires ${localDate(context, item['expiresAt'] as String)}'}",
                  ),
                ),
              ),
            ),
            8 => list(
              'admin/settings',
              'No platform settings',
              (item) => row(item['key'] as String, item['value'] as String, {
                'Edit': () => setting(item),
              }),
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
