using AssignmentWorker;
using SupportShared.Messaging;
using SupportShared.Persistence;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSupportDatabase(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.Configure<RabbitMqSettings>(
    builder.Configuration.GetSection(RabbitMqSettings.SectionName));
builder.Services.AddSingleton<IMessagePublisher, RabbitMqMessagePublisher>();
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
await host.RunAsync();
