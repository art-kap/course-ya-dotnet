using Events.Application;
using Events.Application.Dto;
using Events.Application.Exceptions;
using Events.Application.Interfaces;
using Events.Application.Mappings;
using Events.Application.Services;
using Events.Domain.Entities;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace Events.UnitTests;

public class CacheTests
{
    private readonly ServiceProvider _serviceProvider;
    private readonly Mock<IEventRepository> _repo = new();
    private readonly Mock<ICacheService> _cache = new();

    public CacheTests()
    {
        var services = new ServiceCollection();

        services.AddScoped(_ => _repo.Object);
        services.AddSingleton(_cache.Object);
        services.AddScoped<IEventService, EventService>();
        _serviceProvider = services.BuildServiceProvider();
    }

    /// <summary>
    /// При попадании в кеш репозиторий не вызывается
    /// </summary>
    [Fact]
    public async Task GetEvent_CacheHit_ShouldNotCallRepository()
    {
        // Arrange
        var validEvent = EventsTestsHelper.GetValidEvent();
        var cachedEventInfo = validEvent.ToEventInfo();

        var key = CacheKeysHelper.GetEventKey(cachedEventInfo.Id);
        _cache.Setup(c => c.GetAsync<EventInfo>(key)).ReturnsAsync(cachedEventInfo);

        // Act
        EventInfo response;

        using (var scope = _serviceProvider.CreateScope())
        {
            var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
            response = await eventService.GetEvent(cachedEventInfo.Id);
        }

        // Assert
        response.Should().BeEquivalentTo(cachedEventInfo);
        _repo.Verify(r => r.FindAsync(It.IsAny<Guid>()), Times.Never);
    }

    /// <summary>
    /// При промахе данные берутся из репозитория и сохраняются в кеш
    /// </summary>
    [Fact]
    public async Task GetEvent_CacheMiss_ShouldLoadFromRepositoryAndStoreInCache()
    {
        // Arrange
        var validEvent = EventsTestsHelper.GetValidEvent();
        var eventInfo = validEvent.ToEventInfo();
        var eventId = eventInfo.Id;

        var key = CacheKeysHelper.GetEventKey(eventId);
        _cache.Setup(c => c.GetAsync<EventInfo>(key)).ReturnsAsync((EventInfo?)null);
        _repo.Setup(r => r.FindAsync(eventId)).ReturnsAsync(validEvent);

        // Act
        EventInfo response;

        using (var scope = _serviceProvider.CreateScope())
        {
            var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
            response = await eventService.GetEvent(eventId);
        }

        // Assert
        response.Should().BeEquivalentTo(eventInfo);
        _repo.Verify(r => r.FindAsync(eventId), Times.Once);
        _cache.Verify(c => c.SetAsync(key, It.Is<EventInfo>(i => i.Id == eventId)), Times.Once);
    }

    /// <summary>
    /// При промахе и отсутствии мероприятия в репозитории кеш не заполняется
    /// </summary>
    [Fact]
    public async Task GetEvent_CacheAndRepoMiss_ShouldNotStoreInCache()
    {
        // Arrange
        var id = Guid.NewGuid();
        _cache.Setup(c => c.GetAsync<EventInfo>(It.IsAny<string>())).ReturnsAsync((EventInfo?)null);
        _repo.Setup(r => r.FindAsync(id)).ReturnsAsync((Event?)null);
        _repo.Setup(r => r.ContainsId(id)).ReturnsAsync(false);

        // Act & Assert
        using (var scope = _serviceProvider.CreateScope())
        {
            var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
            await Assert.ThrowsAsync<EventNotFoundException>(() => eventService.GetEvent(id));
        }

        _cache.Verify(c => c.SetAsync(It.IsAny<string>(), It.IsAny<EventInfo>()), Times.Never);
    }

    /// <summary>
    /// При попадании в кеш топ-10 мероприятий репозиторий не вызывается
    /// </summary>
    [Fact]
    public async Task GetTopEvents_CacheHit_ShouldNotCallRepository()
    {
        // Arrange
        var cached = new[] { EventsTestsHelper.GetValidEvent().ToEventInfo() };
        _cache.Setup(c => c.GetAsync<EventInfo[]>(CacheKeysHelper.TopEvents)).ReturnsAsync(cached);

        // Act
        IReadOnlyCollection<EventInfo> response;

        using (var scope = _serviceProvider.CreateScope())
        {
            var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
            response = await eventService.GetTopEvents();
        }

        // Assert
        response.Should().BeEquivalentTo(cached);
        _repo.Verify(r => r.GetTopEvents(It.IsAny<int>()), Times.Never);
        _cache.Verify(c => c.SetAsync(It.IsAny<string>(), It.IsAny<EventInfo[]>()), Times.Never);
    }

    /// <summary>
    /// При промахе топ берётся из репозитория и сохраняется в кеш
    /// </summary>
    [Fact]
    public async Task GetTopEvents_CacheMiss_ShouldLoadFromRepositoryAndStoreInCache()
    {
        // Arrange
        const int TopEventsCount = 10;

        var events = new List<Event>
        {
            EventsTestsHelper.GetValidEvent(),
            EventsTestsHelper.GetValidEvent()
        };
        var expected = events.Select(e => e.ToEventInfo()).ToArray();

        _cache.Setup(c => c.GetAsync<EventInfo[]>(CacheKeysHelper.TopEvents)).ReturnsAsync((EventInfo[]?)null);
        _repo.Setup(r => r.GetTopEvents(TopEventsCount)).ReturnsAsync(events);

        // Act
        IReadOnlyCollection<EventInfo> response;

        using (var scope = _serviceProvider.CreateScope())
        {
            var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
            response = await eventService.GetTopEvents(TopEventsCount);
        }

        // Assert
        response.Should().BeEquivalentTo(expected);
        _repo.Verify(r => r.GetTopEvents(TopEventsCount), Times.Once);
        _cache.Verify(c => c.SetAsync(CacheKeysHelper.TopEvents,
            It.Is<EventInfo[]>(a => a.Length == expected.Length)), Times.Once);
    }

    /// <summary>
    /// При обновлении ключ удаляется из кеша после сохранения в репозиторий
    /// </summary>
    [Fact]
    public async Task UpdateEvent_Success_ShouldInvalidateKeyAfterSave()
    {
        // Arrange
        var validEvent = EventsTestsHelper.GetValidEvent();
        var eventUpdate = EventsTestsHelper.GetValidEventUpdate();
        var calls = new List<string>();

        _repo.Setup(r => r.FindAsync(validEvent.Id)).ReturnsAsync(validEvent);
        _repo.Setup(r => r.SaveChangesAsync())
             .Callback(() => calls.Add("save"))
             .Returns(Task.CompletedTask);
        _cache.Setup(c => c.RemoveAsync(CacheKeysHelper.GetEventKey(validEvent.Id)))
              .Callback(() => calls.Add("invalidate"))
              .Returns(Task.CompletedTask);

        // Act
        using (var scope = _serviceProvider.CreateScope())
        {
            var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
            await eventService.UpdateEvent(validEvent.Id, eventUpdate);
        }

        // Assert
        calls.Should().Equal("save", "invalidate");
        _cache.Verify(c => c.SetAsync(It.IsAny<string>(), It.IsAny<EventInfo>()), Times.Never);
    }

    /// <summary>
    /// Если событие не найдено, кеш не затрагивается
    /// </summary>
    [Fact]
    public async Task UpdateEvent_NotFound_ShouldNotTouchCache()
    {
        // Arrange
        var id = Guid.NewGuid();
        var eventUpdate = EventsTestsHelper.GetValidEventUpdate();

        _repo.Setup(r => r.FindAsync(id)).ReturnsAsync((Event?)null);

        // Act & Assert
        using (var scope = _serviceProvider.CreateScope())
        {
            var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
            await Assert.ThrowsAsync<EventNotFoundException>(() =>
            eventService.UpdateEvent(id, EventsTestsHelper.GetValidEventUpdate()));
        }        

        _repo.Verify(r => r.SaveChangesAsync(), Times.Never);
        _cache.Verify(c => c.RemoveAsync(It.IsAny<string>()), Times.Never);
    }

    /// <summary>
    /// Если сохранение в БД не прошло, кеш не инвалидируется
    /// </summary>
    [Fact]
    public async Task UpdateEvent_SaveFails_ShouldNotInvalidateCache()
    {
        // Arrange
        var validEvent = EventsTestsHelper.GetValidEvent();
        _repo.Setup(r => r.FindAsync(validEvent.Id)).ReturnsAsync(validEvent);
        _repo.Setup(r => r.SaveChangesAsync()).ThrowsAsync(new InvalidOperationException());

        // Act & Assert
        using (var scope = _serviceProvider.CreateScope())
        {
            var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
            eventService.UpdateEvent(validEvent.Id, EventsTestsHelper.GetValidEventUpdate()));
        }

        _cache.Verify(c => c.RemoveAsync(It.IsAny<string>()), Times.Never);
    }

    /// <summary>
    /// При удалении мероприятия ключ удаляется из кеша
    /// </summary>
    [Fact]
    public async Task RemoveEvent_Success_ShouldInvalidateKey()
    {
        // Arrange
        var id = Guid.NewGuid();
        _repo.Setup(r => r.RemoveById(id)).ReturnsAsync(true);

        // Act
        using (var scope = _serviceProvider.CreateScope())
        {
            var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
            await eventService.RemoveEvent(id);
        }

        // Assert
        _cache.Verify(c => c.RemoveAsync(CacheKeysHelper.GetEventKey(id)), Times.Once);
    }

    /// <summary>
    /// Если мероприятие не найдено при удалении, кеш не затрагивается
    /// </summary>
    [Fact]
    public async Task RemoveEvent_NotFound_ShouldNotTouchCache()
    {
        // Arrange
        var id = Guid.NewGuid();
        _repo.Setup(r => r.RemoveById(id)).ReturnsAsync(false);

        // Act & Assert
        using (var scope = _serviceProvider.CreateScope())
        {
            var eventService = scope.ServiceProvider.GetRequiredService<IEventService>();
            await Assert.ThrowsAsync<EventNotFoundException>(() => eventService.RemoveEvent(id));
        }

        _cache.Verify(c => c.RemoveAsync(It.IsAny<string>()), Times.Never);
    }
}
