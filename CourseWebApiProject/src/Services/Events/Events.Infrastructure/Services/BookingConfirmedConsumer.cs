using Confluent.Kafka;
using Contracts;
using Events.Application;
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
            try
            {
                var consumeResult = _consumer.Consume(stoppingToken);

                if (consumeResult?.Message?.Value == null)
                {
                    continue;
                }

                var bookingInfo = JsonSerializer.Deserialize<BookingConfirmed>(consumeResult.Message.Value);

                if (bookingInfo != null)
                {
                    await TryReserveSeats(bookingInfo);

                    _consumer.Commit(consumeResult);

                    _logger.LogInformation($"Успешное резервирование {bookingInfo.SeatsCount} мест на {bookingInfo.EventId}");
                }
            }
            catch (Exception e) when (e is EventNotFoundException or PastEventBookingException or NoAvailableSeatsException)
            {
                _logger.LogInformation(e.Message);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Непредвиденная ошибка");
            }
        }

        _logger.LogInformation($"Подписчик {KafkaTopics.BookingConfirmed} завершает работу.");
    }

    private async Task TryReserveSeats(BookingConfirmed bookingInfo)
    {
        using var scope = _scopeFactory.CreateScope();
        var eventStore = scope.ServiceProvider.GetRequiredService<IEventRepository>();
        var cacheService = scope.ServiceProvider.GetRequiredService<ICacheService>();

        _logger.LogInformation($"Начато резервирование {bookingInfo.SeatsCount} мест на {bookingInfo.EventId}");

        var @event = await eventStore.FindAsync(bookingInfo.EventId);

        if (@event == null)
        {
            _logger.LogInformation($"Попытка резервирования на несуществующее событие {bookingInfo.EventId}");
            throw new EventNotFoundException(bookingInfo.EventId);
        }

        if (@event.StartAt <= bookingInfo.ConfirmedAt)
        {
            _logger.LogInformation($"Попытка резервирования на прошедшее событие {bookingInfo.EventId}");
            throw new PastEventBookingException(bookingInfo.EventId);
        }

        if (!@event.TryReserveSeats(bookingInfo.SeatsCount))
        {
            _logger.LogInformation($"Неудачная попытка резервирования {bookingInfo.SeatsCount} мест на {bookingInfo.EventId}");
            throw new NoAvailableSeatsException(bookingInfo.EventId);
        }

        await eventStore.SaveChangesAsync();

        await cacheService.RemoveAsync(CacheKeysHelper.GetEventKey(bookingInfo.EventId));
    }

    public override void Dispose()
    {
        _consumer.Close();
        _consumer.Dispose();
        base.Dispose();
    }
}
