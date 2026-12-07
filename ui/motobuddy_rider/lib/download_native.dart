import 'dart:convert';

import 'package:file_selector/file_selector.dart';
import 'package:flutter/foundation.dart';
import 'package:share_plus/share_plus.dart';

Future<void> downloadGpx(String name, String content) async {
  final file = XFile.fromData(
    Uint8List.fromList(utf8.encode(content)),
    mimeType: 'application/gpx+xml',
    name: name,
  );
  if (defaultTargetPlatform == TargetPlatform.android ||
      defaultTargetPlatform == TargetPlatform.iOS) {
    await SharePlus.instance.share(
      ShareParams(files: [file], fileNameOverrides: [name]),
    );
    return;
  }
  final location = await getSaveLocation(suggestedName: name);
  if (location != null) await file.saveTo(location.path);
}
