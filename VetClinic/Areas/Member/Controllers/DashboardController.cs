using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinic.Models;
using VetClinic.Services;

namespace VetClinic.Areas.Member.Controllers;

[Area("Member")]
[Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
public class DashboardController : Controller
{
    private readonly IPetService _petService;
    private readonly IAppointmentService _appointmentService;
    private readonly IVaccinationService _vaccinationService;
    private readonly ICurrentUserService _currentUser;

    public DashboardController(
        IPetService petService,
        IAppointmentService appointmentService,
        IVaccinationService vaccinationService,
        ICurrentUserService currentUser)
    {
        _petService = petService;
        _appointmentService = appointmentService;
        _vaccinationService = vaccinationService;
        _currentUser = currentUser;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var pets = await _petService.GetMyPetsAsync(ct);
        var appointments = await _appointmentService.GetAppointmentsForCurrentUserAsync(ct: ct);
        var vaccines = _currentUser.UserId.HasValue
            ? await _vaccinationService.GetVaccinationsForOwnerAsync(_currentUser.UserId.Value, ct)
            : [];

        ViewBag.Pets = pets;
        ViewBag.Appointments = appointments.Take(6).ToList();
        ViewBag.UpcomingVaccines = vaccines.Where(v => v.NextDoseDate.HasValue).Take(6).ToList();

        return View();
    }
}
