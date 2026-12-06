using Bookings.Api.Extensions;
using Bookings.Application.Dto;
using Bookings.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Bookings.Api.Controllers;

/// <summary>
/// Контроллер для обработки HTTP-запросов
/// </summary>
[Authorize]
[ApiController]
[Route("bookings")]
public class BookingsController(IBookingService _bookingService) : ControllerBase
{
    /// <summary>
    /// Создать бронь
    /// </summary>
    /// <param name="id">id мероприятия</param>
    /// <response code="202">Возвращается в случае успешного создания брони</response>
    /// <response code="400">Возвращается, если мероприятие уже началось</response>
    /// <response code="401">Возвращается, если пользователь не вошел в систему</response>
    /// <response code="404">Возвращается, если если нет мероприятия с данным id</response>
    /// <response code="409">Возвращается, если нет мест или достигнут лимит активных бронирований</response>
    [HttpPost("{id:Guid}")]
    [ProducesResponseType(typeof(BookingInfo), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [Produces("application/json")]
    public async Task<ActionResult<BookingInfo>> Post([FromRoute] Guid id)
    {
        var userId = User.GetUserId();

        if (userId == null)
        {
            return BadRequest("Идентификатор пользователя не найден");
        }

        var bookingInfo = await _bookingService.CreateBookingAsync(id, userId.Value);
        var resourceUrl = Url.Action(nameof(BookingsController.GetById), "Bookings", new { id = bookingInfo.Id });
        Response.Headers.Location = resourceUrl;

        return Accepted(bookingInfo);
    }

    /// <summary>
    /// Получить бронь по id
    /// </summary>
    /// <param name="id">id брони</param>
    /// <response code="200">Возвращается в случае успешного ответа</response>
    /// <response code="400">Возвращается, если id пользователя не определился</response>
    /// <response code="401">Возвращается, если пользователь не вошел в систему</response>
    /// <response code="403">Возвращается в случае отсутствия прав на просмотр</response>
    /// <response code="404">Возвращается, если нет брони с данным id</response>
    [HttpGet("{id:Guid}")]
    [ProducesResponseType(typeof(BookingInfo), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [Produces("application/json")]
    public async Task<ActionResult<BookingInfo>> GetById([FromRoute] Guid id)
    {
        var userId = User.GetUserId();

        if (userId == null)
        {
            return BadRequest("Идентификатор пользователя не найден");
        }

        var bookingInfo = await _bookingService.GetBookingByIdAsync(id, userId.Value, User.IsAdmin());
        return Ok(bookingInfo);
    }

    /// <summary>
    /// Отменяет бронь по id
    /// </summary>
    /// <param name="id">id брони</param>
    /// <response code="204">Возвращается в случае успешной отмены</response>
    /// <response code="400">Возвращается, если id пользователя не определился</response>
    /// <response code="401">Возвращается, если пользователь не вошел в систему</response>
    /// <response code="403">Возвращается в случае отсутствия прав на удаление</response>
    /// <response code="404">Возвращается, если нет брони с данным id</response>
    /// <response code="409">Возвращается, если бронь с данным id была отменена/отклонена ранее</response>
    [HttpDelete("{id:Guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingInfo>> Cancel([FromRoute] Guid id)
    {
        var userId = User.GetUserId();

        if (userId == null)
        {
            return BadRequest("Идентификатор пользователя не найден");
        }

        await _bookingService.CancelBooking(id, userId.Value, User.IsAdmin());
        return NoContent();
    }
}
