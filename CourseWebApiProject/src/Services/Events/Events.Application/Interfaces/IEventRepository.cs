using Events.Domain.Entities;

namespace Events.Application.Interfaces;

public interface IEventRepository
{
    Task Add(Event @event, CancellationToken ct = default);

    Task<bool> RemoveById(Guid eventId, CancellationToken ct = default);

    Task<IReadOnlyCollection<Event>> GetAll(CancellationToken ct = default);

    Task<EventsPage> GetFiltered(EventsFilter eventsFilter, CancellationToken ct = default);

    Task<IReadOnlyCollection<Event>> GetTopEvents(int count, CancellationToken ct = default);

    Task<Event?> FindAsync(Guid eventId, CancellationToken ct = default);

    Task<bool> ContainsId(Guid eventId, CancellationToken ct = default);

    Task SaveChangesAsync(CancellationToken ct = default);
}
