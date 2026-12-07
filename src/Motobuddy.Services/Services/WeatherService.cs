using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Motobuddy.Model.Requests;
using Motobuddy.Model.Responses;

namespace Motobuddy.Services.Services;

public sealed class WeatherService(HttpClient client, TimeProvider clock)
{
    public async Task<WeatherForecast?> GetAsync(RoutePoint point, DateTime startsAt, CancellationToken ct)
    {
        if (startsAt < clock.GetUtcNow().UtcDateTime || startsAt >= clock.GetUtcNow().UtcDateTime.AddDays(7))
            return null;
        var day = startsAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var uri = FormattableString.Invariant(
            $"v1/forecast?latitude={point.Latitude:F4}&longitude={point.Longitude:F4}&hourly=temperature_2m,precipitation,wind_speed_10m&timezone=UTC&start_date={day}&end_date={day}");
        try
        {
            var result = await client.GetFromJsonAsync<JsonElement>(uri, ct);
            var hourly = result.GetProperty("hourly");
            var times = hourly.GetProperty("time");
            var hour = startsAt.ToString("yyyy-MM-dd'T'HH':00'", CultureInfo.InvariantCulture);
            for (var index = 0; index < times.GetArrayLength(); index++)
            {
                if (times[index].GetString() != hour) continue;
                if (!hourly.GetProperty("temperature_2m")[index].TryGetDouble(out var temperature)
                    || !hourly.GetProperty("precipitation")[index].TryGetDouble(out var precipitation)
                    || !hourly.GetProperty("wind_speed_10m")[index].TryGetDouble(out var wind)) return null;
                return new WeatherForecast("Open-Meteo", DateTime.SpecifyKind(startsAt.Date.AddHours(startsAt.Hour), DateTimeKind.Utc),
                    temperature, precipitation, wind);
            }
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException
            or KeyNotFoundException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return null;
        }
        return null;
    }
}
