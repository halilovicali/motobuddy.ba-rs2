using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace Motobuddy.Services.Recommendations;

public static class TrainingQueue
{
    public const string Name = "motobuddy.recommendation-training";

    public static ConnectionFactory Configure(IConfiguration config) => new()
    {
        HostName = config["RabbitMq:Host"] ?? throw new InvalidOperationException("Configure RabbitMq:Host."),
        Port = config.GetValue<int?>("RabbitMq:Port") ?? AmqpTcpEndpoint.UseDefaultPort,
        UserName = config["RabbitMq:Username"] ?? throw new InvalidOperationException("Configure RabbitMq:Username."),
        Password = config["RabbitMq:Password"] ?? throw new InvalidOperationException("Configure RabbitMq:Password."),
        AutomaticRecoveryEnabled = false
    };

    public static Task<QueueDeclareOk> DeclareAsync(IChannel channel, CancellationToken ct) =>
        channel.QueueDeclareAsync(Name, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
}

public sealed class TrainingDispatcher(
    ConnectionFactory broker, IServiceScopeFactory scopes, ILogger<TrainingDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var connection = await broker.CreateConnectionAsync(ct);
                await using var channel = await connection.CreateChannelAsync(new(true, true), ct);
                await TrainingQueue.DeclareAsync(channel, ct);
                int? lastPublished = null;
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
                do
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var job = scope.ServiceProvider.GetRequiredService<RecommendationJob>();
                    var queued = await job.FindQueuedAsync(ct);
                    if (queued is int id && id != lastPublished)
                    {
                        var payload = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(id);
                        await channel.BasicPublishAsync("", TrainingQueue.Name, mandatory: true,
                            new BasicProperties { Persistent = true }, payload, ct);
                        logger.LogInformation("Published recommendation training job {VersionId}.", id);
                    }
                    lastPublished = queued;
                }
                while (channel.IsOpen && await timer.WaitForNextTickAsync(ct));
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not publish queued recommendation training. Retrying.");
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
    }
}
