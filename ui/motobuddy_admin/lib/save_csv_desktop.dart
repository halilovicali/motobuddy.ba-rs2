import 'dart:convert';
import 'dart:typed_data';

import 'package:file_selector/file_selector.dart';

Future<void> saveCsv(String content) async {
  final result = await getSaveLocation(
    suggestedName: 'motobuddy-analytics.csv',
  );
  if (result == null) return;
  await XFile.fromData(
    Uint8List.fromList(utf8.encode(content)),
    mimeType: 'text/csv',
  ).saveTo(result.path);
}
