namespace Bookings.Application.Exceptions;

public class BookingNotFoundException(Guid id) : Exception($"Бронирование {id} не найдено.");
