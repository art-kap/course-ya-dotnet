using Events.Application.Dto;

namespace Events.Application.Interfaces;

public interface IEventService
{
    Task<PaginatedResult> GetEventsByQuery(EventsQuery query);

    Task<EventInfo> GetEvent(Guid eventId);

    Task<IReadOnlyCollection<EventInfo>> GetTopEvents(int count = 10);

    Task<EventInfo> AddEvent(EventCreate eventCreate);

    Task UpdateEvent(Guid eventId, EventUpdate eventUpdate);

    Task RemoveEvent(Guid eventId);
}
