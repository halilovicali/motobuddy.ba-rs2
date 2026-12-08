import 'dart:typed_data';

import 'package:file_selector/file_selector.dart';
import 'package:material_ui/material_ui.dart';

import 'api.dart';

Future<({Uint8List bytes, String mimeType})?> pickPhoto() async {
  final file = await openFile(
    acceptedTypeGroups: const [
      XTypeGroup(
        label: 'JPEG and PNG images',
        extensions: ['jpeg', 'jpg', 'png'],
        uniformTypeIdentifiers: ['public.jpeg', 'public.png'],
        mimeTypes: ['image/jpeg', 'image/png'],
      ),
    ],
  );
  if (file == null) return null;
  if (await file.length() > 4 * 1024 * 1024) {
    throw ApiError('Choose an image no larger than 4 MB.');
  }
  final bytes = await file.readAsBytes();
  const png = [137, 80, 78, 71, 13, 10, 26, 10];
  if (bytes.length >= png.length &&
      List.generate(png.length, (i) => i).every((i) => bytes[i] == png[i])) {
    return (bytes: bytes, mimeType: 'image/png');
  }
  if (bytes.length >= 3 &&
      bytes[0] == 255 &&
      bytes[1] == 216 &&
      bytes[2] == 255) {
    return (bytes: bytes, mimeType: 'image/jpeg');
  }
  throw ApiError('Choose a readable JPEG or PNG image.');
}

class ApiPhoto extends StatefulWidget {
  const ApiPhoto(
    this.api,
    this.path, {
    required this.width,
    required this.height,
    this.icon = Icons.person_outline,
    this.circle = false,
    super.key,
  });

  final Api api;
  final String? path;
  final double width;
  final double height;
  final IconData icon;
  final bool circle;

  @override
  State<ApiPhoto> createState() => _ApiPhotoState();
}

class _ApiPhotoState extends State<ApiPhoto> {
  late Future<Uint8List>? bytes = _load();

  Future<Uint8List>? _load() =>
      widget.path == null ? null : widget.api.image(widget.path!);

  @override
  void didUpdateWidget(covariant ApiPhoto oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.path != widget.path || oldWidget.api != widget.api)
      bytes = _load();
  }

  @override
  Widget build(BuildContext context) => ClipRRect(
    borderRadius: BorderRadius.circular(widget.circle ? widget.height / 2 : 8),
    child: SizedBox(
      width: widget.width,
      height: widget.height,
      child: FutureBuilder<Uint8List>(
        future: bytes,
        builder: (context, snapshot) => snapshot.hasData
            ? Image.memory(
                snapshot.data!,
                fit: BoxFit.cover,
                gaplessPlayback: true,
              )
            : ColoredBox(
                color: Theme.of(context).colorScheme.surfaceContainerHighest,
                child: Center(child: Icon(widget.icon)),
              ),
      ),
    ),
  );
}
