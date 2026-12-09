using System.Security.Claims;
using Mdms.Security.Authentication;
using Mdms.Security.Authorization;
using Mdms.Security.Cors;
using Mdms.Security.CurrentUser;
using Mdms.Security.Http;
using Mdms.Security.Login;
using Mdms.Security.Passwords;
using Mdms.Security.Tokens;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Mdms.Security;

public static class SecurityServiceCollectionExtensions
{
    public const string RequireAuthenticationKey = "Security:RequireAuthentication";
    /// <summary>
    /// Registers password hashing, JWT issuing and validation, ICurrentUser, role policies and CORS.
    /// Fails at startup when the Jwt or Cors config is missing or invalid.
    /// </summary>
    
    public static IServiceCollection AddMdmsSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        bool requireAuth = configuration.GetValue(RequireAuthenticationKey, true);

        // Without authentication there is no signing key yet, so only validate when it is on.
        var jwtOptions = services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName));
        if (requireAuth)
        {
            jwtOptions.ValidateDataAnnotations().ValidateOnStart();
        }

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

        if(requireAuth)
        {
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
                    bearer.Events = new JwtBearerEvents
                    {
                        OnTokenValidated = async context =>
                        {
                            string? subValue = context.Principal?.FindFirstValue(SecurityClaims.UserId);
                            string? iatValue = context.Principal?.FindFirstValue("iat");
                            if (!int.TryParse(subValue, out int sub) ||
                                !long.TryParse(iatValue, out long iat))
                            {
                                context.Fail("Invalid token claims.");
                                return ;
                            }


                            DateTimeOffset issuedAt;

                            try
                            {
                                issuedAt = DateTimeOffset.FromUnixTimeSeconds(iat);
                            }
                            catch (ArgumentOutOfRangeException)
                            {
                                context.Fail("Invalid token claims.");
                                return;
                            }

                            var check = context.HttpContext.RequestServices.GetRequiredService<IUserSessionCheck>();
                            if (!await check.IsValidAsync(sub, issuedAt, context.HttpContext.RequestAborted))
                            {
                                context.Fail("The session is no longer valid.");
                            }

                            return ;
                        },
                    };
                });
        }
        else
        {
            services.AddAuthentication();
        }

        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, SimulatorApiKeyHandler>(SimulatorApiKeyHandler.SchemeName, null);
        services.AddAuthorization(options => Policies.Configure(options, requireAuth));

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
        var env = app.ApplicationServices.GetRequiredService<IHostEnvironment>();
        var configuration = app.ApplicationServices.GetRequiredService<IConfiguration>();

        if (!configuration.GetValue(RequireAuthenticationKey, true))
        {
            if(!env.IsDevelopment())
            {
                throw new InvalidOperationException(
                $"{RequireAuthenticationKey}=false is only allowed in Development.");
            }
            app.ApplicationServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("Mdms.Security")
                .LogWarning("Authentication is OFF (Phase 1 preview). Every endpoint is public.");
        }
        
        if(!env.IsDevelopment())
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
