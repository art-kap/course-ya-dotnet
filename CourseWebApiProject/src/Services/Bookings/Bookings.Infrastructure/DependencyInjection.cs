using Bookings.Application.Interfaces;
using Bookings.Infrastructure.Persistence;
using Bookings.Infrastructure.Persistence.Repositories;
using Bookings.Infrastructure.Services;
using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Bookings.Infrastructure;

public static class DependencyInjection
{
    public static void AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddHostedService<BookingBackgroundService>();

        ConfigureKafka(services, configuration);
    }

    private static void ConfigureKafka(IServiceCollection services, IConfiguration configuration)
    {
        var kafkaConfig = configuration["Kafka:BootstrapServers"] ?? throw new InvalidOperationException("Configuration string 'Kafka:BootstrapServers' not found.");
        var producerConfig = new ProducerConfig { BootstrapServers = kafkaConfig };
        var producer = new ProducerBuilder<string, string>(producerConfig).Build();

        services.AddSingleton(producer);
        services.AddSingleton<IBookingConfirmedProducer, BookingConfirmedProducer>();
    }
}
