using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinic.DTOs;
using VetClinic.Models;
using VetClinic.Services;

namespace VetClinic.Areas.Vet.Controllers;

[Area("Vet")]
[Authorize(Roles = $"{RoleNames.Veterinarian},{RoleNames.ClinicManager},{RoleNames.Admin}")]
public class PatientsController : Controller
{
    private readonly IPetService _petService;
    private readonly IVaccinationService _vaccinationService;
    private readonly IAppointmentService _appointmentService;

    public PatientsController(
        IPetService petService,
        IVaccinationService vaccinationService,
        IAppointmentService appointmentService)
    {
        _petService = petService;
        _vaccinationService = vaccinationService;
        _appointmentService = appointmentService;
    }

    public async Task<IActionResult> Index(string tab = "mine", string? search = null, CancellationToken ct = default)
    {
        bool onlyMine = !string.Equals(tab, "all", StringComparison.OrdinalIgnoreCase);
        ViewBag.ActiveTab = onlyMine ? "mine" : "all";
        ViewBag.Search = search;

        var pets = await _petService.GetPetsForStaffAsync(onlyMine, search, ct);
        return View(pets);
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var petRes = await _petService.GetPetByIdAsync(id, ct);
        if (petRes.StatusCode == 403) return Forbid();
        if (!petRes.Succeeded || petRes.Data is null) return NotFound();

        var scheduleRes = await _vaccinationService.GetScheduleByPetIdAsync(id, ct);
        var catalog = await _vaccinationService.GetCatalogAsync(petRes.Data.Species, ct);
        var myAppts = await _appointmentService.GetAppointmentsForCurrentUserAsync(ct: ct);

        ViewBag.Schedule = scheduleRes.Data;
        ViewBag.Catalog = catalog;
        ViewBag.PetAppointments = myAppts.Where(a => a.PetId == id).ToList();

        return View(petRes.Data);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddWeight(PetWeightInput input, CancellationToken ct)
    {
        var res = await _petService.AddWeightLogAsync(input, ct);
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Details), new { id = input.PetId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddVaccination(PetVaccinationUpsertInput input, CancellationToken ct)
    {
        var res = await _vaccinationService.CreateAsync(input, ct);
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Details), new { id = input.PetId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteVaccination(int id, int petId, CancellationToken ct)
    {
        var res = await _vaccinationService.DeleteAsync(id, ct);
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Details), new { id = petId });
    }
}
