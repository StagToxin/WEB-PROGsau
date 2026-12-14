using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VetClinic.DTOs;
using VetClinic.Security;
using VetClinic.Services;

namespace VetClinic.Controllers.Api;

[ApiController]
[Route("api/v1/pets")]
[Authorize(Policy = AuthSchemes.ApiOrCookiePolicy)]
[EnableRateLimiting("api")]
public class PetsController : ControllerBase
{
    private readonly IVaccinationService _vaccinationService;

    public PetsController(IVaccinationService vaccinationService)
    {
        _vaccinationService = vaccinationService;
    }

    [HttpGet("{petId:int}/vaccinations")]
    [ProducesResponseType(typeof(PetVaccinationScheduleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetVaccinationSchedule(int petId, CancellationToken ct)
    {
        var res = await _vaccinationService.GetScheduleByPetIdAsync(petId, ct);
        if (!res.Succeeded)
            return StatusCode(res.StatusCode, new { message = res.Message });

        return Ok(res.Data);
    }
}
