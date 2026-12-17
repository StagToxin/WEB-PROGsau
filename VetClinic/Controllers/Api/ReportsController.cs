using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VetClinic.DTOs;
using VetClinic.Security;
using VetClinic.Services;

namespace VetClinic.Controllers.Api;

[ApiController]
[Route("api/v1/reports")]
[Authorize(Policy = AuthSchemes.ApiOrCookiePolicy)]
[EnableRateLimiting("api")]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [HttpGet("services-revenue")]
    [ProducesResponseType(typeof(RevenueReportResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetServiceRevenueReport(
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        [FromQuery] int? clinicId,
        CancellationToken ct)
    {
        var res = await _reportService.GetServiceRevenueReportAsync(startDate, endDate, clinicId, ct);
        if (!res.Succeeded)
            return StatusCode(res.StatusCode, new { message = res.Message });

        return Ok(res.Data);
    }
}
