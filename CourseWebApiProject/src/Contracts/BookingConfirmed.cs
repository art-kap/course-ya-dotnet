namespace Contracts;

/// <summary>
/// Контракт события подтверждения брони
/// </summary>
/// <param name="BookingId">id бронирования</param>
/// <param name="EventId">id мероприятия</param>
/// <param name="UserId">id пользователя</param>
/// <param name="SeatsCount">Количество забронированных мест</param>
/// <param name="ConfirmedAt">Дата и время подтверждения брони</param>
public record BookingConfirmed(
    Guid BookingId,
    Guid EventId,
    Guid UserId,
    int SeatsCount,
    DateTime ConfirmedAt);
