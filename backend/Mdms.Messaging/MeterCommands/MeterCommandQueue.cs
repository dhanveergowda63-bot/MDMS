using System.Globalization;
using System.Text.Json;
using Mdms.Contracts.MeterCommands;
using RabbitMQ.Client;

namespace Mdms.Messaging.MeterCommands;

public static class MeterCommandQueue
{
    public static JsonSerializerOptions JsonOptions { get; } = JsonSerializerOptions.Web;

    public static Task<QueueDeclareOk> DeclareAsync(IChannel channel, string queueName, CancellationToken ct) =>
        channel.QueueDeclareAsync(queueName, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);

    internal static BasicProperties DeliveryProperties(int commandId) => new()
    {
        ContentType = "application/json",
        Persistent = true,
        MessageId = commandId.ToString(CultureInfo.InvariantCulture),
    };

    internal static byte[] Serialize(int commandId) =>
        JsonSerializer.SerializeToUtf8Bytes(new MeterCommandMessage(commandId), JsonOptions);
}
