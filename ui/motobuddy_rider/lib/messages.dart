import 'dart:async';

import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'widgets.dart';

class MessagesScreen extends StatelessWidget {
  const MessagesScreen(this.api, this.riderId, {super.key});
  final Api api;
  final int riderId;

  @override
  Widget build(BuildContext context) => Entries(
    load: () => api.page('community/conversations'),
    empty:
        'No direct messages. Find a rider on the Home tab to start a conversation.',
    tile: (context, thread, refresh) => ListTile(
      leading: const Icon(Icons.chat_bubble_outline),
      title: Text(thread['riderName'] as String),
      subtitle: Text(localDate(context, thread['lastMessageAt'] as String)),
      onTap: () async {
        await Navigator.of(context).push(
          MaterialPageRoute(
            builder: (_) => ConversationScreen(
              api,
              riderId,
              'direct',
              thread['riderId'] as int,
              thread['riderName'] as String,
            ),
          ),
        );
        if (context.mounted) refresh();
      },
    ),
  );
}

class ConversationScreen extends StatefulWidget {
  const ConversationScreen(
    this.api,
    this.riderId,
    this.kind,
    this.id,
    this.title, {
    super.key,
  });
  final Api api;
  final int riderId;
  final String kind;
  final int id;
  final String title;

  @override
  State<ConversationScreen> createState() => _ConversationScreenState();
}

class _ConversationScreenState extends State<ConversationScreen> {
  final draft = TextEditingController();
  final Map<int, Json> rows = {};
  late final Timer refresh;
  Object? error;
  int pages = 1;
  int total = 0;
  bool loaded = false;
  bool reading = false;
  bool sending = false;
  String get path => 'community/conversations/${widget.kind}/${widget.id}';

  @override
  void initState() {
    super.initState();
    unawaited(load());
    refresh = Timer.periodic(const Duration(seconds: 5), (_) {
      if (ModalRoute.of(context)?.isCurrent ?? false) unawaited(load());
    });
  }

  @override
  void dispose() {
    refresh.cancel();
    draft.dispose();
    super.dispose();
  }

  Future<void> load({bool older = false}) async {
    if (reading) return;
    reading = true;
    try {
      final pagesToLoad = pages + (older ? 1 : 0);
      final collected = <int, Json>{};
      var available = 0;
      var fetchedPages = 0;
      for (var page = 1; page <= pagesToLoad; page++) {
        final response = await widget.api.object(
          '$path?page=$page&pageSize=30',
        );
        final items = (response['items'] as List).cast<Json>();
        for (final item in items) {
          collected[item['id'] as int] = item;
        }
        available = response['total'] as int;
        fetchedPages = page;
        if (collected.length >= available || items.isEmpty) break;
      }
      if (!mounted) return;
      setState(() {
        pages = fetchedPages;
        total = available;
        rows
          ..clear()
          ..addAll(collected);
        loaded = true;
        error = null;
      });
    } catch (failure) {
      if (!mounted) return;
      setState(() {
        rows.clear();
        error = failure;
      });
    } finally {
      reading = false;
    }
  }

  Future<void> send() async {
    final text = draft.text.trim();
    if (text.isEmpty || text.length > 2000) return;
    setState(() => sending = true);
    await perform(context, () async {
      await widget.api.request(path, method: 'POST', body: {'text': text});
      if (!mounted) return;
      draft.clear();
      await load();
    });
    if (mounted) setState(() => sending = false);
  }

  Future<void> report(int id) async {
    final reason = await showDialog<String>(
      context: context,
      builder: (_) => const _ReportDialog(),
    );
    if (reason == null || !mounted) return;
    await perform(context, () async {
      await widget.api.request(
        '$path/messages/$id/report',
        method: 'POST',
        body: {'reason': reason},
      );
      if (mounted) {
        ScaffoldMessenger.of(
          context,
        ).showSnackBar(const SnackBar(content: Text('Message reported')));
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    final messages = rows.values.toList()
      ..sort((a, b) => (b['id'] as int).compareTo(a['id'] as int));
    return Scaffold(
      appBar: AppBar(
        title: Text(widget.title),
        actions: [
          IconButton(
            onPressed: load,
            tooltip: 'Refresh messages',
            icon: const Icon(Icons.refresh),
          ),
        ],
      ),
      body: Column(
        children: [
          Expanded(
            child: error != null
                ? Center(
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Text('$error'),
                    ),
                  )
                : !loaded
                ? const Center(child: CircularProgressIndicator())
                : messages.isEmpty
                ? const Center(child: Text('No messages yet'))
                : ListView(
                    reverse: true,
                    padding: const EdgeInsets.all(16),
                    children: [
                      for (final message in messages)
                        ListTile(
                          title: Text(
                            message['senderId'] == widget.riderId
                                ? 'You'
                                : message['senderName'] as String,
                          ),
                          subtitle: Text(
                            '${message['text']}\n${localDate(context, message['createdAt'] as String)}',
                          ),
                          trailing: message['senderId'] == widget.riderId
                              ? null
                              : IconButton(
                                  icon: const Icon(Icons.flag_outlined),
                                  tooltip: 'Report message',
                                  onPressed: () => report(message['id'] as int),
                                ),
                        ),
                      if (messages.length < total)
                        TextButton(
                          onPressed: () => load(older: true),
                          child: const Text('Load older messages'),
                        ),
                    ],
                  ),
          ),
          if (loaded && error == null)
            SafeArea(
              top: false,
              child: Padding(
                padding: const EdgeInsets.all(12),
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Expanded(
                      child: TextField(
                        controller: draft,
                        minLines: 1,
                        maxLines: 3,
                        maxLength: 2000,
                        decoration: const InputDecoration(labelText: 'Message'),
                      ),
                    ),
                    IconButton(
                      onPressed: sending ? null : send,
                      tooltip: 'Send message',
                      icon: const Icon(Icons.send),
                    ),
                  ],
                ),
              ),
            ),
        ],
      ),
    );
  }
}

class _ReportDialog extends StatefulWidget {
  const _ReportDialog();
  @override
  State<_ReportDialog> createState() => _ReportDialogState();
}

class _ReportDialogState extends State<_ReportDialog> {
  final reason = TextEditingController();

  @override
  void dispose() {
    reason.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
    title: const Text('Report message'),
    content: TextField(
      controller: reason,
      maxLength: 500,
      maxLines: 3,
      decoration: const InputDecoration(labelText: 'Reason'),
    ),
    actions: [
      TextButton(
        onPressed: () => Navigator.pop(context),
        child: const Text('Cancel'),
      ),
      FilledButton(
        onPressed: () {
          final text = reason.text.trim();
          if (text.isNotEmpty) Navigator.pop(context, text);
        },
        child: const Text('Report'),
      ),
    ],
  );
}
