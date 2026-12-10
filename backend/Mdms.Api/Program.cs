using Mdms.Messaging;
using Mdms.Messaging.MeterCommands;
using Mdms.Api.Features.Alerts;
using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Auth;
using Mdms.Api.Features.Bills;
using Mdms.Api.Features.Consumption;
using Mdms.Api.Features.Dashboards;
using Mdms.Api.Features.Imports;
using Mdms.Api.Features.Meters;
using Mdms.Api.Features.MeterCommands;
using Mdms.Api.Features.Notifications;
using Mdms.Api.Features.Payments;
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
if (!string.IsNullOrWhiteSpace(builder.Configuration["Email:Password"]))
    builder.Services.AddMdmsMessaging(builder.Configuration);
builder.Services.AddScoped<ZoneQueries>();
builder.Services.AddScoped<MeterQueries>();
builder.Services.AddScoped<BulkMeterCommandCommands>();
builder.Services.AddScoped<BulkMeterCommandQueries>();
builder.Services.AddScoped<MeterCommandDispatch>();
builder.Services.AddMeterCommandQueue(builder.Configuration);
builder.Services.AddHostedService<PendingMeterCommandPublisher>();
builder.Services.AddScoped<UserQueries>();
builder.Services.AddScoped<BillQueries>();
builder.Services.AddOptions<TariffOptions>()
    .Bind(builder.Configuration.GetSection(TariffOptions.SectionName))
    .Validate(t => t.IsValid(), "Tariff: check Slabs (ascending limits, last one without a limit), TaxRate and DueDay.")
    .ValidateOnStart();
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
builder.Services.AddScoped<TodayConsumptionQueries>();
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
builder.Services.Configure<PaymentGatewayOptions>(builder.Configuration.GetSection(PaymentGatewayOptions.SectionName));
builder.Services.AddSingleton<IPaymentGateway, MockPaymentGateway>();
builder.Services.AddScoped<PaymentCommands>();
builder.Services.AddScoped<PaymentQueries>();
builder.Services.AddScoped<ZoneCommands>();
builder.Services.AddScoped<ImportCommands>();
builder.Services.AddScoped<IUserSessionCheck, UserSessionCheck>();
builder.Services.AddScoped<BillGenerator>();
builder.Services.AddScoped<SeededBillRepricer>();
builder.Services.AddOptions<BillDueOptions>()
    .Bind(builder.Configuration.GetSection(BillDueOptions.SectionName))
    .Validate(o => o.IsValid(), "BillDueJob: IntervalMinutes 1-1440, ReminderDaysBefore 0-28.")
    .ValidateOnStart();
builder.Services.AddScoped<BillDueProcessor>();
builder.Services.AddHostedService<BillDueWorker>();
builder.Services.AddScoped<RetentionCleanup>();


var app = builder.Build();
// Which database this run talks to (host/db only), so local vs cloud is never a guess.
app.Logger.LogInformation("Database: {Database}",
    MdmsConnectionString.Describe(MdmsConnectionString.Normalize(builder.Configuration.GetConnectionString(DataServiceCollectionExtensions.ConnectionStringName)!)));
if (args.Contains(MigrateDatabase.Flag))
{
    await MigrateDatabase.RunAsync(app);
    return;
}
if(args.Contains("--seed"))
{
    await SeedDatabase.RunAsync(app);
    return;
}
if (args.Contains(GenerateBillsCli.Flag))
{
    Environment.ExitCode = await GenerateBillsCli.RunAsync(app, args);
    return;
}
if (args.Contains(RepriceSeededBillsCli.Flag))
{
    Environment.ExitCode = await RepriceSeededBillsCli.RunAsync(app);
    return;
}
if (args.Contains(ProcessDueBillsCli.Flag))
{
    Environment.ExitCode = await ProcessDueBillsCli.RunAsync(app);
    return;
}
if (args.Contains(RetentionCleanupCli.Flag))
{
    Environment.ExitCode = await RetentionCleanupCli.RunAsync(app, args);
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if(app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseMdmsSecurity();
app.MapControllers();

app.Run();
