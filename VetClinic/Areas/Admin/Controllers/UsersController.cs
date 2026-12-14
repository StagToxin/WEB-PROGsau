using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinic.Models;
using VetClinic.Services;

namespace VetClinic.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = RoleNames.Admin)]
public class UsersController : Controller
{
    private readonly IUserDirectoryService _userDirectory;
    private readonly IClinicService _clinicService;

    public UsersController(IUserDirectoryService userDirectory, IClinicService clinicService)
    {
        _userDirectory = userDirectory;
        _clinicService = clinicService;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewBag.Clinics = await _clinicService.GetClinicsAsync(ct: ct);
        var users = await _userDirectory.GetAllUsersAsync(ct);
        return View(users);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignClinicManager(int userId, int? clinicId, CancellationToken ct)
    {
        var res = await _userDirectory.AssignClinicManagerAsync(userId, clinicId, ct);
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }
}
