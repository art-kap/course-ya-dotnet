using Bookings.Domain.Exceptions;

namespace Bookings.Domain.Entities;

public class Booking
{
    private Booking()
    {
    }

    public Guid Id { get; private set; }
    public Guid EventId { get; private set; }
    public BookingStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ProcessedAt { get; private set; }
    public Guid UserId { get; private set; }

    public static Booking Create(Guid eventId, Guid userId)
    {
        return new Booking
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            UserId = userId,
            Status = BookingStatus.Pending,
            CreatedAt = DateTime.Now.ToUniversalTime(),
        };
    }

    public void Confirm()
    {
        if (Status == BookingStatus.Pending)
        {
            Status = BookingStatus.Confirmed;
            ProcessedAt = DateTime.Now.ToUniversalTime();
        }
    }

    public void Reject()
    {
        if (Status == BookingStatus.Pending)
        {
            Status = BookingStatus.Rejected;
            ProcessedAt = DateTime.Now.ToUniversalTime();
        }
    }

    public void Cancel()
    {
        if (Status == BookingStatus.Cancelled)
        {
            throw new BookingIsAlreadyCancelledException(Id);
        }

        if (Status == BookingStatus.Rejected)
        {
            throw new BookingIsAlreadyRejectedException(Id);
        }

        Status = BookingStatus.Cancelled;
        ProcessedAt = DateTime.Now.ToUniversalTime();
    }
}
