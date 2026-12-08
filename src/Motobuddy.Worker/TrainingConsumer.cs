using System.Text.Json;
using Motobuddy.Services.Recommendations;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Motobuddy.Worker;

public sealed class TrainingConsumer(
    ConnectionFactory broker, IServiceScopeFactory scopes, ILogger<TrainingConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var connection = await broker.CreateConnectionAsync(ct);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
                var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                channel.ChannelShutdownAsync += (_, _) =>
                {
                    closed.TrySetResult();
                    return Task.CompletedTask;
                };
                await TrainingQueue.DeclareAsync(channel, ct);
                await channel.BasicQosAsync(0, 1, global: false, ct);
                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (_, delivery) => ConsumeAsync(channel, delivery, ct);
                await channel.BasicConsumeAsync(TrainingQueue.Name, autoAck: false, consumer, ct);
                logger.LogInformation("Listening for recommendation training jobs.");
                await closed.Task.WaitAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                logger.LogError(ex, "Recommendation worker lost its broker connection. Retrying.");
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
    }

    private async Task ConsumeAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken ct)
    {
        int id;
        try
        {
            id = JsonSerializer.Deserialize<int>(delivery.Body.Span);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Rejected a malformed recommendation training job.");
            await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, ct);
            return;
        }

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<RecommendationJob>().RunAsync(id, ct);
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, ct);
                return;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex)
            {
                logger.LogError(ex, "Recommendation job {VersionId} failed on delivery attempt {Attempt}.", id, attempt + 1);
                if (!channel.IsOpen)
                    return;
                if (attempt == 4)
                {
                    await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, ct);
                    return;
                }
                await Task.Delay(TimeSpan.FromSeconds(1 << attempt), ct);
            }
        }
    }
}
