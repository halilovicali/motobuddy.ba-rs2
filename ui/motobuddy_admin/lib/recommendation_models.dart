import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:motobuddy_rider/api.dart';
import 'package:motobuddy_rider/widgets.dart';

class RecommendationModels extends StatefulWidget {
  const RecommendationModels(this.api, {super.key});
  final Api api;

  @override
  State<RecommendationModels> createState() => _RecommendationModelsState();
}

class _RecommendationModelsState extends State<RecommendationModels> {
  Json? dashboard;
  Object? error;
  bool loading = false;
  bool busy = false;
  int page = 1;
  static const pageSize = 20;
  late final Timer refreshTimer;

  @override
  void initState() {
    super.initState();
    unawaited(load());
    refreshTimer = Timer.periodic(const Duration(seconds: 3), (_) {
      if (versions.any(isTraining)) unawaited(load());
    });
  }

  @override
  void dispose() {
    refreshTimer.cancel();
    super.dispose();
  }

  List<Json> get versions =>
      (dashboard?['versions'] as List? ?? const []).cast<Json>();
  bool isTraining(Json row) =>
      row['status'] == 'Queued' || row['status'] == 'Running';

  Future<void> load() async {
    if (loading) return;
    loading = true;
    try {
      final response = await widget.api.object(
        'admin/recommendations?page=$page&pageSize=$pageSize',
      );
      if (mounted)
        setState(() {
          dashboard = response;
          error = null;
        });
    } catch (failure) {
      if (mounted) setState(() => error = failure);
    } finally {
      loading = false;
    }
  }

  Future<void> change(String path, String method) async {
    if (busy) return;
    setState(() => busy = true);
    await perform(context, () async {
      await widget.api.request('admin/recommendations/$path', method: method);
      if (mounted) {
        page = 1;
        await load();
      }
    });
    if (mounted) setState(() => busy = false);
  }

  Future<void> activateVersion(int id) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Activate this model?'),
        content: const Text(
          'Rider recommendations will use this validated model. Earlier versions remain available.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.pop(context, false),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () => Navigator.pop(context, true),
            child: const Text('Activate'),
          ),
        ],
      ),
    );
    if (confirmed == true && mounted) await change('$id/activate', 'PUT');
  }

  String metric(Json row, String key) =>
      (row[key] as num?)?.toStringAsFixed(3) ?? 'Unavailable';

  @override
  Widget build(BuildContext context) {
    final active = dashboard?['activeVersion'] as int?;
    final activated = dashboard?['activatedAt'] as String?;
    return ListView(
      padding: const EdgeInsets.all(20),
      children: [
        Text(
          active == null ? 'No active model' : 'Active recommendation model',
          style: Theme.of(context).textTheme.headlineSmall,
        ),
        if (activated != null)
          Text('Activated ${localDate(context, activated)}'),
        if (active == null)
          const Text(
            'Riders see popularity-based recommendations until a model is activated.',
          ),
        const SizedBox(height: 12),
        Wrap(
          spacing: 12,
          runSpacing: 8,
          children: [
            FilledButton.icon(
              icon: const Icon(Icons.model_training),
              label: const Text('Train a new model'),
              onPressed: busy || dashboard == null || versions.any(isTraining)
                  ? null
                  : () => change('train', 'POST'),
            ),
            OutlinedButton.icon(
              icon: const Icon(Icons.refresh),
              label: const Text('Refresh'),
              onPressed: load,
            ),
          ],
        ),
        if (versions.any(isTraining))
          const Padding(
            padding: EdgeInsets.only(top: 16),
            child: LinearProgressIndicator(),
          ),
        if (dashboard == null && error == null)
          const Center(child: CircularProgressIndicator()),
        if (error != null)
          Padding(
            padding: const EdgeInsets.only(top: 12),
            child: Text('$error'),
          ),
        const SizedBox(height: 18),
        Text('Model versions', style: Theme.of(context).textTheme.titleLarge),
        if ((dashboard?['total'] as int? ?? 0) > pageSize)
          Row(
            children: [
              IconButton(
                tooltip: 'Previous page',
                onPressed: page == 1 || loading
                    ? null
                    : () {
                        page--;
                        load();
                      },
                icon: const Icon(Icons.chevron_left),
              ),
              Text('Page ${dashboard?['page'] ?? page}'),
              IconButton(
                tooltip: 'Next page',
                onPressed:
                    page * pageSize >= (dashboard?['total'] as int) || loading
                    ? null
                    : () {
                        page++;
                        load();
                      },
                icon: const Icon(Icons.chevron_right),
              ),
            ],
          ),
        if (dashboard != null && versions.isEmpty)
          const Text('No training runs yet.'),
        for (final row in versions)
          Card(
            child: ExpansionTile(
              initiallyExpanded: row['id'] == active,
              title: Text(
                "Training run · ${row['status']}${row['id'] == active ? ' · Active' : ''}",
              ),
              subtitle: Text(
                row['finishedAt'] == null
                    ? "Requested ${localDate(context, row['requestedAt'] as String)}"
                    : "Finished ${localDate(context, row['finishedAt'] as String)}",
              ),
              childrenPadding: const EdgeInsets.fromLTRB(16, 0, 16, 16),
              expandedCrossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  "${row['interactionCount']} interaction signals · ${row['riderCount']} riders · ${row['routeCount']} routes",
                ),
                Text(
                  "${row['trainingPairs']} training pairs · ${row['evaluationPairs']} held-out pairs",
                ),
                const SizedBox(height: 8),
                Text(
                  "RMSE ${metric(row, 'rmse')} · MAE ${metric(row, 'mae')} · Baseline RMSE ${metric(row, 'baselineRmse')}",
                ),
                if (row['failure'] case final String failure) Text(failure),
                if (row['status'] == 'Validated' && row['id'] != active)
                  FilledButton(
                    onPressed: busy
                        ? null
                        : () => activateVersion(row['id'] as int),
                    child: const Text('Activate this version'),
                  ),
              ],
            ),
          ),
      ],
    );
  }
}
