using Bookings.Application.Dto;
using Bookings.Application.Interfaces;
using Bookings.Application.Services;
using Bookings.Domain.Entities;
using Bookings.Infrastructure.Persistence;
using Bookings.Infrastructure.Persistence.Repositories;
using Bookings.Infrastructure.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;

namespace Bookings.UnitTests;

public class BookingBackgroundServiceTests
{
    private readonly ServiceProvider _serviceProvider;

    public BookingBackgroundServiceTests()
    {
        var dbName = Guid.NewGuid().ToString();

        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        services.AddSingleton(Mock.Of<ILogger<BookingBackgroundService>>());

        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IBookingService, BookingService>();

        services.AddHostedService<BookingBackgroundService>();
        _serviceProvider = services.BuildServiceProvider();
    }

    /// <summary>
    /// Проверяет работу фонового сервиса
    /// </summary>
    [Fact]
    public async Task Wait_BackgroundConfirmation_ShouldConfirmBooking()
    {
        // Arrange
        using (var scope = _serviceProvider.CreateScope())
        {
            var backgroundService = scope.ServiceProvider.GetRequiredService<IHostedService>();
            await backgroundService.StartAsync(CancellationToken.None);
        }

        var eventId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        const bool isAdmin = false;

        Guid bookingId;

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            var booking = await bookingService.CreateBookingAsync(eventId, userId);
            bookingId = booking.Id;
        }

        var serviceWorktime = TimeSpan.FromSeconds(5);

        // Act
        await Task.Delay(serviceWorktime);

        using (var scope = _serviceProvider.CreateScope())
        {
            var backgroundService = scope.ServiceProvider.GetRequiredService<IHostedService>();
            await backgroundService.StopAsync(CancellationToken.None);
        }

        BookingInfo handledBooking;

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            handledBooking = await bookingService.GetBookingByIdAsync(bookingId, userId, isAdmin);
        }

        // Assert
        handledBooking.Id.Should().Be(bookingId);
        handledBooking.Status.Should().Be((int)BookingStatus.Confirmed);
    }


    /// <summary>
    /// Проверяет отмену бронирования в процессе ее обработки
    /// </summary>
    [Fact]
    public async Task Concurrency_CancelDuringProcessing_ShouldCancelBooking()
    {
        // Arrange
        using (var scope = _serviceProvider.CreateScope())
        {
            var backgroundService = scope.ServiceProvider.GetRequiredService<IHostedService>();
            await backgroundService.StartAsync(CancellationToken.None);
        }

        int statusAfterCancelling;

        var delayTwoSeconds = TimeSpan.FromSeconds(2);

        var eventId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        const bool isAdmin = false;

        Guid bookingId;

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            var booking = await bookingService.CreateBookingAsync(eventId, userId);
            bookingId = booking.Id;
        }

        await Task.Delay(delayTwoSeconds);

        // Act
        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            await bookingService.CancelBooking(bookingId, userId, isAdmin);
        }

        await Task.Delay(delayTwoSeconds);

        using (var scope = _serviceProvider.CreateScope())
        {
            var backgroundService = scope.ServiceProvider.GetRequiredService<IHostedService>();
            await backgroundService.StopAsync(CancellationToken.None);
        }

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            var booking = await bookingService.GetBookingByIdAsync(bookingId, userId, isAdmin);
            statusAfterCancelling = booking.Status;

        }

        // Assert
        statusAfterCancelling.Should().Be((int)BookingStatus.Cancelled);
    }
}
