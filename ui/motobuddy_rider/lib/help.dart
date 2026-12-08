import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'photos.dart';
import 'routes.dart' show categories;
import 'widgets.dart';

Future<void> reportContent(
  BuildContext context,
  Api api,
  String target,
  int id,
) async {
  final report = await showDialog<Json>(
    context: context,
    builder: (_) => const _HelpForm(report: true),
  );
  if (!context.mounted || report == null) return;
  await perform(context, () async {
    await api.request(
      'help/reports',
      method: 'POST',
      body: {...report, 'target': target, 'targetId': id},
    );
    if (context.mounted)
      ScaffoldMessenger.of(
        context,
      ).showSnackBar(const SnackBar(content: Text('Report submitted')));
  });
}

class SupportScreen extends StatefulWidget {
  const SupportScreen(this.api, {super.key});
  final Api api;
  @override
  State<SupportScreen> createState() => _SupportScreenState();
}

class _SupportScreenState extends State<SupportScreen> {
  int revision = 0;
  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: const Text('Support'),
      actions: [
        TextButton(
          onPressed: () => perform(context, create),
          child: const Text('New ticket'),
        ),
      ],
    ),
    body: Entries(
      key: ValueKey(revision),
      load: () => widget.api.page('help/tickets'),
      empty: 'No support tickets',
      tile: (context, ticket, _) => ListTile(
        title: Text(ticket['title'] as String),
        subtitle: Text("${ticket['category']} · ${ticket['status']}"),
        trailing: const Icon(Icons.chevron_right),
        onTap: () => Navigator.of(context).push(
          MaterialPageRoute(
            builder: (_) => RiderTicket(widget.api, ticket['id'] as int),
          ),
        ),
      ),
    ),
  );

  Future<void> create() async {
    final topics = (await categories(
      widget.api,
    )).where((row) => row['kind'] == 'SupportTopic').toList();
    if (!mounted) return;
    if (topics.isEmpty)
      throw ApiError(
        'An administrator must add an active support topic before you can open a ticket.',
      );
    final ticket = await showDialog<Json>(
      context: context,
      builder: (_) => _HelpForm(topics: topics),
    );
    if (ticket == null || !mounted) return;
    await perform(context, () async {
      await widget.api.request('help/tickets', method: 'POST', body: ticket);
      if (mounted) setState(() => revision++);
    });
  }
}

class RiderTicket extends StatefulWidget {
  const RiderTicket(this.api, this.id, {super.key});
  final Api api;
  final int id;
  @override
  State<RiderTicket> createState() => _RiderTicketState();
}

class _RiderTicketState extends State<RiderTicket> {
  Future<Json> load() => widget.api.ticket('help/tickets/${widget.id}');
  late Future<Json> data = load();
  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: const Text('Support ticket'),
      actions: [
        IconButton(
          icon: const Icon(Icons.refresh),
          tooltip: 'Refresh',
          onPressed: () => setState(() => data = load()),
        ),
      ],
    ),
    body: LoadView(data, (value) {
      final ticket = value['ticket'] as Json;
      return ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Text(
            ticket['title'] as String,
            style: Theme.of(context).textTheme.titleLarge,
          ),
          Text("${ticket['category']} · ${ticket['status']}"),
          Text(ticket['description'] as String),
          for (final reply in (value['replies'] as List).cast<Json>())
            ListTile(
              title: Text(reply['text'] as String),
              subtitle: Text(localDate(context, reply['createdAt'] as String)),
            ),
        ],
      );
    }, retry: () => setState(() => data = load())),
  );
}

class _HelpForm extends StatefulWidget {
  const _HelpForm({this.report = false, this.topics = const []});
  final bool report;
  final List<Json> topics;
  @override
  State<_HelpForm> createState() => _HelpFormState();
}

class _HelpFormState extends State<_HelpForm> {
  final form = GlobalKey<FormState>();
  final title = TextEditingController();
  final description = TextEditingController();
  int? category;

  @override
  void dispose() {
    title.dispose();
    description.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: Text(widget.report ? 'Report content' : 'New support ticket'),
    scrollable: true,
    content: Form(
      key: form,
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          FormFieldText(
            title,
            widget.report ? 'Reason' : 'Title',
            limit: widget.report ? 500 : 120,
          ),
          if (!widget.report)
            DropdownButtonFormField<int>(
              initialValue: category,
              decoration: const InputDecoration(labelText: 'Category'),
              items: [
                for (final row in widget.topics)
                  DropdownMenuItem(
                    value: row['id'] as int,
                    child: Text(row['name'] as String),
                  ),
              ],
              onChanged: (value) => category = value,
              validator: (value) =>
                  value == null ? 'Choose a support topic' : null,
            ),
          const SizedBox(height: 12),
          FormFieldText(
            description,
            widget.report ? 'Additional details' : 'Description',
            required: !widget.report,
            limit: widget.report ? 1000 : 4000,
          ),
        ],
      ),
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: const Text('Cancel'),
      ),
      FilledButton(
        onPressed: () {
          if (!form.currentState!.validate()) return;
          Navigator.pop(context, <String, dynamic>{
            (widget.report ? 'reason' : 'title'): title.text.trim(),
            'description': description.text.trim(),
            if (!widget.report) 'categoryId': category,
          });
        },
        child: const Text('Submit'),
      ),
    ],
  );
}

class PlatformNotices extends StatelessWidget {
  const PlatformNotices(this.api, {super.key});
  final Api api;

  @override
  Widget build(BuildContext context) => Entries(
    empty: 'No account notices or announcements',
    load: () async {
      final data = await Future.wait([
        api.page('help/announcements'),
        api.page('help/notices'),
      ]);
      return [
        ...data[0].map((item) => {...item, 'announcement': true}),
        ...data[1],
      ];
    },
    tile: (context, notice, _) => ListTile(
      leading: notice['announcement'] == true
          ? ApiPhoto(
              api,
              "help/announcements/${notice['id']}/image",
              width: 62,
              height: 48,
              icon: Icons.campaign_outlined,
            )
          : null,
      title: Text((notice['title'] ?? notice['text']) as String),
      subtitle: Text(
        (notice['body'] ?? localDate(context, notice['createdAt'] as String))
            as String,
      ),
      onTap: notice['ticketId'] == null
          ? null
          : () => Navigator.of(context).push(
              MaterialPageRoute(
                builder: (_) => RiderTicket(api, notice['ticketId'] as int),
              ),
            ),
    ),
  );
}
