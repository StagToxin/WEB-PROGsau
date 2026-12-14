using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VetClinic.DTOs;
using VetClinic.Services;

namespace VetClinic.Controllers.Api;

[ApiController]
[Route("api/v1/veterinarians")]
[EnableRateLimiting("api")]
public class VeterinariansController : ControllerBase
{
    private readonly IVeterinarianService _vetService;
    private readonly IAppointmentService _appointmentService;

    public VeterinariansController(
        IVeterinarianService vetService,
        IAppointmentService appointmentService)
    {
        _vetService = vetService;
        _appointmentService = appointmentService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<VeterinarianDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? clinicId,
        [FromQuery] int? specialtyId,
        [FromQuery] int? serviceId,
        [FromQuery] string? search,
        CancellationToken ct)
    {
        var vets = await _vetService.GetVeterinariansAsync(
            clinicId,
            specialtyId,
            serviceId,
            search,
            activeOnly: true,
            ct);

        return Ok(vets);
    }

    [HttpGet("available")]
    [ProducesResponseType(typeof(IReadOnlyList<AvailableVetSlotDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAvailable(
        [FromQuery] int serviceId,
        [FromQuery] DateOnly date,
        [FromQuery] int? clinicId,
        [FromQuery] int? petId,
        CancellationToken ct)
    {
        if (serviceId <= 0)
            return BadRequest(new { message = "Geçerli bir serviceId parametresi zorunludur." });

        var res = await _appointmentService.GetAvailableSlotsAsync(serviceId, date, clinicId, petId, ct);
        if (!res.Succeeded)
            return StatusCode(res.StatusCode, new { message = res.Message });

        return Ok(res.Data);
    }
}
