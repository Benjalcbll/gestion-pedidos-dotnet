using GestionPedidos.Application;
using GestionPedidos.Infrastructure;
using GestionPedidos.Infrastructure.Persistence;
using GestionPedidos.WebApi.Components;
using GestionPedidos.WebApi.Middlewares;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// 1. Configurar Logging estructurado con Serilog
builder.Host.UseSerilog((context, configuration) =>
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}"));

// 2. Registrar capas de negocio e infraestructura
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// 3. Configurar Web API, Swagger y manejo global de excepciones
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new() { Title = "Gestión de Pedidos API", Version = "v1" });
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// 4. Configurar Blazor Server + HttpClient apuntando a la propia API
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddHttpClient("PedidosApi", (sp, client) =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var baseUrl = configuration["ApiBaseUrl"] ?? "http://localhost:5000";
    client.BaseAddress = new Uri(baseUrl);
});

// 5. Configurar Health Checks (Oracle, Redis, RabbitMQ)
var oracleConn = builder.Configuration.GetConnectionString("OracleConnection")!;
var redisConn = builder.Configuration.GetConnectionString("RedisConnection")!;
var rabbitHost = builder.Configuration["RabbitMq:Host"] ?? "localhost";
var rabbitUser = builder.Configuration["RabbitMq:Username"] ?? "guest";
var rabbitPass = builder.Configuration["RabbitMq:Password"] ?? "guest";
var rabbitUri = $"amqp://{rabbitUser}:{rabbitPass}@{rabbitHost}:5672";

builder.Services.AddHealthChecks()
    .AddOracle(oracleConn, name: "oracle-db", tags: ["db", "oracle"])
    .AddRedis(redisConn, name: "redis-cache", tags: ["cache", "redis"])
    .AddRabbitMQ(rabbitConnectionString: rabbitUri, name: "rabbitmq-broker", tags: ["messaging", "rabbitmq"]);

var app = builder.Build();

// 6. Asegurar creación de tablas en Oracle al iniciar (ideal para entorno de prueba)
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var exists = await dbContext.Database.CanConnectAsync();
    if (!exists)
    {
        await dbContext.Database.EnsureCreatedAsync();
    }
}

// 7. Pipeline HTTP
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseStaticFiles();
app.UseAntiforgery();

app.MapControllers();

// Endpoint /health con respuesta JSON detallada por cada dependencia
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var response = new
        {
            status = report.Status.ToString(),
            totalDuration = report.TotalDuration.TotalMilliseconds + "ms",
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                duration = e.Value.Duration.TotalMilliseconds + "ms",
                error = e.Value.Exception?.Message
            })
        };
        await context.Response.WriteAsJsonAsync(response);
    }
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

// Forzar puerto HTTP 5000 consistente para el HttpClient interno de Blazor
app.Run("http://0.0.0.0:5000");
