using Events.Application.Interfaces;
using Events.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using System.Text.Json;

namespace Events.Infrastructure.Services;

public class RedisCacheService(IConnectionMultiplexer multiplexer,
    IOptions<CacheSettings> cacheOptions, ILogger<RedisCacheService> logger) : ICacheService
{
    private readonly IDatabase _db = multiplexer.GetDatabase();
    private readonly ILogger _logger = logger;
    private readonly IOptions<CacheSettings> _cacheOptions = cacheOptions;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        try
        {
            var value = await _db.StringGetAsync(key);

            if (!value.HasValue)
            {
                return default;
            }

            return JsonSerializer.Deserialize<T>(value.ToString(), JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Ошибка чтения из Redis по ключу {key}.");
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        try
        {
            var payload = JsonSerializer.Serialize(value, JsonOptions);
            var expiry = expiration ?? TimeSpan.FromMinutes(_cacheOptions.Value.DefaultTtlMinutes);
            await _db.StringSetAsync(key, payload, expiry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Ошибка записи в Redis по ключу {key}.");
        }
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        try
        {
            await _db.KeyDeleteAsync(key);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Ошибка удаления ключа {key} из Redis.");
        }
    }
}
