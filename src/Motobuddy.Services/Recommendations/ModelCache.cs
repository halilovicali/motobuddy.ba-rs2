using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Recommendations;

public sealed class ModelCache(ILogger<ModelCache> logger)
{
    private readonly SemaphoreSlim gate = new(1);
    private int? cachedId;
    private MatrixModel? cached;

    internal async Task<MatrixModel?> GetAsync(MotobuddyDbContext db, int id, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (cachedId == id) return cached;
            var version = await db.RecommendationVersions.AsNoTracking().Where(x => x.Id == id && x.Status == "Validated")
                .Select(x => new { x.ModelData, x.RiderIdsJson, x.RouteIdsJson }).SingleOrDefaultAsync(ct);
            if (version?.ModelData == null || version.RiderIdsJson == null || version.RouteIdsJson == null) return null;
            cached = null;
            try
            {
                cached = MatrixModel.Load(version.ModelData, JsonSerializer.Deserialize<HashSet<int>>(version.RiderIdsJson)!,
                    JsonSerializer.Deserialize<HashSet<int>>(version.RouteIdsJson)!);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not load active recommendation model {VersionId}.", id);
            }
            cachedId = id;
            return cached;
        }
        finally { gate.Release(); }
    }
}
