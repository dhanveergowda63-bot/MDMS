using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace Mdms.Messaging.MeterCommands;

public interface IMeterCommandPublisher
{
    /// <summary>True only when the broker confirmed routing and delivery to the command queue.</summary>
    Task<bool> TryPublishAsync(int commandId, CancellationToken ct);
}

internal sealed class RabbitMqMeterCommandPublisher(
    IOptions<RabbitMqOptions> options, ILogger<RabbitMqMeterCommandPublisher> logger) : IMeterCommandPublisher, IAsyncDisposable
{
    private readonly RabbitMqOptions _settings = options.Value;
    private readonly SemaphoreSlim _channelGate = new(1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task<bool> TryPublishAsync(int commandId, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(_settings.PublishTimeoutSeconds));

        if (string.IsNullOrEmpty(_settings.Password) || string.IsNullOrWhiteSpace(_settings.Username))
        {
            logger.LogWarning("RabbitMQ credentials are missing. Meter command {CommandId} remains eligible for retry.", commandId);
            return false;
        }

        bool acquired = false;
        try
        {
            await _channelGate.WaitAsync(timeout.Token);
            acquired = true;
            var channel = await GetChannelAsync(timeout.Token);
            await channel.BasicPublishAsync(string.Empty, _settings.QueueName, mandatory: true,
                MeterCommandQueue.DeliveryProperties(commandId), MeterCommandQueue.Serialize(commandId), timeout.Token);
            return true;
        }
        catch (Exception ex) when (ex is RabbitMQClientException or IOException or SocketException or TimeoutException or OperationCanceledException)
        {
            if (acquired)
                await CloseAsync();
            ct.ThrowIfCancellationRequested();
            logger.LogWarning("RabbitMQ did not confirm meter command {CommandId} on queue {Queue} ({FailureType}).",
                commandId, _settings.QueueName, ex.GetType().Name);
            return false;
        }
        finally
        {
            if (acquired) _channelGate.Release();
        }
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true }) return _channel;

        if (_connection is not { IsOpen: true })
        {
            await CloseAsync();
            var connectTimeout = TimeSpan.FromSeconds(_settings.ConnectTimeoutSeconds);
            var factory = new ConnectionFactory
            {
                HostName = _settings.Host,
                Port = _settings.Port,
                UserName = _settings.Username!,
                Password = _settings.Password!,
                VirtualHost = _settings.VirtualHost,
                RequestedConnectionTimeout = connectTimeout,
                HandshakeContinuationTimeout = connectTimeout,
                ContinuationTimeout = TimeSpan.FromSeconds(_settings.PublishTimeoutSeconds),
                AutomaticRecoveryEnabled = false,
            };
            _connection = await factory.CreateConnectionAsync(ct);
        }

        if (_channel is not null) await _channel.DisposeAsync();
        _channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), ct);
        await MeterCommandQueue.DeclareAsync(_channel, _settings.QueueName, ct);
        return _channel;
    }

    private async Task CloseAsync()
    {
        if (_connection is not null)
        {
            await _connection.AbortAsync(TimeSpan.FromSeconds(5));
            if (_channel is not null) await _channel.DisposeAsync();
            await _connection.DisposeAsync();
        }
        _channel = null;
        _connection = null;
    }

    public async ValueTask DisposeAsync()
    {
        await _channelGate.WaitAsync();
        try
        {
            await CloseAsync();
        }
        finally
        {
            _channelGate.Dispose();
        }
    }
}
