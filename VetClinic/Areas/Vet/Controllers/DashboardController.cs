using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinic.Models;
using VetClinic.Services;

namespace VetClinic.Areas.Vet.Controllers;

[Area("Vet")]
[Authorize(Roles = $"{RoleNames.Veterinarian},{RoleNames.Admin}")]
public class DashboardController : Controller
{
    private readonly IAppointmentService _appointmentService;

    public DashboardController(IAppointmentService appointmentService)
    {
        _appointmentService = appointmentService;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var appointments = await _appointmentService.GetAppointmentsForCurrentUserAsync(ct: ct);
        return View(appointments);
    }

    [HttpGet]
    public async Task<IActionResult> CalendarEvents(CancellationToken ct)
    {
        var appointments = await _appointmentService.GetAppointmentsForCurrentUserAsync(ct: ct);
        var events = appointments
            .Where(a => a.Status != AppointmentStatus.Cancelled && a.Status != AppointmentStatus.Rejected)
            .Select(a => new
            {
                id = a.Id,
                title = $"{a.PetName} — {a.ServiceName}",
                start = a.StartTime.ToString("yyyy-MM-ddTHH:mm:ss"),
                end = a.EndTime.ToString("yyyy-MM-ddTHH:mm:ss"),
                url = Url.Action("Consult", "Appointments", new { area = "Vet", id = a.Id }),
                backgroundColor = a.Status switch
                {
                    AppointmentStatus.Pending => "#d97706",
                    AppointmentStatus.Approved => "#0d9488",
                    AppointmentStatus.Completed => "#16a34a",
                    _ => "#64748b"
                }
            });

        return Json(events);
    }
}
