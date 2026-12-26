using Bookings.Application.Dto;
using Bookings.Application.Exceptions;
using Bookings.Application.Interfaces;
using Bookings.Application.Services;
using Bookings.Domain.Entities;
using Bookings.Infrastructure.Persistence;
using Bookings.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Concurrent;

namespace Bookings.UnitTests;

public class BookingServiceTests
{
    private const int ActiveBookingsLimit = 10;

    private readonly ServiceProvider _serviceProvider;

    public BookingServiceTests()
    {
        var dbName = Guid.NewGuid().ToString();

        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IBookingService, BookingService>();

        _serviceProvider = services.BuildServiceProvider();
    }

    /// <summary>
    /// Успешное создание бронирования
    /// </summary>
    [Fact]
    public async Task CreateBooking_ExistingEvent_Success()
    {
        // Arrange
        var eventId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        // Act
        BookingInfo booking;

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            booking = await bookingService.CreateBookingAsync(eventId, userId);
        }

        // Assert
        booking.Should().NotBeNull();
        booking.EventId.Should().Be(eventId);
        booking.Status.Should().Be((int)BookingStatus.Pending);
    }

    /// <summary>
    /// Успешное создание двух бронирований с разными id
    /// </summary>
    [Fact]
    public async Task Create_TwoBookings_ShouldCreateDifferentIds()
    {
        // Arrange
        var eventId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        // Act
        BookingInfo firstBooking, secondBooking;

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            firstBooking = await bookingService.CreateBookingAsync(eventId, userId);
            secondBooking = await bookingService.CreateBookingAsync(eventId, userId);
        }

        // Assert
        firstBooking.Id.Should().NotBe(secondBooking.Id);
    }

    /// <summary>
    /// Неудача при попытке получить бронирование по несуществущему id
    /// </summary>
    [Fact]
    public async Task Get_NonExistingId_ShouldThrowBookingNotFoundException()
    {
        // Arrange
        var eventId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        const bool isAdmin = true;

        var nonExistingId = Guid.NewGuid();

        // Act & Assert
        using var scope = _serviceProvider.CreateScope();
        var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
        await Assert.ThrowsAsync<BookingNotFoundException>(() => bookingService.GetBookingByIdAsync(nonExistingId, userId, isAdmin));
    }

    /// <summary>
    /// Неудача при попытке получить бронирование без прав админа
    /// </summary>
    [Fact]
    public async Task GetById_AdminRights_ShouldThrowAccessDeniedExceptionIfNotAdmin()
    {
        // Arrange
        var eventId = Guid.NewGuid();
        var bookedUserId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        const bool isBookedUserAdmin = false;
        const bool isOtherUserAdmin = false;
        const bool isAdminAdmin = true;

        Guid bookingId;

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            var booking = await bookingService.CreateBookingAsync(eventId, bookedUserId);
            bookingId = booking.Id;
        }

        // Act
        BookingInfo responseByBookedUser, responseByAdmin;

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            responseByBookedUser = await bookingService.GetBookingByIdAsync(bookingId, bookedUserId, isBookedUserAdmin);
        }

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            responseByAdmin = await bookingService.GetBookingByIdAsync(bookingId, adminId, isAdminAdmin);
        }

        // Assert
        responseByBookedUser.Should().BeEquivalentTo(responseByAdmin);

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            await Assert.ThrowsAsync<AccessDeniedException>(() => bookingService.GetBookingByIdAsync(bookingId, otherUserId, isOtherUserAdmin));
        }
    }

    /// <summary>
    /// Проверяет обработку бронирования
    /// </summary>
    [Fact]
    public async Task ProcessBooking_ExistingEvent_ShouldConfirmBooking()
    {
        // Arrange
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

        // Act
        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            await bookingService.TryConfirmBookingAsync(bookingId);
        }

        BookingInfo bookingToConfirm;

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            bookingToConfirm = await bookingService.GetBookingByIdAsync(bookingId, userId, isAdmin);
        }

        // Assert
        bookingToConfirm.Status.Should().Be((int)BookingStatus.Confirmed);
    }

    /// <summary>
    /// Неудача при обработке несуществующего бронирования
    /// </summary>
    [Fact]
    public async Task Confirm_NonExistingBooking_ShouldThrowBookingNotFoundException()
    {
        // Arrange
        var eventId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            await bookingService.CreateBookingAsync(eventId, userId);
        }

        var nonExistingBookingId = Guid.NewGuid();

        // Act & Assert
        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            await Assert.ThrowsAsync<BookingNotFoundException>(() => bookingService.TryConfirmBookingAsync(nonExistingBookingId));
        }
    }

    /// <summary>
    /// Проверка отклонения брони
    /// </summary>
    [Fact]
    public async Task Reject_Booking_ShouldReleaseSeats()
    {
        // Arrange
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

        // Act
        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            await bookingService.RejectBookingAsync(bookingId);
        }

        BookingInfo bookingToConfirm;

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            bookingToConfirm = await bookingService.GetBookingByIdAsync(bookingId, userId, isAdmin);
        }

        // Assert
        bookingToConfirm.Status.Should().Be((int)BookingStatus.Rejected);
    }

    /// <summary>
    /// Успешная отмена чужого бронирования с правами админа
    /// </summary>
    [Fact]
    public async Task CancelOtherUserBooking_Admin_ShouldCancelBooking()
    {
        // Arrange
        var eventId = Guid.NewGuid();
        var bookedUserId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        const bool isAdmin = true;

        Guid bookingId;

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            var booking = await bookingService.CreateBookingAsync(eventId, bookedUserId);
            bookingId = booking.Id;
        }

        // Act
        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            await bookingService.CancelBooking(bookingId, adminId, isAdmin);
        }

        BookingInfo cancelledBooking;

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            cancelledBooking = await bookingService.GetBookingByIdAsync(bookingId, adminId, isAdmin);
        }

        // Assert
        cancelledBooking.Status.Should().Be((int)BookingStatus.Cancelled);
    }

    /// <summary>
    /// Неудача при попытке отменить чужое бронирование без прав админа
    /// </summary>
    [Fact]
    public async Task CancelOtherUserBooking_User_ShouldCancelBooking()
    {
        // Arrange
        var eventId = Guid.NewGuid();
        var bookedUserId = Guid.NewGuid();
        var cancellingUserId = Guid.NewGuid();
        const bool isCancellingUserAdmin = false;

        Guid bookingId;

        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            var booking = await bookingService.CreateBookingAsync(eventId, bookedUserId);
            bookingId = booking.Id;
        }

        // Act & Assert
        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            await Assert.ThrowsAsync<AccessDeniedException>(() => bookingService.CancelBooking(bookingId,
                cancellingUserId, isCancellingUserAdmin));
        }
    }

    /// <summary>
    /// Проверяет лимит пользователя на кол-во активных бронирований
    /// </summary>
    [Fact]
    public async Task CreateBooking_LimitExceed_ShouldThrowActiveBookingsLimitException()
    {
        // Arrange
        var eventId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        // Act
        for (int i = 0; i < ActiveBookingsLimit; i++)
        {
            using var scope = _serviceProvider.CreateAsyncScope();
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            var booking = await bookingService.CreateBookingAsync(eventId, userId);
            await bookingService.TryConfirmBookingAsync(booking.Id);
        }

        // Assert
        using (var scope = _serviceProvider.CreateScope())
        {
            var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
            await Assert.ThrowsAsync<ActiveBookingsLimitException>(() => bookingService.CreateBookingAsync(eventId, userId));
        }
    }

    /// <summary>
    /// Проверяет создание бронирований с уникальными id (конкурентность)
    /// </summary>
    [Fact]
    public async Task ConcurrentBookings_BackgroundService_UniqueConfirmedBookings()
    {
        // Arrange
        const int concurrentBookings = ActiveBookingsLimit;

        var eventId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var successedBookingIdBag = new ConcurrentBag<Guid>();

        // Act
        var tasks = Enumerable.Range(0, concurrentBookings)
           .Select(_ => Task.Run(async () =>
           {
               using var scope = _serviceProvider.CreateScope();
               var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();
               var response = await bookingService.CreateBookingAsync(eventId, userId);
               successedBookingIdBag.Add(response.Id);
           })).ToArray();

        await Task.WhenAll(tasks);

        // Assert
        successedBookingIdBag.Distinct().Count().Should().Be(concurrentBookings);
    }

    /// <summary>
    /// Проверяет лимит пользователя на кол-во активных бронирований (конкурентность)
    /// </summary>
    [Fact]
    public async Task ConcurrentBookings_SingleUser_ShouldLimitActiveBookings()
    {
        // Arrange
        const int concurrentBookings = ActiveBookingsLimit * 2;

        var eventId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        // Act
        var tasks = Enumerable.Range(0, concurrentBookings)
            .Select(async _ =>
            {
                try
                {
                    using var scope = _serviceProvider.CreateScope();
                    var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();

                    await bookingService.CreateBookingAsync(eventId, userId);

                    return true;
                }
                catch (ActiveBookingsLimitException)
                {
                    return false;
                }
            }).ToArray();

        var results = await Task.WhenAll(tasks);

        // Assert
        results.Count(r => r).Should().Be(ActiveBookingsLimit);
    }

    /// <summary>
    /// Проверяет независимость лимитов на кол-во активных бронирований для разных пользователей (конкурентность)
    /// </summary>
    [Fact]
    public async Task ConcurrentBookings_MultipleUsers_ShouldLimitActiveBookingsIndependently()
    {
        // Arrange
        const int concurrentBookingsPerUser = 15;
        const int usersCount = 5;
        const int totalConcurrentBookings = concurrentBookingsPerUser * usersCount;
        const int totalBookingsLimit = ActiveBookingsLimit * usersCount;

        var eventId = Guid.NewGuid();
        var userIdBag = new ConcurrentBag<Guid>(Enumerable.Range(0, usersCount).Select(_ => Guid.NewGuid()));

        // Act
        var tasks = Enumerable.Range(0, totalConcurrentBookings)
            .Select(async taskId =>
            {
                try
                {
                    using var scope = _serviceProvider.CreateScope();
                    var bookingService = scope.ServiceProvider.GetRequiredService<IBookingService>();

                    await bookingService.CreateBookingAsync(eventId, userIdBag.ElementAt(taskId % usersCount));

                    return true;
                }
                catch (ActiveBookingsLimitException)
                {
                    return false;
                }
            }).ToArray();

        var results = await Task.WhenAll(tasks);

        // Assert
        results.Count(r => r).Should().Be(totalBookingsLimit);
    }
}
