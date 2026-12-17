using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinic.DTOs;
using VetClinic.Services;
using VetClinic.Models;

namespace VetClinic.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{RoleNames.Admin},{RoleNames.ClinicManager}")]
public class ServicesController : Controller
{
    private readonly IClinicService _clinicService;

    public ServicesController(IClinicService clinicService)
    {
        _clinicService = clinicService;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var services = await _clinicService.GetMedicalServicesAsync(ct: ct);
        return View(services);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View("Upsert", new MedicalServiceUpsertInput());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MedicalServiceUpsertInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Upsert", input);

        var res = await _clinicService.CreateMedicalServiceAsync(input, ct);
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            return View("Upsert", input);
        }

        TempData["SuccessMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var srv = await _clinicService.GetMedicalServiceByIdAsync(id, ct);
        if (srv is null)
            return NotFound();

        return View("Upsert", new MedicalServiceUpsertInput
        {
            Id = srv.Id,
            Name = srv.Name,
            Category = srv.Category,
            Description = srv.Description,
            DurationMinutes = srv.DurationMinutes,
            BasePrice = srv.BasePrice,
            IsActive = srv.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, MedicalServiceUpsertInput input, CancellationToken ct)
    {
        input.Id = id;
        if (!ModelState.IsValid)
            return View("Upsert", input);

        var res = await _clinicService.UpdateMedicalServiceAsync(id, input, ct);
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            return View("Upsert", input);
        }

        TempData["SuccessMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var res = await _clinicService.DeleteMedicalServiceAsync(id, ct);
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }
}
