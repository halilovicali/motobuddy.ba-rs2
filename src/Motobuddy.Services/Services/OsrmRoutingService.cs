using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;

namespace Motobuddy.Services.Services;

public sealed class OsrmRoutingService(HttpClient client, OsrmDemoRateLimit demoRateLimit)
{
    public async Task<PlannedPath> PlanAsync(RoutePoint[] points, CancellationToken ct)
    {
        if (points.Any(x => x is null || !double.IsFinite(x.Latitude) || !double.IsFinite(x.Longitude))
            || points.Distinct().Count() < 2)
            throw ServiceException.Invalid("Provide at least two distinct waypoints.");

        if (client.BaseAddress is null)
            throw new ServiceException(503, "Route planning requires an OSRM provider.");

        var coordinates = string.Join(';', points.Select(p =>
            string.Create(CultureInfo.InvariantCulture, $"{p.Longitude:F6},{p.Latitude:F6}")));
        try
        {
            if (client.BaseAddress.Host == "routing.openstreetmap.de")
                await demoRateLimit.WaitAsync(ct);
            using var response = await client.GetAsync(
                $"route/v1/driving/{coordinates}?overview=full&geometries=geojson&steps=false&generate_hints=false", ct);
            var result = await response.Content.ReadFromJsonAsync<OsrmResult>(cancellationToken: ct);
            if (result?.Code is "NoRoute" or "NoSegment")
                throw ServiceException.Invalid("The routing service could not connect these waypoints by road.");

            var route = result?.Routes?.FirstOrDefault();
            if (!response.IsSuccessStatusCode || result?.Code != "Ok" || route is null
                || !double.IsFinite(route.Distance) || route.Distance <= 0
                || !double.IsFinite(route.Duration) || route.Duration <= 0
                || route.Geometry?.Coordinates is not { Length: >= 2 and <= 100000 } line
                || line.Any(x => x is null || x.Length < 2
                    || x[0] is < -180 or > 180 || x[1] is < -90 or > 90))
                throw new ServiceException(502, "The routing service returned an invalid path.");

            return new(points, line.Select(x => new RoutePoint(x[1], x[0])).ToArray(), route.Distance, route.Duration);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
            || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new ServiceException(502, "The routing service is temporarily unavailable.");
        }
    }

    private sealed record OsrmResult(string Code, OsrmRoute[]? Routes);
    private sealed record OsrmRoute(double Distance, double Duration, OsrmGeometry? Geometry);
    private sealed record OsrmGeometry(double[][]? Coordinates);
}

public sealed class OsrmDemoRateLimit(TimeProvider clock) : IDisposable
{
    private readonly SemaphoreSlim turn = new(1);
    private long? previousRequest;

    internal async Task WaitAsync(CancellationToken ct)
    {
        await turn.WaitAsync(ct);
        try
        {
            if (previousRequest is long start)
            {
                var remaining = TimeSpan.FromSeconds(1) - clock.GetElapsedTime(start);
                if (remaining > TimeSpan.Zero) await Task.Delay(remaining, clock, ct);
            }
            previousRequest = clock.GetTimestamp();
        }
        finally { turn.Release(); }
    }

    public void Dispose() => turn.Dispose();
}
