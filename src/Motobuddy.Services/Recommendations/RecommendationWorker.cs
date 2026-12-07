using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Motobuddy.Services.Database;

namespace Motobuddy.Services.Recommendations;

public sealed class RecommendationWorker(
    IServiceScopeFactory scopes, TimeProvider clock, ILogger<RecommendationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2), clock);
        do
        {
            try { await ProcessAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex) { logger.LogError(ex, "Could not process the recommendation training queue."); }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MotobuddyDbContext>();
        var now = clock.GetUtcNow().UtcDateTime;
        var expired = now.AddMinutes(-30);
        await db.RecommendationVersions.Where(x => x.Status == "Running" && x.StartedAt < expired)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Failed")
                .SetProperty(x => x.Failure, "Training did not finish within its allotted time.")
                .SetProperty(x => x.FinishedAt, now), ct);
        var id = await db.RecommendationVersions.Where(x => x.Status == "Queued").OrderBy(x => x.Id)
            .Select(x => (int?)x.Id).FirstOrDefaultAsync(ct);
        if (id == null) return;
        if (await db.RecommendationVersions.Where(x => x.Id == id && x.Status == "Queued")
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Running").SetProperty(x => x.StartedAt, now), ct) == 0)
            return;

        var result = new RecommendationVersion();
        try
        {
            await new RecommendationTraining(db).TrainAsync(result, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            await db.RecommendationVersions.Where(x => x.Id == id && x.Status == "Running")
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, "Queued")
                    .SetProperty(x => x.StartedAt, (DateTime?)null), CancellationToken.None);
            return;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Training recommendation version {VersionId} failed.", id);
            result.Status = "Failed";
            result.Failure = "The training engine failed. See the API log for details.";
        }

        var finished = clock.GetUtcNow().UtcDateTime;
        await db.RecommendationVersions.Where(x => x.Id == id && x.Status == "Running")
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, result.Status).SetProperty(x => x.Failure, result.Failure)
                .SetProperty(x => x.FinishedAt, finished).SetProperty(x => x.InteractionCount, result.InteractionCount)
                .SetProperty(x => x.TrainingPairs, result.TrainingPairs).SetProperty(x => x.EvaluationPairs, result.EvaluationPairs)
                .SetProperty(x => x.RiderCount, result.RiderCount).SetProperty(x => x.RouteCount, result.RouteCount)
                .SetProperty(x => x.Rmse, result.Rmse).SetProperty(x => x.Mae, result.Mae)
                .SetProperty(x => x.BaselineRmse, result.BaselineRmse).SetProperty(x => x.ModelData, result.ModelData)
                .SetProperty(x => x.RiderIdsJson, result.RiderIdsJson).SetProperty(x => x.RouteIdsJson, result.RouteIdsJson),
                CancellationToken.None);
    }
}
