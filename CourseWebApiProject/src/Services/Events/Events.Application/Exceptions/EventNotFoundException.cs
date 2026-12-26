namespace Events.Application.Exceptions;

public class EventNotFoundException(Guid id) : Exception($"Мероприятие {id} не найдено.");
