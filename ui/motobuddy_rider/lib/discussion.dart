import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'help.dart';
import 'widgets.dart';

class DiscussionScreen extends StatefulWidget {
  const DiscussionScreen(
    this.api,
    this.riderId,
    this.kind,
    this.id, {
    super.key,
  });
  final Api api;
  final int riderId;
  final String kind;
  final int id;

  @override
  State<DiscussionScreen> createState() => _DiscussionScreenState();
}

class _DiscussionScreenState extends State<DiscussionScreen> {
  final draft = TextEditingController();
  String get path => 'community/content/${widget.kind}/${widget.id}';
  late Future<Json> discussion = load();
  int page = 1;
  bool busy = false;

  Future<Json> load() => widget.api.object('$path?page=$page');

  @override
  void dispose() {
    draft.dispose();
    super.dispose();
  }

  Future<void> change(
    String action,
    String method, {
    Json? body,
    bool clear = false,
  }) async {
    setState(() => busy = true);
    await perform(context, () async {
      await widget.api.request('$path/$action', method: method, body: body);
      if (!mounted) return;
      if (clear) {
        draft.clear();
        page = 1;
      }
      setState(() => discussion = load());
    });
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(
      title: const Text('Discussion'),
      actions: [
        IconButton(
          icon: const Icon(Icons.refresh),
          tooltip: 'Refresh discussion',
          onPressed: busy ? null : () => setState(() => discussion = load()),
        ),
      ],
    ),
    body: LoadView(discussion, (data) {
      final reacted = data['hasReacted'] == true;
      final comments = data['comments'] as Json;
      final rows = (comments['items'] as List).cast<Json>();
      return ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Align(
            alignment: Alignment.centerLeft,
            child: OutlinedButton.icon(
              onPressed: busy
                  ? null
                  : () => change('reaction', reacted ? 'DELETE' : 'PUT'),
              icon: Icon(reacted ? Icons.thumb_up : Icons.thumb_up_outlined),
              label: Text(
                '${reacted ? 'Unlike' : 'Like'} (${data['reactions']})',
              ),
            ),
          ),
          const SizedBox(height: 12),
          FormFieldText(draft, 'Write a comment', limit: 1000),
          FilledButton(
            onPressed: busy
                ? null
                : () {
                    final text = draft.text.trim();
                    if (text.isNotEmpty)
                      change(
                        'comments',
                        'POST',
                        body: {'text': text},
                        clear: true,
                      );
                  },
            child: const Text('Post comment'),
          ),
          if (rows.isEmpty)
            const ListTile(title: Text('No comments on this page')),
          for (final row in rows)
            ListTile(
              title: Text(row['riderName'] as String),
              subtitle: Text(
                '${row['text']}\n${localDate(context, row['createdAt'] as String)}',
              ),
              trailing: row['riderId'] != widget.riderId
                  ? IconButton(
                      tooltip: 'Report comment',
                      icon: const Icon(Icons.flag_outlined),
                      onPressed: () => reportContent(
                        context,
                        widget.api,
                        'comment',
                        row['id'] as int,
                      ),
                    )
                  : IconButton(
                      tooltip: 'Delete comment',
                      icon: const Icon(Icons.delete_outline),
                      onPressed: busy
                          ? null
                          : () => change('comments/${row['id']}', 'DELETE'),
                    ),
            ),
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              TextButton(
                onPressed: page < 2
                    ? null
                    : () => setState(() {
                        page--;
                        discussion = load();
                      }),
                child: const Text('Previous'),
              ),
              TextButton(
                onPressed:
                    page * (comments['pageSize'] as int) >=
                        (comments['total'] as int)
                    ? null
                    : () => setState(() {
                        page++;
                        discussion = load();
                      }),
                child: const Text('Next'),
              ),
            ],
          ),
        ],
      );
    }, retry: () => setState(() => discussion = load())),
  );
}
