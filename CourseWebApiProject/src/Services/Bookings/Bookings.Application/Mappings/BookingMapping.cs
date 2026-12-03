using Bookings.Application.Dto;
using Bookings.Domain.Entities;

namespace Bookings.Application.Mappings;

public static class BookingMapping
{
    public static BookingInfo ToInfo(this Booking booking)
    {
        return new BookingInfo(
            booking.Id,
            booking.EventId,
            (int)booking.Status,
            booking.CreatedAt,
            booking.ProcessedAt);
    }
}
