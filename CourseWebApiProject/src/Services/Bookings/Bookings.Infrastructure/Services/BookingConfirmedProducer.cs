using Bookings.Application.Interfaces;
using Confluent.Kafka;
using Contracts;
using System.Text.Json;

namespace Bookings.Infrastructure.Services;

public class BookingConfirmedProducer(IProducer<string, string> producer) : IBookingConfirmedProducer, IDisposable
{
    private readonly IProducer<string, string> _producer = producer;

    public async Task PublishAsync(BookingConfirmed @event, CancellationToken ct = default)
    {
        var message = new Message<string, string>
        {
            Key = @event.EventId.ToString(),
            Value = JsonSerializer.Serialize(@event)
        };

        await _producer.ProduceAsync(KafkaTopics.BookingConfirmed, message, ct);
    }

    public void Dispose()
    {
        _producer.Dispose();
    }
}