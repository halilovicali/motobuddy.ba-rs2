using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;

namespace Motobuddy.Services.Services;

public static class GpxService
{
    public static GpxPreview Parse(string gpx)
    {
        try
        {
            using var reader = XmlReader.Create(new StringReader(gpx), new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 2_000_000
            });
            var root = XDocument.Load(reader).Root;
            if (root is null || root.Name.LocalName != "gpx"
                || root.Name.NamespaceName is not ("http://www.topografix.com/GPX/1/1" or "http://www.topografix.com/GPX/1/0" or ""))
                throw ServiceException.Invalid("Choose a GPX route or track.");
            var ns = root.Name.Namespace;
            var entries = root.Elements().Where(x => x.Name == ns + "trk" || x.Name == ns + "rte").ToArray();
            if (entries.Length != 1)
                throw ServiceException.Invalid("Import one route or track at a time.");
            var entry = entries[0];
            var isTrack = entry.Name == ns + "trk";
            var segments = entry.Elements(ns + "trkseg").ToArray();
            if (isTrack && segments.Length != 1)
                throw ServiceException.Invalid("Import a track with one continuous segment.");

            var source = (isTrack ? segments[0].Elements(ns + "trkpt") : entry.Elements(ns + "rtept")).ToArray();
            if (source.Length is < 2 or > 20000)
                throw ServiceException.Invalid("The GPX file must contain between 2 and 20,000 points.");
            var geometry = source.Select(x => new RoutePoint(Coordinate(x, "lat", 90), Coordinate(x, "lon", 180))).ToArray();
            var distance = geometry.Zip(geometry.Skip(1), Distance).Sum();
            if (distance <= 0)
                throw ServiceException.Invalid("The GPX path must contain distinct points.");
            var waypoints = new[] { geometry[0], geometry[geometry.Length / 2], geometry[^1] }.Distinct().ToArray();
            if (waypoints.Length < 2)
                waypoints = [geometry[0], geometry.First(x => x != geometry[0]), geometry[^1]];
            var seconds = distance / 12.5;
            if (DateTimeOffset.TryParse((string?)source[0].Element(ns + "time"), CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var first)
                && DateTimeOffset.TryParse((string?)source[^1].Element(ns + "time"), CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var last)
                && last > first)
                seconds = (last - first).TotalSeconds;
            var name = (string?)entry.Element(ns + "name");
            return new(name is { Length: > 100 } ? name[..100] : name, new PlannedPath(waypoints, geometry, distance, seconds));
        }
        catch (XmlException)
        {
            throw ServiceException.Invalid("The GPX file contains invalid or unsupported XML.");
        }
    }

    public static byte[] Export(string name, PlannedPath path)
    {
        XNamespace ns = "http://www.topografix.com/GPX/1/1";
        var document = new XDocument(new XElement(ns + "gpx",
            new XAttribute("version", "1.1"), new XAttribute("creator", "motobuddy.ba"),
            new XElement(ns + "trk", new XElement(ns + "name", name),
                new XElement(ns + "trkseg", path.Geometry.Select(point => new XElement(ns + "trkpt",
                    new XAttribute("lat", point.Latitude), new XAttribute("lon", point.Longitude)))))));
        return Encoding.UTF8.GetBytes(document.ToString(SaveOptions.DisableFormatting));
    }

    private static double Coordinate(XElement point, string key, double limit) =>
        double.TryParse((string?)point.Attribute(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && double.IsFinite(value) && Math.Abs(value) <= limit
            ? value : throw ServiceException.Invalid("The GPX file contains an invalid coordinate.");

    private static double Distance(RoutePoint first, RoutePoint last)
    {
        const double radians = Math.PI / 180;
        var a = Math.Pow(Math.Sin((last.Latitude - first.Latitude) * radians / 2), 2)
            + Math.Cos(first.Latitude * radians) * Math.Cos(last.Latitude * radians)
            * Math.Pow(Math.Sin((last.Longitude - first.Longitude) * radians / 2), 2);
        return 2 * 6_371_000 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
    }
}
