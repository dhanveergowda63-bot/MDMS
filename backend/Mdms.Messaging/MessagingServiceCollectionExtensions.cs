using Mdms.Messaging.Email;
using Mdms.Messaging.PasswordReset;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Mdms.Messaging;

public static class MessagingServiceCollectionExtensions
{

    /// Registers IEmailSender. Fails at startup when the Email config is missing or invalid.

    public static IServiceCollection AddMdmsMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<EmailOptions>()
            .Bind(configuration.GetSection(EmailOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        // One shared instance is safe: each email opens its own SMTP connection.
        services.AddSingleton<IEmailSender, MailKitEmailSender>();

        
        // Scoped, like MdmsDbContext: one instance per web request.
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<PasswordResetService>();

        return services;
    }
}