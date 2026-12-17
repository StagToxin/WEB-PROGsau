using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinic.DTOs;
using VetClinic.Services;
using VetClinic.Models;

namespace VetClinic.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{RoleNames.Admin},{RoleNames.ClinicManager}")]
public class ClinicsController : Controller
{
    private readonly IClinicService _clinicService;
    private readonly IResourceAuthorizationService _authz;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserDirectoryService _userDirectory;

    public ClinicsController(
        IClinicService clinicService,
        IResourceAuthorizationService authz,
        ICurrentUserService currentUser,
        IUserDirectoryService userDirectory)
    {
        _clinicService = clinicService;
        _authz = authz;
        _currentUser = currentUser;
        _userDirectory = userDirectory;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var clinics = await _clinicService.GetClinicsAsync(ct: ct);
        if (!User.IsInRole(RoleNames.Admin) && _currentUser.UserId.HasValue)
        {
            var managedId = await _userDirectory.GetManagedClinicIdAsync(_currentUser.UserId.Value, ct);
            clinics = clinics.Where(c => c.Id == managedId || c.ManagerUserId == _currentUser.UserId.Value).ToList();
        }

        return View(clinics);
    }

    [HttpGet]
    [Authorize(Roles = RoleNames.Admin)]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        ViewBag.AllServices = await _clinicService.GetMedicalServicesAsync(activeOnly: true, ct: ct);
        var allIds = ((List<MedicalServiceDto>)ViewBag.AllServices).Select(s => s.Id).ToList();
        return View("Upsert", new ClinicUpsertInput { OfferedServiceIds = allIds });
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ClinicUpsertInput input, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.AllServices = await _clinicService.GetMedicalServicesAsync(activeOnly: true, ct: ct);
            return View("Upsert", input);
        }

        var res = await _clinicService.CreateClinicAsync(input, ct);
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            ViewBag.AllServices = await _clinicService.GetMedicalServicesAsync(activeOnly: true, ct: ct);
            return View("Upsert", input);
        }

        TempData["SuccessMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        if (!await _authz.CanManageClinicAsync(id, ct))
            return Forbid();

        var clinic = await _clinicService.GetClinicByIdAsync(id, ct);
        if (clinic is null)
            return NotFound();

        ViewBag.AllServices = await _clinicService.GetMedicalServicesAsync(activeOnly: true, ct: ct);
        var offered = await _clinicService.GetClinicOfferedServiceIdsAsync(id, ct);

        return View("Upsert", new ClinicUpsertInput
        {
            Id = clinic.Id,
            Name = clinic.Name,
            City = clinic.City,
            District = clinic.District,
            Address = clinic.Address,
            Phone = clinic.Phone,
            Email = clinic.Email,
            Description = clinic.Description,
            IsActive = clinic.IsActive,
            OfferedServiceIds = offered
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ClinicUpsertInput input, CancellationToken ct)
    {
        if (!await _authz.CanManageClinicAsync(id, ct))
            return Forbid();

        input.Id = id;
        if (!ModelState.IsValid)
        {
            ViewBag.AllServices = await _clinicService.GetMedicalServicesAsync(activeOnly: true, ct: ct);
            return View("Upsert", input);
        }

        var res = await _clinicService.UpdateClinicAsync(id, input, ct);
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            ViewBag.AllServices = await _clinicService.GetMedicalServicesAsync(activeOnly: true, ct: ct);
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
        var res = await _clinicService.DeleteClinicAsync(id, ct);
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Schedule(int id, CancellationToken ct)
    {
        if (!await _authz.CanManageClinicAsync(id, ct))
            return Forbid();

        var clinic = await _clinicService.GetClinicByIdAsync(id, ct);
        return clinic is null ? NotFound() : View(clinic);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddWorkingHour(WorkingHourInput input, CancellationToken ct)
    {
        var res = await _clinicService.AddWorkingHourAsync(input, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Schedule), new { id = input.ClinicId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveWorkingHour(int workingHourId, int clinicId, CancellationToken ct)
    {
        var res = await _clinicService.RemoveWorkingHourAsync(workingHourId, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Schedule), new { id = clinicId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddClosedDay(ClosedDayInput input, CancellationToken ct)
    {
        var res = await _clinicService.AddClosedDayAsync(input, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Schedule), new { id = input.ClinicId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveClosedDay(int closedDayId, int clinicId, CancellationToken ct)
    {
        var res = await _clinicService.RemoveClosedDayAsync(closedDayId, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Schedule), new { id = clinicId });
    }
}
