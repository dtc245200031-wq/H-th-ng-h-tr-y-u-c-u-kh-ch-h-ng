using System.Text.Json.Serialization;
using SupportApi;
using SupportApi.Middleware;
using SupportApi.Services;
using SupportShared.Messaging;
using SupportShared.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSupportDatabase(
    builder.Configuration,
    builder.Environment.ContentRootPath);
builder.Services.Configure<RabbitMqSettings>(
    builder.Configuration.GetSection(RabbitMqSettings.SectionName));
builder.Services.AddSingleton<IMessagePublisher, RabbitMqMessagePublisher>();
builder.Services.AddScoped<ITicketService, TicketService>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapOpenApi();
app.MapGet("/health", () => TypedResults.Ok(new { status = "Healthy" }))
    .WithSummary("Check API health");
app.MapGet("/client-config", (IConfiguration configuration) =>
    TypedResults.Ok(new
    {
        notificationServiceUrl =
            configuration["NotificationServiceUrl"] ?? "http://localhost:5200"
    }))
    .WithSummary("Get client connection settings");
app.MapTicketEndpoints();

await using (var scope = app.Services.CreateAsyncScope())
{
    var database = scope.ServiceProvider.GetRequiredService<SupportDbContext>();
    await database.Database.EnsureCreatedAsync();
}

app.Run();
