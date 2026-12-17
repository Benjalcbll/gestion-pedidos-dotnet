using System.Text.Json;
using GestionPedidos.Application.Interfaces;
using StackExchange.Redis;

namespace GestionPedidos.Infrastructure.Caching;

public class RedisCacheService(IConnectionMultiplexer redis) : ICacheService
{
    private readonly IDatabase _db = redis.GetDatabase();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var value = await _db.StringGetAsync(key);
        if (!value.HasValue)
            return default;

        return JsonSerializer.Deserialize<T>(value!, JsonOptions);
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan expiration, CancellationToken cancellationToken = default)
    {
        var serialized = JsonSerializer.Serialize(value, JsonOptions);
        await _db.StringSetAsync(key, serialized, expiration);
    }

    public async Task<long> IncrementVersionAsync(string versionKey, CancellationToken cancellationToken = default)
    {
        return await _db.StringIncrementAsync(versionKey);
    }

    public async Task<long> GetVersionAsync(string versionKey, CancellationToken cancellationToken = default)
    {
        var value = await _db.StringGetAsync(versionKey);
        return value.HasValue && long.TryParse(value, out var version) ? version : 1;
    }
}
