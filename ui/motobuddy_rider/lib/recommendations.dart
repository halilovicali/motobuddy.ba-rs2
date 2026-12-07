import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'rides.dart';
import 'routes.dart';
import 'widgets.dart';

class RecommendationsScreen extends StatelessWidget {
  const RecommendationsScreen(this.api, this.riderId, {super.key});
  final Api api;
  final int riderId;

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: const Text('Recommended for you')),
    body: ListView(
      padding: const EdgeInsets.all(16),
      children: [RecommendationSection(api, riderId, take: 20)],
    ),
  );
}

class RecommendationSection extends StatefulWidget {
  const RecommendationSection(
    this.api,
    this.riderId, {
    super.key,
    required this.take,
  });
  final Api api;
  final int riderId;
  final int take;

  @override
  State<RecommendationSection> createState() => _RecommendationSectionState();
}

class _RecommendationSectionState extends State<RecommendationSection> {
  late Future<Json> data = fetch();
  final Set<(String, int)> busy = {};

  Future<Json> fetch() =>
      widget.api.object('recommendations?take=${widget.take}');
  void refresh() => setState(() => data = fetch());

  Future<void> dismiss(Json item) async {
    final kind = item['kind'] as String;
    final id = item['id'] as int;
    final key = (kind, id);
    if (busy.contains(key)) return;
    setState(() => busy.add(key));
    await perform(context, () async {
      await widget.api.request(
        'recommendations/$kind/$id/dismiss',
        method: 'PUT',
      );
      if (mounted) refresh();
    });
    if (mounted) setState(() => busy.remove(key));
  }

  Future<void> open(Json item) async {
    final id = item['id'] as int;
    final ride = item['kind'] == 'ride';
    await Navigator.of(context).push(
      MaterialPageRoute(
        builder: (_) => ride
            ? RideDetailsScreen(widget.api, widget.riderId, id)
            : RouteDetailsScreen(widget.api, widget.riderId, id),
      ),
    );
    if (mounted) refresh();
  }

  @override
  Widget build(BuildContext context) => LoadView(data, (bundle) {
    final routes = (bundle['routes'] as List).cast<Json>();
    final rides = (bundle['rides'] as List).cast<Json>();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (routes.isEmpty && rides.isEmpty)
          const ListTile(title: Text('No eligible recommendations right now.')),
        for (final (label, items) in [
          ('Recommended routes', routes),
          ('Recommended rides', rides),
        ])
          if (items.isNotEmpty) ...[
            Text(label, style: Theme.of(context).textTheme.titleLarge),
            for (final item in items)
              Card(
                child: Column(
                  children: [
                    ListTile(
                      leading: Icon(
                        item['kind'] == 'ride'
                            ? Icons.groups_outlined
                            : Icons.route_outlined,
                      ),
                      title: Text(item['title'] as String),
                      subtitle: Text(
                        item['kind'] == 'ride'
                            ? "${localDate(context, item['startsAt'] as String)} · ${item['placesLeft']} places left"
                            : "${item['region']} · ${distance(item)}",
                      ),
                      onTap: () => open(item),
                    ),
                    Padding(
                      padding: const EdgeInsetsDirectional.only(
                        start: 12,
                        end: 12,
                        bottom: 6,
                      ),
                      child: Wrap(
                        spacing: 8,
                        children: [
                          TextButton.icon(
                            icon: const Icon(Icons.info_outline),
                            label: const Text('Why recommended?'),
                            onPressed: () => showDialog<void>(
                              context: context,
                              builder: (context) => AlertDialog(
                                title: const Text('Why this recommendation?'),
                                content: Text(
                                  "${item['explanation']}"
                                  "${item['predictedInterest'] == null ? '' : '\n\nModel estimate: ${(item['predictedInterest'] as num).toStringAsFixed(1)} / 5'}",
                                ),
                                actions: [
                                  TextButton(
                                    onPressed: () => Navigator.pop(context),
                                    child: const Text('Close'),
                                  ),
                                ],
                              ),
                            ),
                          ),
                          TextButton(
                            onPressed:
                                busy.contains((
                                  item['kind'] as String,
                                  item['id'] as int,
                                ))
                                ? null
                                : () => dismiss(item),
                            child: const Text('Not interested'),
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
              ),
          ],
      ],
    );
  }, retry: refresh);
}
