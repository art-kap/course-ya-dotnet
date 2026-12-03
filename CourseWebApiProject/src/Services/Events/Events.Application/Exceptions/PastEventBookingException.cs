namespace Events.Application.Exceptions;

public class PastEventBookingException(Guid eventId) : Exception($"Попытка забронировать прошедшее событие {eventId}.");
