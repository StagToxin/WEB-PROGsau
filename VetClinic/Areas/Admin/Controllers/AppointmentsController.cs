using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinic.Models;
using VetClinic.Services;

namespace VetClinic.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{RoleNames.Admin},{RoleNames.ClinicManager}")]
public class AppointmentsController : Controller
{
    private readonly IAppointmentService _appointmentService;

    public AppointmentsController(IAppointmentService appointmentService)
    {
        _appointmentService = appointmentService;
    }

    public async Task<IActionResult> Index(AppointmentStatus? status, int? clinicId, CancellationToken ct)
    {
        ViewBag.SelectedStatus = status;
        var list = await _appointmentService.GetAppointmentsForCurrentUserAsync(status, clinicId, ct: ct);
        return View(list);
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var res = await _appointmentService.GetByIdAsync(id, ct);
        if (res.StatusCode == 403) return Forbid();
        if (!res.Succeeded || res.Data is null) return NotFound();
        return View(res.Data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        var res = await _appointmentService.ApproveAsync(id, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string rejectionReason, CancellationToken ct)
    {
        var res = await _appointmentService.RejectAsync(id, rejectionReason, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var res = await _appointmentService.DeleteAsync(id, ct);
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }
}
