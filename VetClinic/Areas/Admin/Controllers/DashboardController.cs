using VetClinic.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetClinic.Services;
using VetClinic.Models;

namespace VetClinic.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = $"{RoleNames.Admin},{RoleNames.ClinicManager}")]
public class DashboardController : Controller
{
    private readonly IReportService _reportService;
    private readonly IClinicService _clinicService;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserDirectoryService _userDirectory;
    private readonly AppDbContext _db;

    public DashboardController(
        IReportService reportService,
        IClinicService clinicService,
        ICurrentUserService currentUser,
        IUserDirectoryService userDirectory,
        AppDbContext db)
    {
        _reportService = reportService;
        _clinicService = clinicService;
        _currentUser = currentUser;
        _userDirectory = userDirectory;
        _db = db;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        int? scopedClinicId = null;
        if (!User.IsInRole(RoleNames.Admin) && _currentUser.UserId.HasValue)
        {
            scopedClinicId = await _userDirectory.GetManagedClinicIdAsync(_currentUser.UserId.Value, ct);
        }

        var summary = await _reportService.GetDashboardSummaryAsync(scopedClinicId, ct);
        var clinics = await _clinicService.GetClinicsAsync(ct: ct);
        if (scopedClinicId.HasValue)
            clinics = clinics.Where(c => c.Id == scopedClinicId.Value).ToList();

        ViewBag.Clinics = clinics;
        ViewBag.ScopedClinicId = scopedClinicId;
        ViewBag.DefaultStart = DateOnly.FromDateTime(DateTime.Today.AddDays(-30)).ToString("yyyy-MM-dd");
        ViewBag.DefaultEnd = DateOnly.FromDateTime(DateTime.Today.AddDays(30)).ToString("yyyy-MM-dd");

        if (User.IsInRole(RoleNames.Admin))
        {
            ViewBag.RecentAudits = await _db.AuditLogs.AsNoTracking()
                .OrderByDescending(a => a.CreatedAt)
                .Take(8)
                .ToListAsync(ct);
        }

        return View(summary);
    }
}
