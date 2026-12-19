using NotificationService;
using SupportShared.Messaging;

var builder = WebApplication.CreateBuilder(args);
var webClientOrigin = builder.Configuration["WebClientOrigin"] ?? "http://localhost:5100";

builder.Services.AddSignalR();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(webClientOrigin)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials()));
builder.Services.Configure<RabbitMqSettings>(
    builder.Configuration.GetSection(RabbitMqSettings.SectionName));
builder.Services.AddHostedService<TicketNotificationConsumer>();

var app = builder.Build();

app.UseCors();
app.MapHub<TicketHub>("/hubs/tickets");
app.MapGet("/health", () => TypedResults.Ok(new { status = "Healthy" }));

app.Run();
