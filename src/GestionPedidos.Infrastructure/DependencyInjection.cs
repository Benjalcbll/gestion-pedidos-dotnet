using GestionPedidos.Application.Interfaces;
using GestionPedidos.Domain.Repositories;
using GestionPedidos.Infrastructure.Caching;
using GestionPedidos.Infrastructure.Messaging;
using GestionPedidos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace GestionPedidos.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // 1. Persistencia Oracle
        var oracleConnection = configuration.GetConnectionString("OracleConnection")
            ?? throw new InvalidOperationException("La cadena de conexión 'OracleConnection' no está configurada.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseOracle(oracleConnection));

        services.AddScoped<IPedidoRepository, PedidoRepository>();

        // 2. Caché Redis
        var redisConnection = configuration.GetConnectionString("RedisConnection") ?? "localhost:6379";
        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnection));
        services.AddSingleton<ICacheService, RedisCacheService>();

        // 3. Mensajería RabbitMQ
        services.Configure<RabbitMqSettings>(configuration.GetSection("RabbitMq"));
        services.AddSingleton<IEventPublisher, RabbitMqPublisher>();
        services.AddHostedService<OrderCreatedConsumer>();

        return services;
    }
}
