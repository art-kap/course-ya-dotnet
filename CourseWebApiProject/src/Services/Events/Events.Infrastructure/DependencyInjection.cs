using Confluent.Kafka;
using Events.Application.Interfaces;
using Events.Infrastructure.Persistence;
using Events.Infrastructure.Persistence.Repositories;
using Events.Infrastructure.Services;
using Events.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Events.Infrastructure;

public static class DependencyInjection
{
    public static void AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

        services.AddScoped<IEventRepository, EventRepository>();

        ConfigureKafka(services, configuration);
        ConfigureRedis(services, configuration);
    }

    private static void ConfigureKafka(IServiceCollection services, IConfiguration configuration)
    {
        var bootstrapServers = configuration["Kafka:BootstrapServers"] ?? throw new InvalidOperationException("Configuration string 'Kafka:BootstrapServers' not found.");
        var consumerGroup = configuration["Kafka:ConsumerGroup"] ?? throw new InvalidOperationException("Configuration string 'Kafka:ConsumerGroup' not found.");
        var consumerConfig = new ConsumerConfig 
        { 
            BootstrapServers = bootstrapServers,
            GroupId = consumerGroup,
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false 
        };
        var consumer = new ConsumerBuilder<string, string>(consumerConfig).Build();
        services.AddSingleton(consumer);

        services.AddHostedService(sp => new KafkaTopicCreator(bootstrapServers, sp.GetRequiredService<ILogger<KafkaTopicCreator>>()));
        services.AddHostedService<BookingConfirmedConsumer>();
    }

    private static void ConfigureRedis(IServiceCollection services, IConfiguration configuration)
    {
        const string sectionName = "Redis";
        var cacheSection = configuration.GetSection(sectionName);

        if (!cacheSection.Exists())
            throw new InvalidOperationException($"Секция '{sectionName}' не найдена в конфигурации.");

        var connectionString = cacheSection[nameof(CacheSettings.ConnectionString)];

        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException($"ConnectionString не задан в секции '{sectionName}'.");

        var defaultTtlMinutes = int.TryParse(cacheSection[nameof(CacheSettings.DefaultTtlMinutes)], out var ttl)
            ? ttl
            : 1;

        var cacheSettings = new CacheSettings
        {
            ConnectionString = connectionString,
            DefaultTtlMinutes = defaultTtlMinutes
        };

        services.AddSingleton(Options.Create(cacheSettings));

        var options = ConfigurationOptions.Parse(cacheSettings.ConnectionString);
        options.AbortOnConnectFail = false;

        services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(options));
        services.AddSingleton<ICacheService, RedisCacheService>();
    }
}
