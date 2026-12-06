namespace Events.Application.Exceptions;

public class NoAvailableSeatsException(Guid eventId) : Exception($"Для мероприятия {eventId} нет доступных мест.");
