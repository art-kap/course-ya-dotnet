using Bookings.Application.Dto;
using Bookings.Application.Exceptions;
using Bookings.Application.Interfaces;
using Bookings.Application.Mappings;
using Bookings.Domain.Entities;

namespace Bookings.Application.Services;

public class BookingService(IBookingRepository bookingStore) : IBookingService
{
    private readonly IBookingRepository _bookingStore = bookingStore;
    private readonly static SemaphoreSlim CreateBookingSemaphore = new(1, 1);
    private readonly static TimeSpan ProcessingDelay = TimeSpan.FromSeconds(2);
    private readonly static int ActiveBookingsUserLimit = 10;

    public async Task<BookingInfo> CreateBookingAsync(Guid eventId, Guid userId)
    {
        Booking bookingToAdd;

        await CreateBookingSemaphore.WaitAsync();

        try
        {
            var bookingsCount = await _bookingStore.CountActiveByUser(userId);

            if (bookingsCount >= ActiveBookingsUserLimit)
            {
                throw new ActiveBookingsLimitException(ActiveBookingsUserLimit);
            }

            bookingToAdd = Booking.Create(eventId, userId);
            await _bookingStore.Add(bookingToAdd);
        }
        finally
        {
            CreateBookingSemaphore.Release();
        }

        return bookingToAdd.ToInfo();
    }

    public async Task<BookingInfo> GetBookingByIdAsync(Guid bookingId, Guid requestUserId, bool isAdmin)
    {
        var bookingToGet = await _bookingStore.FindAsync(bookingId) ?? throw new BookingNotFoundException(bookingId);

        if (bookingToGet.UserId != requestUserId && !isAdmin)
        {
            throw new AccessDeniedException(requestUserId);
        }

        return bookingToGet.ToInfo();
    }

    public async Task TryConfirmBookingAsync(Guid bookingId, CancellationToken ct = default)
    {
        if (!await _bookingStore.ContainsId(bookingId, ct))
        {
            throw new BookingNotFoundException(bookingId);
        }

        // Имитация обработки бронирования
        await Task.Delay(ProcessingDelay, ct);

        // Чтение бронирования с актуальным статусом
        var booking = await _bookingStore.FindAsync(bookingId, ct) ?? throw new BookingNotFoundException(bookingId);
        booking.Confirm();

        await _bookingStore.SaveChangesAsync(ct);
    }

    public async Task RejectBookingAsync(Guid bookingId, CancellationToken ct = default)
    {
        var booking = await _bookingStore.FindAsync(bookingId, ct) ?? throw new BookingNotFoundException(bookingId);

        if (booking.Status == BookingStatus.Pending)
        {
            booking.Reject();
        }

        await _bookingStore.SaveChangesAsync(ct);
    }

    public async Task CancelBooking(Guid bookingId, Guid requestUserId, bool isAdmin)
    {
        var booking = await _bookingStore.FindAsync(bookingId) ?? throw new BookingNotFoundException(bookingId);

        if (booking.UserId != requestUserId && !isAdmin)
        {
            throw new AccessDeniedException(requestUserId);
        }

        booking.Cancel();

        await _bookingStore.SaveChangesAsync();
    }
}
