import 'dart:typed_data';

import 'package:file_selector/file_selector.dart';

Future<void> saveReport(String name, String mimeType, Uint8List bytes) async {
  final result = await getSaveLocation(suggestedName: name);
  if (result == null) return;
  await XFile.fromData(bytes, mimeType: mimeType).saveTo(result.path);
}
