using Bookings.Domain.Entities;
using Bookings.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace Bookings.IntegrationTests;

[Collection("Database collection")]
public class BookingRepositoryTests(PostgreSqlFixture fixture) : BaseRepositoryTests(fixture)
{
    /// <summary>
    /// Успешный поиск бронирования по существующему id
    /// </summary>
    [Fact]
    public async Task FindBooking_ExistingId_BookingFound()
    {
        // Arrange
        var eventId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        Guid bookingId;
        Booking booking;
        var timeNow = DateTime.Now.ToUniversalTime();

        await using (var context = CreateContext())
        {
            booking = Booking.Create(eventId, userId);
            bookingId = booking.Id;
        }

        // Act
        await using (var context = CreateContext())
        {
            var bookingRepository = new BookingRepository(context);
            await bookingRepository.Add(booking);
        }

        // Assert
        await using (var context = CreateContext())
        {
            var bookingRepository = new BookingRepository(context);
            var savedBooking = await bookingRepository.FindAsync(bookingId);

            savedBooking.Should().NotBeNull();
            savedBooking.EventId.Should().Be(eventId);
            savedBooking.UserId.Should().Be(userId);
            savedBooking.CreatedAt.Should().BeOnOrAfter(timeNow);
            savedBooking.Status.Should().Be(BookingStatus.Pending);
        }
    }

    /// <summary>
    /// Проверяет пустой результат поиска бронирования по несуществующему id
    /// </summary>
    [Fact]
    public async Task FindBooking_NonExistingId_BookingNotFound()
    {
        // Arrange
        await using (var context = CreateContext())
        {
            var booking = Booking.Create(Guid.NewGuid(), Guid.NewGuid());
            var bookingId = booking.Id;

            var bookingRepository = new BookingRepository(context);
            await bookingRepository.Add(booking);
        }

        Guid nonExistingBookingId = Guid.NewGuid();

        // Act & Assert
        await using (var context = CreateContext())
        {
            var bookingRepository = new BookingRepository(context);
            var nullBooking = await bookingRepository.FindAsync(nonExistingBookingId);
            nullBooking.Should().BeNull();
        }
    }

    /// <summary>
    /// Неудача при попытке добавить два бронирования с одинаковыми id
    /// </summary>
    [Fact]
    public async Task Add_DuplicateBooking_ThrowsDbUpdateException()
    {
        // Arrange
        Booking booking;

        await using (var context = CreateContext())
        {
            booking = Booking.Create(Guid.NewGuid(), Guid.NewGuid());
            var bookingRepository = new BookingRepository(context);
            await bookingRepository.Add(booking);
        }

        // Act & Assert
        await using (var context = CreateContext())
        {
            var bookingRepository = new BookingRepository(context);
            await Assert.ThrowsAsync<DbUpdateException>(() => bookingRepository.Add(booking));
        }
    }

    /// <summary>
    /// Проверяет получение необработанных бронирований
    /// </summary>
    [Fact]
    public async Task GetPending_RandomChoiceForPendingBooking_ReturnsPendingBooking()
    {
        // Arrange
        var random = new Random(42);

        const int bookingsCount = 15;

        Guid pendingBookingId = default;

        await using (var context = CreateContext())
        {
            var bookingRepository = new BookingRepository(context);

            foreach (var _ in Enumerable.Range(0, bookingsCount))
            {
                await bookingRepository.Add(Booking.Create(Guid.NewGuid(), Guid.NewGuid()));
            }

            // случайно выбираем одно из бронирований и меняем у него статус на Confirmed
            var bookings = await bookingRepository.GetAll();
            var indexOfPendingBooking = random.Next(bookings.Count - 1);
            pendingBookingId = bookings.ElementAtOrDefault(indexOfPendingBooking)!.Id;

            foreach (var booking in bookings)
            {
                if (booking.Id != pendingBookingId)
                {
                    booking.Confirm();
                }
            }

            await bookingRepository.SaveChangesAsync();
        }

        // Act
        IEnumerable<Booking> pendingBookings;

        await using (var context = CreateContext())
        {
            var bookingRepository = new BookingRepository(context);
            pendingBookings = await bookingRepository.GetPending();
        }

        // Assert
        pendingBookings.Count().Should().Be(1);
        pendingBookings.First().Id.Should().Be(pendingBookingId);
    }
}
