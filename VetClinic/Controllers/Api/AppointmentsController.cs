using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VetClinic.DTOs;
using VetClinic.Models;
using VetClinic.Security;
using VetClinic.Services;

namespace VetClinic.Controllers.Api;

[ApiController]
[Route("api/v1/appointments")]
[Authorize(Policy = AuthSchemes.ApiOrCookiePolicy)]
[EnableRateLimiting("api")]
public class AppointmentsController : ControllerBase
{
    private readonly IAppointmentService _appointmentService;

    public AppointmentsController(IAppointmentService appointmentService)
    {
        _appointmentService = appointmentService;
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(AppointmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken ct)
    {
        var res = await _appointmentService.GetByIdAsync(id, ct);
        if (!res.Succeeded)
            return StatusCode(res.StatusCode, new { message = res.Message });

        return Ok(res.Data);
    }

    [HttpPost]
    [ProducesResponseType(typeof(AppointmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create([FromBody] CreateAppointmentInput input, CancellationToken ct)
    {
        input.Channel = BookingChannel.Api;
        var res = await _appointmentService.CreateAppointmentAsync(input, ct);
        if (!res.Succeeded || res.Data is null)
            return StatusCode(res.StatusCode, new { message = res.Message });

        return CreatedAtAction(nameof(GetById), new { id = res.Data.Id }, res.Data);
    }
}
