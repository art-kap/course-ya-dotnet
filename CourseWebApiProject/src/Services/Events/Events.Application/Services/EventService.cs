using Events.Application.Dto;
using Events.Application.Exceptions;
using Events.Application.Interfaces;
using Events.Application.Mappings;

namespace Events.Application.Services;

public class EventService(IEventRepository eventStore, ICacheService cacheService) : IEventService
{
    private readonly IEventRepository _eventStore = eventStore;
    private readonly ICacheService _cacheService = cacheService;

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
        await InvalidateEventCache(eventId);
    }

    public async Task RemoveEvent(Guid eventId)
    {
        var okRemoved = await _eventStore.RemoveById(eventId);

        if (!okRemoved)
        {
            throw new EventNotFoundException(eventId);
        }

        await InvalidateEventCache(eventId);
    }

    public async Task<PaginatedResult> GetEventsByQuery(EventsQuery query)
    {
        var eventsFilter = query.ToEventsFilter();
        var result = await _eventStore.GetFiltered(eventsFilter);

        return result.ToPaginatedResult();
    }

    public async Task<EventInfo> GetEvent(Guid eventId)
    {
        var cacheKey = CacheKeysHelper.GetEventKey(eventId);
        var cachedEvent = await _cacheService.GetAsync<EventInfo>(cacheKey);

        if (cachedEvent != null)
        {
            return cachedEvent;
        }

        var eventToGet = await _eventStore.FindAsync(eventId) ?? throw new EventNotFoundException(eventId);
        var eventInfo = eventToGet.ToEventInfo();

        await _cacheService.SetAsync(cacheKey, eventInfo);

        return eventInfo;
    }

    public async Task<IReadOnlyCollection<EventInfo>> GetTopEvents(int count = 10)
    {
        var cachedTopEvents = await _cacheService.GetAsync<EventInfo[]>(CacheKeysHelper.TopEvents);

        if (cachedTopEvents != null)
        {
            return cachedTopEvents;
        }

        var events = await _eventStore.GetTopEvents(count);
        var eventsArray = events.Select(e => e.ToEventInfo()).ToArray();
        
        await _cacheService.SetAsync(CacheKeysHelper.TopEvents, eventsArray);

        return eventsArray;
    }

    private Task InvalidateEventCache(Guid eventId) => _cacheService.RemoveAsync(CacheKeysHelper.GetEventKey(eventId));
}
