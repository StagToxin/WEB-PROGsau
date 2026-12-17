using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinic.DTOs;
using VetClinic.Models;
using VetClinic.Services;

namespace VetClinic.Areas.Member.Controllers;

[Area("Member")]
[Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
public class VaccinationsController : Controller
{
    private readonly IVaccinationService _vaccinationService;
    private readonly IPetService _petService;
    private readonly ICurrentUserService _currentUser;

    public VaccinationsController(
        IVaccinationService vaccinationService,
        IPetService petService,
        ICurrentUserService currentUser)
    {
        _vaccinationService = vaccinationService;
        _petService = petService;
        _currentUser = currentUser;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var list = _currentUser.UserId.HasValue
            ? await _vaccinationService.GetVaccinationsForOwnerAsync(_currentUser.UserId.Value, ct)
            : [];
        return View(list);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? petId, CancellationToken ct)
    {
        var pets = await _petService.GetMyPetsAsync(ct);
        if (pets.Count == 0)
        {
            TempData["ErrorMessage"] = "Aşı kaydı eklemeden önce en az bir evcil hayvan tanımlamalısınız.";
            return RedirectToAction("Create", "Pets");
        }

        ViewBag.Pets = pets;
        ViewBag.Catalog = await _vaccinationService.GetCatalogAsync(ct: ct);

        return View("Upsert", new PetVaccinationUpsertInput
        {
            PetId = petId ?? pets[0].Id
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PetVaccinationUpsertInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Pets = await _petService.GetMyPetsAsync(ct);
            ViewBag.Catalog = await _vaccinationService.GetCatalogAsync(ct: ct);
            return View("Upsert", input);
        }

        var res = await _vaccinationService.CreateAsync(input, ct);
        if (res.StatusCode == 403) return Forbid();
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            ViewBag.Pets = await _petService.GetMyPetsAsync(ct);
            ViewBag.Catalog = await _vaccinationService.GetCatalogAsync(ct: ct);
            return View("Upsert", input);
        }

        TempData["SuccessMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var item = await _vaccinationService.GetByIdAsync(id, ct);
        if (item is null) return Forbid();

        ViewBag.Pets = await _petService.GetMyPetsAsync(ct);
        ViewBag.Catalog = await _vaccinationService.GetCatalogAsync(ct: ct);

        return View("Upsert", new PetVaccinationUpsertInput
        {
            Id = item.Id,
            PetId = item.PetId,
            VaccineCatalogItemId = item.VaccineCatalogItemId,
            AdministeredDate = item.AdministeredDate,
            NextDoseDate = item.NextDoseDate,
            BatchNumber = item.BatchNumber,
            Notes = item.Notes
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PetVaccinationUpsertInput input, CancellationToken ct)
    {
        input.Id = id;
        var res = await _vaccinationService.UpdateAsync(id, input, ct);
        if (res.StatusCode == 403) return Forbid();
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            ViewBag.Pets = await _petService.GetMyPetsAsync(ct);
            ViewBag.Catalog = await _vaccinationService.GetCatalogAsync(ct: ct);
            return View("Upsert", input);
        }

        TempData["SuccessMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var res = await _vaccinationService.DeleteAsync(id, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }
}
