using Confluent.Kafka;
using Contracts;
using Events.Application.Exceptions;
using Events.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace Events.Infrastructure.Services;

public class BookingConfirmedConsumer(IConsumer<string, string> consumer, IServiceScopeFactory scopeFactory,
    ILogger<BookingConfirmedConsumer> logger) : BackgroundService
{
    private readonly IConsumer<string, string> _consumer = consumer;
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly ILogger _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _consumer.Subscribe(KafkaTopics.BookingConfirmed);

        _logger.LogInformation($"Подписчик {KafkaTopics.BookingConfirmed} начал работу.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var consumeResult = _consumer.Consume(stoppingToken);

            if (consumeResult?.Message?.Value == null)
            {
                continue;
            }

            var bookingInfo = JsonSerializer.Deserialize<BookingConfirmed>(consumeResult.Message.Value);

            if (bookingInfo != null)
            {
                await TryReserveSeats(bookingInfo.EventId, bookingInfo.SeatsCount);

                _logger.LogInformation($"Успешное резервирование {bookingInfo.SeatsCount} мест на {bookingInfo.EventId}");
            }
        }

        _logger.LogInformation($"Подписчик {KafkaTopics.BookingConfirmed} завершает работу.");
    }

    private async Task TryReserveSeats(Guid eventId, int seatsCount)
    {
        using var scope = _scopeFactory.CreateScope();
        var eventStore = scope.ServiceProvider.GetRequiredService<IEventRepository>();

        _logger.LogInformation($"Начато резервирование {seatsCount} мест на {eventId}");

        var @event = await eventStore.FindAsync(eventId);

        if (@event == null)
        {
            _logger.LogInformation($"Попытка резервирования на несуществующее событие {eventId}");
            throw new EventNotFoundException(eventId);
        }

        if (!@event.TryReserveSeats(seatsCount))
        {
            _logger.LogInformation($"Неудачная попытка резервирования {seatsCount} мест на {eventId}");
            throw new NoAvailableSeatsException(eventId);
        }

        await eventStore.SaveChangesAsync();
    }

    public override void Dispose()
    {
        _consumer.Close();
        _consumer.Dispose();
        base.Dispose();
    }
}
