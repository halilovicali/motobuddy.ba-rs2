import 'package:web/web.dart' as web;

Future<void> downloadGpx(String name, String content) async {
  final anchor = web.HTMLAnchorElement()
    ..href =
        'data:application/gpx+xml;charset=utf-8,${Uri.encodeComponent(content)}'
    ..download = name;
  anchor.click();
}
