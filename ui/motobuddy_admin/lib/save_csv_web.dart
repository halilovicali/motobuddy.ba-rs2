import 'package:web/web.dart' as web;

Future<void> saveCsv(String content) async {
  final anchor = web.HTMLAnchorElement()
    ..href = 'data:text/csv;charset=utf-8,${Uri.encodeComponent(content)}'
    ..download = 'motobuddy-analytics.csv';
  anchor.click();
}
