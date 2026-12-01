using Mdms.Security.Authorization;
using Mdms.Security.Cors;
using Mdms.Security.CurrentUser;
using Mdms.Security.Http;
using Mdms.Security.Login;
using Mdms.Security.Passwords;
using Mdms.Security.Tokens;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Mdms.Security;

public static class SecurityServiceCollectionExtensions
{
    /// <summary>
    /// Registers password hashing, JWT issuing and validation, ICurrentUser, role policies and CORS.
    /// Fails at startup when the Jwt or Cors config is missing or invalid.
    /// </summary>
    public static IServiceCollection AddMdmsSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<CorsSettings>()
            .Bind(configuration.GetSection(CorsSettings.SectionName))
            .Validate(s => s.IsValid(), "Cors:AllowedOrigins must list exact http(s) origins, no wildcards or paths.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddSingleton<LoginLockoutPolicy>();
        services.AddRateLimiter(RateLimitPolicies.Configure);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                JwtOptions o = jwt.Value;
                // Keep "sub", "role" and "zoneId" as is instead of the long XML claim URIs.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = o.Issuer,
                    ValidateAudience = true,
                    ValidAudience = o.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = o.CreateSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    RequireSignedTokens = true,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = SecurityClaims.UserId,
                    RoleClaimType = SecurityClaims.Role,
                };
            });

        services.AddAuthorization(Policies.Configure);

        services.AddCors();
        services.AddOptions<CorsOptions>()
            .Configure<IOptions<CorsSettings>>((cors, settings) =>
                cors.AddPolicy(CorsSettings.PolicyName, p => p
                    .WithOrigins(settings.Value.AllowedOrigins)
                    .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
                    .WithHeaders("Authorization", "Content-Type")
                    .WithExposedHeaders("Content-Disposition")));

        return services;
    }

    /// <summary>
    /// Adds HSTS (outside Development), security headers, CORS, authentication, rate limiting and
    /// authorization in the right order. Call after UseRouting, before mapping endpoints.
    /// </summary>
    public static IApplicationBuilder UseMdmsSecurity(this IApplicationBuilder app)
    {
        if (!app.ApplicationServices.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            app.UseHsts();
        }
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseCors(CorsSettings.PolicyName);
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
        return app;
    }
}
