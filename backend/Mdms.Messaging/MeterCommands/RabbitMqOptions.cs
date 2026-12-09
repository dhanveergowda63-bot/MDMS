using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Mdms.Messaging.MeterCommands;

public sealed class RabbitMqOptions
{
    public const string SectionName = "RabbitMq";

    [Required]
    public string Host { get; set; } = "localhost";

    [Range(1, 65535)]
    public int Port { get; set; } = 5672;

    public string? Username { get; set; }
    public string? Password { get; set; }

    [Required]
    public string VirtualHost { get; set; } = "/";

    [Required]
    public string QueueName { get; set; } = "mdms.meter-commands";

    [Range(1, 60)]
    public int ConnectTimeoutSeconds { get; set; } = 5;

    [Range(1, 60)]
    public int PublishTimeoutSeconds { get; set; } = 5;
}

public static class MeterCommandMessagingServiceCollectionExtensions
{
    public static IServiceCollection AddMeterCommandQueue(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RabbitMqOptions>()
            .Bind(configuration.GetSection(RabbitMqOptions.SectionName))
            .PostConfigure(o =>
            {
                o.Username ??= configuration["RABBITMQ_USER"] ?? "mdms";
                o.Password ??= configuration["RABBITMQ_PASSWORD"];
            })
            .ValidateDataAnnotations()
            .Validate(o => System.Text.Encoding.UTF8.GetByteCount(o.QueueName) <= 255 &&
                !o.QueueName.StartsWith("amq.", StringComparison.Ordinal), "RabbitMq:QueueName must be a valid application queue name.")
            .ValidateOnStart();
        services.AddSingleton<IMeterCommandPublisher, RabbitMqMeterCommandPublisher>();
        return services;
    }
}
