using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinic.DTOs;
using VetClinic.Models;
using VetClinic.Services;

namespace VetClinic.Areas.Member.Controllers;

[Area("Member")]
[Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
public class AppointmentsController : Controller
{
    private readonly IAppointmentService _appointmentService;
    private readonly IPetService _petService;
    private readonly IClinicService _clinicService;

    public AppointmentsController(
        IAppointmentService appointmentService,
        IPetService petService,
        IClinicService clinicService)
    {
        _appointmentService = appointmentService;
        _petService = petService;
        _clinicService = clinicService;
    }

    public async Task<IActionResult> Index(AppointmentStatus? status, CancellationToken ct)
    {
        ViewBag.SelectedStatus = status;
        var list = await _appointmentService.GetAppointmentsForCurrentUserAsync(status, ct: ct);
        return View(list);
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var res = await _appointmentService.GetByIdAsync(id, ct);
        if (res.StatusCode == 403) return Forbid();
        if (!res.Succeeded || res.Data is null) return NotFound();
        return View(res.Data);
    }

    [HttpGet]
    public async Task<IActionResult> Book(int? petId, int? serviceId, CancellationToken ct)
    {
        var pets = await _petService.GetMyPetsAsync(ct);
        if (pets.Count == 0)
        {
            TempData["ErrorMessage"] = "Randevu oluşturmadan önce lütfen evcil hayvanınızı kaydediniz.";
            return RedirectToAction("Create", "Pets");
        }

        var services = await _clinicService.GetMedicalServicesAsync(activeOnly: true, ct: ct);
        var clinics = await _clinicService.GetClinicsAsync(activeOnly: true, ct);

        ViewBag.Pets = pets;
        ViewBag.Services = services;
        ViewBag.Clinics = clinics;
        ViewBag.DefaultDate = GetNextBusinessDateString();

        return View(new CreateAppointmentInput
        {
            PetId = petId ?? pets[0].Id,
            MedicalServiceId = serviceId ?? services.FirstOrDefault()?.Id ?? 1
        });
    }

    [HttpGet]
    public async Task<IActionResult> AvailableSlots(int serviceId, DateOnly date, int? clinicId, int? petId, CancellationToken ct)
    {
        var res = await _appointmentService.GetAvailableSlotsAsync(serviceId, date, clinicId, petId, ct);
        if (!res.Succeeded)
            return BadRequest(new { message = res.Message });

        return Json(res.Data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(CreateAppointmentInput input, CancellationToken ct)
    {
        input.Channel = BookingChannel.Web;
        if (!ModelState.IsValid)
        {
            await PopulateBookingLookupsAsync(ct);
            return View(input);
        }

        var res = await _appointmentService.CreateAppointmentAsync(input, ct);
        if (res.StatusCode == 403) return Forbid();
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            await PopulateBookingLookupsAsync(ct);
            return View(input);
        }

        TempData["SuccessMessage"] = res.Message;
        return RedirectToAction(nameof(Details), new { id = res.Data!.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var res = await _appointmentService.CancelAsync(id, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateBookingLookupsAsync(CancellationToken ct)
    {
        ViewBag.Pets = await _petService.GetMyPetsAsync(ct);
        ViewBag.Services = await _clinicService.GetMedicalServicesAsync(activeOnly: true, ct: ct);
        ViewBag.Clinics = await _clinicService.GetClinicsAsync(activeOnly: true, ct);
        ViewBag.DefaultDate = GetNextBusinessDateString();
    }

    private static string GetNextBusinessDateString()
    {
        var d = DateTime.Today.AddDays(1);
        while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            d = d.AddDays(1);
        return d.ToString("yyyy-MM-dd");
    }
}
