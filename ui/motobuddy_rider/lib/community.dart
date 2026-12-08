import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'photos.dart';
import 'help.dart';
import 'messages.dart';
import 'recommendations.dart';
import 'rides.dart';
import 'routes.dart';
import 'widgets.dart';

class CommunityHome extends StatefulWidget {
  const CommunityHome(this.api, this.riderId, {super.key});
  final Api api;
  final int riderId;

  @override
  State<CommunityHome> createState() => _CommunityHomeState();
}

class _CommunityHomeState extends State<CommunityHome> {
  late Future<Json> feed = widget.api.object('community/feed');

  int revision = 0;
  void reload() => setState(() {
    feed = widget.api.object('community/feed');
    revision++;
  });

  @override
  Widget build(BuildContext context) => Column(
    children: [
      Padding(
        padding: const EdgeInsets.all(12),
        child: Wrap(
          spacing: 8,
          children: [
            FilledButton.icon(
              icon: const Icon(Icons.person_search),
              label: const Text('Find riders'),
              onPressed: () async {
                await Navigator.of(context).push(
                  MaterialPageRoute(
                    builder: (_) => RiderDirectory(widget.api, widget.riderId),
                  ),
                );
                if (mounted) reload();
              },
            ),
            OutlinedButton.icon(
              icon: const Icon(Icons.explore_outlined),
              label: const Text('Recommendations'),
              onPressed: () async {
                await Navigator.of(context).push(
                  MaterialPageRoute(
                    builder: (_) =>
                        RecommendationsScreen(widget.api, widget.riderId),
                  ),
                );
                if (mounted) reload();
              },
            ),
            IconButton(
              onPressed: reload,
              tooltip: 'Refresh feed',
              icon: const Icon(Icons.refresh),
            ),
          ],
        ),
      ),
      Expanded(
        child: LoadView(
          feed,
          (data) => ListView(
            padding: const EdgeInsets.all(16),
            children: [
              RecommendationSection(
                widget.api,
                widget.riderId,
                take: 3,
                key: ValueKey(revision),
              ),
              const SizedBox(height: 16),
              for (final (key, label, empty) in [
                (
                  'following',
                  'Following',
                  'Follow riders to see their new routes and upcoming rides.',
                ),
                ('newRoutes', 'New routes', 'No public routes yet.'),
                ('upcomingRides', 'Upcoming rides', 'No upcoming rides yet.'),
              ]) ...[
                Text(label, style: Theme.of(context).textTheme.titleLarge),
                if ((data[key] as List).isEmpty) ListTile(title: Text(empty)),
                for (final entry in (data[key] as List).cast<Json>())
                  ListTile(
                    leading: Icon(
                      entry['kind'] == 'route'
                          ? Icons.route_outlined
                          : Icons.groups_outlined,
                    ),
                    title: Text(entry['title'] as String),
                    subtitle: Text(entry['riderName'] as String),
                    trailing: const Icon(Icons.chevron_right),
                    onTap: () async {
                      final id = entry['id'] as int;
                      await Navigator.of(context).push(
                        MaterialPageRoute(
                          builder: (_) => entry['kind'] == 'route'
                              ? RouteDetailsScreen(
                                  widget.api,
                                  widget.riderId,
                                  id,
                                )
                              : RideDetailsScreen(
                                  widget.api,
                                  widget.riderId,
                                  id,
                                ),
                        ),
                      );
                      if (mounted) reload();
                    },
                  ),
                const SizedBox(height: 16),
              ],
            ],
          ),
          retry: reload,
        ),
      ),
    ],
  );
}

class RiderDirectory extends StatefulWidget {
  const RiderDirectory(this.api, this.riderId, {super.key});
  final Api api;
  final int riderId;

  @override
  State<RiderDirectory> createState() => _RiderDirectoryState();
}

class _RiderDirectoryState extends State<RiderDirectory> {
  final search = TextEditingController();
  String term = '';

  @override
  void dispose() {
    search.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Find riders')),
    body: Column(
      children: [
        Padding(
          padding: const EdgeInsets.all(12),
          child: TextField(
            controller: search,
            maxLength: 80,
            textInputAction: TextInputAction.search,
            decoration: InputDecoration(
              labelText: 'Display name',
              suffixIcon: IconButton(
                icon: const Icon(Icons.search),
                tooltip: 'Search',
                onPressed: () => setState(() => term = search.text.trim()),
              ),
            ),
            onSubmitted: (value) => setState(() => term = value.trim()),
          ),
        ),
        Expanded(
          child: Entries(
            key: ValueKey(term),
            empty: 'No matching riders',
            load: () => widget.api.page(
              Uri(
                path: 'community/riders',
                queryParameters: {'name': term},
              ).toString(),
            ),
            tile: (context, rider, refresh) => ListTile(
              leading: ApiPhoto(
                widget.api,
                rider['hasPhoto'] == true
                    ? "accounts/${rider['id']}/photo"
                    : null,
                width: 40,
                height: 40,
                circle: true,
              ),
              title: Text(rider['displayName'] as String),
              subtitle: rider['isFollowing'] == true
                  ? const Text('Following')
                  : null,
              onTap: () async {
                await Navigator.of(context).push(
                  MaterialPageRoute(
                    builder: (_) => RiderScreen(
                      widget.api,
                      widget.riderId,
                      rider['id'] as int,
                    ),
                  ),
                );
                if (context.mounted) refresh();
              },
            ),
          ),
        ),
      ],
    ),
  );
}

class RiderScreen extends StatefulWidget {
  const RiderScreen(this.api, this.riderId, this.peerId, {super.key});
  final Api api;
  final int riderId;
  final int peerId;

  @override
  State<RiderScreen> createState() => _RiderScreenState();
}

class _RiderScreenState extends State<RiderScreen> {
  String get path => 'community/riders/${widget.peerId}';
  late Future<Json> rider = widget.api.object(path);
  bool busy = false;

  Future<void> follow(bool following) async {
    setState(() => busy = true);
    await perform(context, () async {
      await widget.api.request(
        '$path/follow',
        method: following ? 'DELETE' : 'PUT',
      );
      if (mounted) setState(() => rider = widget.api.object(path));
    });
    if (mounted) setState(() => busy = false);
  }

  Future<void> block() async {
    final confirm = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Block this rider?'),
        content: const Text(
          'This removes follows in both directions and hides your direct conversation.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Block'),
          ),
        ],
      ),
    );
    if (confirm != true || !mounted) return;
    setState(() => busy = true);
    await perform(context, () async {
      await widget.api.request('$path/block', method: 'PUT');
      if (mounted) Navigator.pop(context);
    });
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Rider')),
    body: LoadView(rider, (value) {
      final name = value['displayName'] as String;
      return ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Align(
            alignment: Alignment.centerLeft,
            child: ApiPhoto(
              widget.api,
              value['hasPhoto'] == true
                  ? "accounts/${widget.peerId}/photo"
                  : null,
              width: 64,
              height: 64,
              circle: true,
            ),
          ),
          const SizedBox(height: 12),
          Text(name, style: Theme.of(context).textTheme.headlineSmall),
          for (final (key, label) in [
            ('motorcycleType', 'Motorcycle'),
            ('interests', 'Interests'),
          ])
            if ((value[key] as String?)?.isNotEmpty ?? false)
              ListTile(
                title: Text(label),
                subtitle: Text(value[key] as String),
              ),
          Wrap(
            spacing: 8,
            children: [
              FilledButton(
                onPressed: busy
                    ? null
                    : () => follow(value['isFollowing'] == true),
                child: Text(
                  value['isFollowing'] == true ? 'Unfollow' : 'Follow',
                ),
              ),
              OutlinedButton(
                onPressed: busy
                    ? null
                    : () => Navigator.of(context).push(
                        MaterialPageRoute(
                          builder: (_) => ConversationScreen(
                            widget.api,
                            widget.riderId,
                            'direct',
                            widget.peerId,
                            name,
                          ),
                        ),
                      ),
                child: const Text('Message'),
              ),
              TextButton(
                onPressed: busy ? null : block,
                child: const Text('Block'),
              ),
              TextButton(
                onPressed: busy
                    ? null
                    : () => reportContent(
                        context,
                        widget.api,
                        'rider',
                        widget.peerId,
                      ),
                child: const Text('Report'),
              ),
            ],
          ),
        ],
      );
    }, retry: () => setState(() => rider = widget.api.object(path))),
  );
}

class BlockedRidersScreen extends StatelessWidget {
  const BlockedRidersScreen(this.api, {super.key});
  final Api api;

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Blocked riders')),
    body: Entries(
      load: () async => await api.page('community/blocked'),
      empty: 'You have not blocked any riders',
      tile: (context, rider, refresh) => ListTile(
        title: Text(rider['displayName'] as String),
        trailing: TextButton(
          onPressed: () => perform(context, () async {
            await api.request(
              "community/riders/${rider['id']}/block",
              method: 'DELETE',
            );
            if (context.mounted) refresh();
          }),
          child: const Text('Unblock'),
        ),
      ),
    ),
  );
}
