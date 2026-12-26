using Events.Application.Dto;
using Events.Application.Exceptions;
using Events.Application.Interfaces;
using Events.Application.Mappings;

namespace Events.Application.Services;

public class EventService(IEventRepository eventStore) : IEventService
{
    private readonly IEventRepository _eventStore = eventStore;

    public async Task<EventInfo> AddEvent(EventCreate eventCreate)
    {
        var newEvent = eventCreate.ToEvent();
        await _eventStore.Add(newEvent);

        return newEvent.ToEventInfo();
    }

    public async Task UpdateEvent(Guid eventId, EventUpdate eventUpdate)
    {
        var eventToUpdate = await _eventStore.FindAsync(eventId) ?? throw new EventNotFoundException(eventId);
        eventToUpdate.Update(eventUpdate.Title, eventUpdate.Description, eventUpdate.StartAt!.Value, eventUpdate.EndAt!.Value);

        await _eventStore.SaveChangesAsync();
    }

    public async Task RemoveEvent(Guid eventId)
    {
        var okRemoved = await _eventStore.RemoveById(eventId);

        if (!okRemoved)
        {
            throw new EventNotFoundException(eventId);
        }
    }

    public async Task<PaginatedResult> GetEventsByQuery(EventsQuery query)
    {
        var eventsFilter = query.ToEventsFilter();
        var result = await _eventStore.GetFiltered(eventsFilter);

        return result.ToPaginatedResult();
    }

    public async Task<EventInfo> GetEvent(Guid eventId)
    {
        var eventToGet = await _eventStore.FindAsync(eventId) ?? throw new EventNotFoundException(eventId);
        return eventToGet.ToEventInfo();
    }

    public async Task<IReadOnlyCollection<EventInfo>> GetTopEvents(int count = 10)
    {
        var events = await _eventStore.GetTopEvents(count);
        return events.Select(e => e.ToEventInfo()).ToArray();
    }
}
