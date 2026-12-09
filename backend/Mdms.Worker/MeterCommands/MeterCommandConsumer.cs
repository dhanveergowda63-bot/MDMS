using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Channels;
using Mdms.Contracts.MeterCommands;
using Mdms.Messaging.MeterCommands;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace Mdms.Worker.MeterCommands;

internal sealed class MeterCommandConsumer(
    IOptions<RabbitMqOptions> rabbitMq, IServiceScopeFactory scopes, TimeProvider clock, ILogger<MeterCommandConsumer> logger)
    : BackgroundService
{
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ProcessingPassTimeout = TimeSpan.FromSeconds(20);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Meter command Worker started.");
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ConsumeAsync(rabbitMq.Value, stoppingToken);
                    if (!stoppingToken.IsCancellationRequested)
                        logger.LogWarning("RabbitMQ command subscription ended. Reconnecting.");
                }
                catch (Exception ex) when (
                    ex is RabbitMQClientException or IOException or SocketException or TimeoutException or OperationCanceledException)
                {
                    if (!stoppingToken.IsCancellationRequested)
                        logger.LogWarning("RabbitMQ command connection or channel interrupted ({FailureType}). Reconnecting.", ex.GetType().Name);
                }

                await Task.Delay(ReconnectDelay, clock, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Channel disposal returns any unacknowledged delivery to RabbitMQ.
        }
        finally
        {
            logger.LogInformation("Meter command Worker stopped.");
        }
    }

    private async Task ConsumeAsync(RabbitMqOptions settings, CancellationToken ct)
    {
        using var session = CancellationTokenSource.CreateLinkedTokenSource(ct);
        await using var connection = await ConnectAsync(settings, session.Token);
        logger.LogInformation("Connected to RabbitMQ for meter commands.");

        await using var channel = await connection.CreateChannelAsync(cancellationToken: session.Token);
        var deliveries = Channel.CreateBounded<Delivery>(1);

        Task EndSessionAsync()
        {
            deliveries.Writer.TryComplete();
            return session.CancelAsync();
        }

        channel.ChannelShutdownAsync += (_, _) => EndSessionAsync();
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.UnregisteredAsync += (_, _) => EndSessionAsync();
        consumer.ReceivedAsync += (_, delivery) =>
        {
            // The client owns the delivery memory. Parse it before returning from the callback.
            var message = new Delivery(delivery.DeliveryTag, ReadCommandId(delivery.Body.Span));
            return deliveries.Writer.TryWrite(message) ? Task.CompletedTask : EndSessionAsync();
        };

        await MeterCommandQueue.DeclareAsync(channel, settings.QueueName, session.Token);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, session.Token);
        await channel.BasicConsumeAsync(settings.QueueName, autoAck: false, consumer, session.Token);
        logger.LogInformation("Registered meter command consumer on {Queue} with prefetch 1.", settings.QueueName);

        await foreach (var delivery in deliveries.Reader.ReadAllAsync(session.Token))
            await HandleDeliveryAsync(channel, delivery.Tag, delivery.CommandId, session.Token);
    }

    private async Task<IConnection> ConnectAsync(RabbitMqOptions settings, CancellationToken ct)
    {
        var connectTimeout = TimeSpan.FromSeconds(settings.ConnectTimeoutSeconds);
        var factory = new ConnectionFactory
        {
            HostName = settings.Host,
            Port = settings.Port,
            UserName = settings.Username!,
            Password = settings.Password!,
            VirtualHost = settings.VirtualHost,
            RequestedConnectionTimeout = connectTimeout,
            HandshakeContinuationTimeout = connectTimeout,
            ContinuationTimeout = TimeSpan.FromSeconds(settings.PublishTimeoutSeconds),
            AutomaticRecoveryEnabled = false,
            ClientProvidedName = "Mdms.Worker",
        };
        using var deadline = new CancellationTokenSource(connectTimeout, clock);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
        return await factory.CreateConnectionAsync(timeout.Token);
    }

    internal async Task HandleDeliveryAsync(IChannel channel, ulong tag, int? commandId, CancellationToken ct)
    {
        if (commandId is { } id)
            logger.LogInformation("Received meter command {CommandId} (delivery {DeliveryTag}).", id, tag);
        else
            logger.LogWarning("Rejecting malformed meter command delivery {DeliveryTag}.", tag);

        var decision = commandId is { } command
            ? await ProcessUntilSettledAsync(command, ct)
            : DeliveryDecision.Reject;

        ct.ThrowIfCancellationRequested();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(rabbitMq.Value.PublishTimeoutSeconds), clock);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
        if (decision == DeliveryDecision.Acknowledge)
        {
            await channel.BasicAckAsync(tag, multiple: false, timeout.Token);
            logger.LogInformation("Acknowledged meter command {CommandId} (delivery {DeliveryTag}).", commandId, tag);
        }
        else
        {
            await channel.BasicRejectAsync(tag, requeue: false, timeout.Token);
        }
    }

    private async Task<DeliveryDecision> ProcessUntilSettledAsync(int commandId, CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            using (var deadline = new CancellationTokenSource(ProcessingPassTimeout, clock))
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var processor = scope.ServiceProvider.GetRequiredService<MeterCommandProcessor>();
                    var decision = await processor.ProcessAsync(commandId, timeout.Token);
                    if (decision != DeliveryDecision.Retry) return decision;
                }
                catch (Exception ex) when (!ct.IsCancellationRequested &&
                    (MeterCommandStore.IsDatabaseFailure(ex) || ex is OperationCanceledException && deadline.IsCancellationRequested))
                {
                    logger.LogWarning("Meter command {CommandId} remains unacknowledged after a database or processing timeout ({FailureType}).",
                        commandId, ex.GetType().Name);
                }
            }

            // Keep this delivery unacknowledged during retries, including while waiting for a processing lease.
            await Task.Delay(RetryDelay, clock, ct);
        }
    }

    internal static int? ReadCommandId(ReadOnlySpan<byte> body)
    {
        if (body.Length > 1024) return null;
        try
        {
            int? id = JsonSerializer.Deserialize<MeterCommandMessage>(body, MeterCommandQueue.JsonOptions)?.MeterCommandId;
            return id is > 0 ? id : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private readonly record struct Delivery(ulong Tag, int? CommandId);
}
