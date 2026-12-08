import 'package:material_ui/material_ui.dart';
import 'package:flutter_map/flutter_map.dart';
import 'package:latlong2/latlong.dart';
import 'package:url_launcher/url_launcher.dart';

List<LatLng> coordinates(dynamic list) => (list as List)
    .map(
      (point) => LatLng(
        (point['latitude'] as num).toDouble(),
        (point['longitude'] as num).toDouble(),
      ),
    )
    .toList();

class RouteMap extends StatelessWidget {
  const RouteMap({
    super.key,
    this.geometry = const [],
    this.waypoints = const [],
    this.onTap,
  });
  final List<LatLng> geometry;
  final List<LatLng> waypoints;
  final ValueChanged<LatLng>? onTap;

  @override
  Widget build(BuildContext context) => SizedBox(
    height: 290,
    child: FlutterMap(
      options: MapOptions(
        initialCenter: const LatLng(43.856, 18.411),
        initialZoom: 10,
        initialCameraFit: geometry.length > 1
            ? CameraFit.coordinates(
                coordinates: geometry,
                padding: const EdgeInsets.all(30),
              )
            : null,
        onTap: onTap == null ? null : (_, position) => onTap!(position),
      ),
      children: [
        TileLayer(
          urlTemplate: const String.fromEnvironment(
            'MAP_TILE_URL',
            defaultValue: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
          ),
          userAgentPackageName: 'ba.motobuddy.motobuddy_rider',
          maxNativeZoom: 19,
        ),
        if (geometry.length > 1)
          PolylineLayer(
            polylines: [
              Polyline(
                points: geometry,
                strokeWidth: 5,
                color: Theme.of(context).colorScheme.primary,
              ),
            ],
          ),
        MarkerLayer(
          markers: [
            for (var index = 0; index < waypoints.length; index++)
              Marker(
                point: waypoints[index],
                child: Center(
                  child: CircleAvatar(radius: 13, child: Text('${index + 1}')),
                ),
              ),
          ],
        ),
        Align(
          alignment: Alignment.bottomRight,
          child: Material(
            color: Theme.of(context).colorScheme.surface,
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                InkWell(
                  onTap: () => launchUrl(
                    Uri.parse('https://www.openstreetmap.org/copyright'),
                  ),
                  child: const Padding(
                    padding: EdgeInsets.symmetric(horizontal: 6, vertical: 3),
                    child: Text('© OpenStreetMap contributors'),
                  ),
                ),
                InkWell(
                  onTap: () {
                    final site = Uri.https('www.openstreetmap.org', '/edit');
                    final point = (geometry.isNotEmpty ? geometry : waypoints)
                        .firstOrNull;
                    launchUrl(
                      point == null
                          ? site
                          : site.replace(
                              fragment:
                                  'map=15/${point.latitude}/${point.longitude}',
                            ),
                    );
                  },
                  child: const Padding(
                    padding: EdgeInsets.symmetric(horizontal: 6, vertical: 3),
                    child: Text('Fix the map'),
                  ),
                ),
              ],
            ),
          ),
        ),
      ],
    ),
  );
}
