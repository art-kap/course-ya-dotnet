using Bookings.Application.Interfaces;
using Bookings.Domain.Entities;
using Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Bookings.Infrastructure.Services;

public class BookingBackgroundService(IServiceScopeFactory scopeFactory, ILogger<BookingBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(1);
    private static readonly int BookingSeatsCount = 1;

    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly ILogger _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Фоновый сервис начал работу.");

        while (!stoppingToken.IsCancellationRequested)
        {
            IReadOnlyCollection<Booking> pendingBookings;

            using (var scope = _scopeFactory.CreateScope())
            {
                var bookingStore = scope.ServiceProvider.GetRequiredService<IBookingRepository>();
                pendingBookings = await bookingStore.GetPending(stoppingToken);
            }

            var tasks = pendingBookings.Select(booking => ProcessBookingAsync(booking.Id, stoppingToken));

            await Task.WhenAll(tasks);
            await Task.Delay(PollingInterval, stoppingToken);
        }

        _logger.LogInformation("Фоновый сервис завершает работу.");
    }

    private async Task ProcessBookingAsync(Guid bookingId, CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();

        using var scope = _scopeFactory.CreateScope();
        var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();

        try
        {
            _logger.LogInformation($"Начато оформление бронирования {bookingId}");

            await bookingService.TryConfirmBookingAsync(bookingId, stoppingToken);
            await PublishBookingConfirmed(bookingId, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Штатная остановка, выходим из цикла
            _logger.LogInformation($"Бронирование {bookingId} отменено.");
        }
        catch (Exception e)
        {
            await bookingService.RejectBookingAsync(bookingId, stoppingToken);

            _logger.LogError(e, $"Возникла непредвиденная ошибка при оформлении бронирования {bookingId}.");
        }
    }

    private async Task PublishBookingConfirmed(Guid bookingId, CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();

        var bookingStore = scope.ServiceProvider.GetRequiredService<IBookingRepository>();
        var booking = await bookingStore.FindAsync(bookingId, stoppingToken);

        if (booking != null && booking.Status == BookingStatus.Confirmed)
        {
            var producer = scope.ServiceProvider.GetRequiredService<IBookingConfirmedProducer>();
            var bookingConfirm = new BookingConfirmed(bookingId, booking.EventId, booking.UserId,
                BookingSeatsCount, booking.ProcessedAt!.Value);
            await producer.PublishAsync(bookingConfirm, stoppingToken);
        }
    }
}
