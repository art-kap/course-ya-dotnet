using Events.Application.Dto;
using Events.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Events.Api.Controllers;

/// <summary>
/// Контроллер для обработки HTTP-запросов
/// </summary>
[Authorize]
[ApiController]
[Route("events")]
public class EventsController(IEventService _eventService) : ControllerBase
{
    /// <summary>
    /// Получить список мероприятий по фильтру
    /// </summary>
    /// <response code="200">Возвращается в случае успешного ответа</response>
    [AllowAnonymous]
    [HttpGet]
    [ProducesResponseType(typeof(PaginatedResult), StatusCodes.Status200OK)]
    [Produces("application/json")]
    public async Task<ActionResult<PaginatedResult>> GetAll([FromQuery] EventsQuery query)
    {
        return Ok(await _eventService.GetEventsByQuery(query));
    }

    /// <summary>
    /// Получить мероприятие по id
    /// </summary>
    /// <param name="id">id мероприятия</param>
    /// <response code="200">Возвращается в случае успешного ответа</response>
    /// <response code="404">Возвращается, если нет мероприятия с данным id</response>
    [AllowAnonymous]
    [HttpGet("{id:Guid}")]
    [ProducesResponseType(typeof(EventInfo), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [Produces("application/json")]
    public async Task<ActionResult<EventInfo>> GetById([FromRoute] Guid id)
    {
        return Ok(await _eventService.GetEvent(id));
    }

    /// <summary>
    /// Получить список мероприятий с наибольшей долей проданных мест
    /// </summary>
    /// <response code="200">Возвращается в случае успешного ответа</response>
    [AllowAnonymous]
    [HttpGet("top")]
    [ProducesResponseType(typeof(PaginatedResult), StatusCodes.Status200OK)]
    [Produces("application/json")]
    public async Task<ActionResult<EventInfo[]>> GetTop()
    {
        return Ok(await _eventService.GetTopEvents());
    }

    /// <summary>
    /// Создать мероприятие
    /// </summary>
    /// <param name="eventCreate">Данные мероприятия</param>
    /// <response code="201">Возвращается в случае успешного создания мероприятия</response>
    /// <response code="400">Возвращается, если входные данные некорректны</response>
    /// <response code="401">Возвращается, если пользователь не вошел в систему</response>
    /// <response code="403">Возвращается, если у пользователя нет прав админа</response>
    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ProducesResponseType(typeof(EventInfo), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [Produces("application/json")]
    public async Task<ActionResult<EventInfo>> Post([FromBody] EventCreate eventCreate)
    {
        var responseDto = await _eventService.AddEvent(eventCreate);
        return CreatedAtAction(nameof(GetById), new { id = responseDto.Id }, responseDto);
    }

    /// <summary>
    /// Обновить мероприятие
    /// </summary>
    /// <param name="id">id мероприятия</param>
    /// <param name="eventUpdate">Данные мероприятия</param>
    /// <response code="204">Возвращается в случае успешного обновления мероприятия</response>
    /// <response code="400">Возвращается, если входные данные некорректны</response>
    /// <response code="401">Возвращается, если пользователь не вошел в систему</response>
    /// <response code="403">Возвращается, если у пользователя нет прав админа</response>
    /// <response code="404">Возвращается, если нет мероприятия с данным id</response>
    [Authorize(Roles = "Admin")]
    [HttpPut("{id:Guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [Produces("application/json")]
    public async Task<IActionResult> Put([FromRoute] Guid id, [FromBody] EventUpdate eventUpdate)
    {
        await _eventService.UpdateEvent(id, eventUpdate);
        return NoContent();
    }

    /// <summary>
    /// Удалить мероприятие
    /// </summary>
    /// <param name="id">id мероприятия</param>
    /// <response code="204">Возвращается в случае успешного удаления</response>
    /// <response code="401">Возвращается, если пользователь не вошел в систему</response>
    /// <response code="403">Возвращается, если у пользователя нет прав админа</response>
    /// <response code="404">Возвращается, если нет мероприятия с данным id</response>
    /// <response code="409">Возвращается, если у мероприятия есть бронирования</response>
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:Guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [Produces("application/json")]
    public async Task<IActionResult> Delete([FromRoute] Guid id)
    {
        await _eventService.RemoveEvent(id);
        return NoContent();
    }
}
