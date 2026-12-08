using Mdms.Messaging;
using Mdms.Api.Features.Alerts;
using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Auth;
using Mdms.Api.Features.Bills;
using Mdms.Api.Features.Consumption;
using Mdms.Api.Features.Dashboards;
using Mdms.Api.Features.Imports;
using Mdms.Api.Features.Meters;
using Mdms.Api.Features.Notifications;
using Mdms.Api.Features.Profile;
using Mdms.Api.Features.Readings;
using Mdms.Api.Features.Settings;
using Mdms.Api.Features.Users;
using Mdms.Api.Features.Zones;
using Mdms.Data;
using Mdms.Security;
using Scalar.AspNetCore;
using Mdms.Security.CurrentUser;

// Before the builder: .env values become env vars, which override appsettings and user-secrets.
DotEnvFile.Load();
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddMdmsData(builder.Configuration);
builder.Services.AddMdmsSecurity(builder.Configuration);
// Email is optional on a teammate's machine: without Email:Password the API still
// starts, and only the forgot/reset endpoints answer 503.
if (!string.IsNullOrWhiteSpace(builder.Configuration["Email:Password"]))
    builder.Services.AddMdmsMessaging(builder.Configuration);
builder.Services.AddScoped<ZoneQueries>();
builder.Services.AddScoped<MeterQueries>();
builder.Services.AddScoped<UserQueries>();
builder.Services.AddScoped<BillQueries>();
builder.Services.AddScoped<AlertQueries>();
builder.Services.AddScoped<AlertCommands>();
builder.Services.AddOptions<HighConsumptionOptions>()
    .BindConfiguration(HighConsumptionOptions.SectionName)
    .ValidateDataAnnotations()
    .Validate(settings => settings.LowConsumptionBoundaryGapSeconds <= settings.LowConsumptionMaxGapSeconds,
        "Set the low-consumption boundary gap at or below the maximum gap.")
    .Validate(settings => settings.ReadingIntervalToleranceSeconds < settings.MinimumReadingIntervalSeconds,
        "Set the reading interval tolerance below the minimum reading interval.")
    .ValidateOnStart();
builder.Services.AddSingleton<HighConsumptionWorkQueue>();
builder.Services.AddScoped<AutomaticAlertWriter>();
builder.Services.AddScoped<HighConsumptionEvaluator>();
builder.Services.AddScoped<AbnormalReadingEvaluator>();
builder.Services.AddScoped<ScheduledAlertEvaluator>();
builder.Services.AddHostedService<HighConsumptionWorker>();
builder.Services.AddScoped<NotificationQueries>();
builder.Services.AddScoped<AuditLogQueries>();
builder.Services.AddScoped<SettingsQueries>();
builder.Services.AddScoped<SettingsCommands>();
builder.Services.AddScoped<UserCommands>();
builder.Services.AddScoped<ReadingQueries>();
builder.Services.AddScoped<ReadingCommands>();
builder.Services.AddScoped<SimulatorMeterQueries>();
builder.Services.AddScoped<ConsumptionQueries>();
builder.Services.AddScoped<DashboardQueries>();
builder.Services.AddScoped<AuditWriter>();
builder.Services.AddScoped<LoginCommands>();
builder.Services.AddScoped<RefreshTokenCommands>();
builder.Services.AddScoped<SessionPolicy>();
builder.Services.AddScoped<MeterCommands>();
builder.Services.AddScoped<UserManagementCommands>();
builder.Services.AddScoped<ProfileCommands>();
builder.Services.AddScoped<NotificationCommands>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddSingleton<AutomaticAlertNotifications>();
builder.Services.AddScoped<ZoneCommands>();
builder.Services.AddScoped<ImportCommands>();
builder.Services.AddScoped<IUserSessionCheck, UserSessionCheck>();

var app = builder.Build();
// Which database this run talks to (host/db only), so local vs cloud is never a guess.
app.Logger.LogInformation("Database: {Database}",
    MdmsConnectionString.Describe(MdmsConnectionString.Normalize(builder.Configuration.GetConnectionString(DataServiceCollectionExtensions.ConnectionStringName)!)));
if(args.Contains("--seed"))
{
    await SeedDatabase.RunAsync(app);
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if(app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseMdmsSecurity();
app.MapControllers();

app.Run();
