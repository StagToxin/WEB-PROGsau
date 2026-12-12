using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinic.DTOs;
using VetClinic.Services;
using VetClinic.Models;

namespace VetClinic.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{RoleNames.Admin},{RoleNames.ClinicManager}")]
public class VeterinariansController : Controller
{
    private readonly IVeterinarianService _vetService;
    private readonly IClinicService _clinicService;
    private readonly IResourceAuthorizationService _authz;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserDirectoryService _userDirectory;

    public VeterinariansController(
        IVeterinarianService vetService,
        IClinicService clinicService,
        IResourceAuthorizationService authz,
        ICurrentUserService currentUser,
        IUserDirectoryService userDirectory)
    {
        _vetService = vetService;
        _clinicService = clinicService;
        _authz = authz;
        _currentUser = currentUser;
        _userDirectory = userDirectory;
    }

    public async Task<IActionResult> Index(int? clinicId, CancellationToken ct)
    {
        int? scopedId = clinicId;
        if (!User.IsInRole(RoleNames.Admin) && _currentUser.UserId.HasValue)
        {
            scopedId = await _userDirectory.GetManagedClinicIdAsync(_currentUser.UserId.Value, ct);
        }

        var vets = await _vetService.GetVeterinariansAsync(clinicId: scopedId, ct: ct);
        return View(vets);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        await PopulateLookupsAsync(ct);
        var defaultClinicId = ((List<ClinicDto>)ViewBag.Clinics).FirstOrDefault()?.Id ?? 1;
        return View("Upsert", new VeterinarianUpsertInput { ClinicId = defaultClinicId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VeterinarianUpsertInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(ct);
            return View("Upsert", input);
        }

        var res = await _vetService.CreateAsync(input, ct);
        if (res.StatusCode == 403) return Forbid();
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            await PopulateLookupsAsync(ct);
            return View("Upsert", input);
        }

        TempData["SuccessMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var vet = await _vetService.GetByIdAsync(id, ct);
        if (vet is null)
            return NotFound();

        if (!await _authz.CanManageClinicAsync(vet.ClinicId, ct))
            return Forbid();

        await PopulateLookupsAsync(ct);
        return View("Upsert", new VeterinarianUpsertInput
        {
            Id = vet.Id,
            ClinicId = vet.ClinicId,
            FullName = vet.FullName,
            Title = vet.Title,
            LicenseNumber = vet.LicenseNumber,
            Phone = vet.Phone,
            Email = vet.Email,
            Biography = vet.Biography,
            YearsOfExperience = vet.YearsOfExperience,
            IsActive = vet.IsActive,
            SpecialtyIds = vet.SpecialtyIds.ToList(),
            ServiceIds = vet.ServiceIds.ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VeterinarianUpsertInput input, CancellationToken ct)
    {
        input.Id = id;
        if (!ModelState.IsValid)
        {
            await PopulateLookupsAsync(ct);
            return View("Upsert", input);
        }

        var res = await _vetService.UpdateAsync(id, input, ct);
        if (res.StatusCode == 403) return Forbid();
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            await PopulateLookupsAsync(ct);
            return View("Upsert", input);
        }

        TempData["SuccessMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var res = await _vetService.DeleteAsync(id, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Schedule(int id, CancellationToken ct)
    {
        var vet = await _vetService.GetByIdAsync(id, ct);
        if (vet is null) return NotFound();

        if (!await _authz.CanManageClinicAsync(vet.ClinicId, ct))
            return Forbid();

        return View(vet);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSchedule(VetScheduleInput input, CancellationToken ct)
    {
        var res = await _vetService.AddScheduleAsync(input, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Schedule), new { id = input.VeterinarianId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveSchedule(int scheduleId, int veterinarianId, CancellationToken ct)
    {
        var res = await _vetService.RemoveScheduleAsync(scheduleId, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Schedule), new { id = veterinarianId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddLeave(VetLeaveInput input, CancellationToken ct)
    {
        var res = await _vetService.AddLeaveAsync(input, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Schedule), new { id = input.VeterinarianId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveLeave(int leaveId, int veterinarianId, CancellationToken ct)
    {
        var res = await _vetService.RemoveLeaveAsync(leaveId, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Schedule), new { id = veterinarianId });
    }

    private async Task PopulateLookupsAsync(CancellationToken ct)
    {
        var clinics = await _clinicService.GetClinicsAsync(ct: ct);
        if (!User.IsInRole(RoleNames.Admin) && _currentUser.UserId.HasValue)
        {
            var managedId = await _userDirectory.GetManagedClinicIdAsync(_currentUser.UserId.Value, ct);
            clinics = clinics.Where(c => c.Id == managedId).ToList();
        }

        ViewBag.Clinics = clinics;
        ViewBag.Specialties = await _clinicService.GetSpecialtiesAsync(ct);
        ViewBag.Services = await _clinicService.GetMedicalServicesAsync(activeOnly: true, ct: ct);
    }
}
