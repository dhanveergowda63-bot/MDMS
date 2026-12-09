using Mdms.Data;
using Mdms.Messaging.MeterCommands;
using Mdms.Worker.MeterCommands;

DotEnvFile.Load();
var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddMdmsData(builder.Configuration);
builder.Services.AddMeterCommandQueue(builder.Configuration);
builder.Services.AddOptions<RabbitMqOptions>()
    .Validate(o => !string.IsNullOrWhiteSpace(o.Username) && !string.IsNullOrEmpty(o.Password),
        "RabbitMQ credentials are required for the Worker.");
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IMeterCommandStore, MeterCommandStore>();
builder.Services.AddScoped<IMeterCommandHandler, MeterCommandHandlers>();
builder.Services.AddScoped<MeterCommandProcessor>();
builder.Services.AddHostedService<MeterCommandConsumer>();

await builder.Build().RunAsync();
