using Contracts;

namespace Bookings.Application.Interfaces;

public interface IBookingConfirmedProducer
{
    Task PublishAsync(BookingConfirmed @event, CancellationToken ct = default);
}
