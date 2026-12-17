using Microsoft.AspNetCore.Mvc;
using VetClinic.Services;
using VetClinic.ViewModels;

namespace VetClinic.Controllers;

public class HomeController : Controller
{
    private readonly IClinicService _clinicService;
    private readonly IVeterinarianService _vetService;

    public HomeController(IClinicService clinicService, IVeterinarianService vetService)
    {
        _clinicService = clinicService;
        _vetService = vetService;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var clinics = await _clinicService.GetClinicsAsync(activeOnly: true, ct);
        var services = await _clinicService.GetMedicalServicesAsync(activeOnly: true, ct: ct);
        var vets = await _vetService.GetVeterinariansAsync(activeOnly: true, ct: ct);

        return View(new HomeIndexViewModel
        {
            Clinics = clinics,
            FeaturedServices = services.Take(6).ToList(),
            FeaturedVeterinarians = vets.Take(4).ToList()
        });
    }

    public async Task<IActionResult> Services(int? clinicId, CancellationToken ct)
    {
        ViewBag.Clinics = await _clinicService.GetClinicsAsync(activeOnly: true, ct);
        ViewBag.SelectedClinicId = clinicId;
        var services = await _clinicService.GetMedicalServicesAsync(activeOnly: true, clinicId: clinicId, ct: ct);
        return View(services);
    }

    public async Task<IActionResult> Veterinarians(int? clinicId, int? specialtyId, string? search, CancellationToken ct)
    {
        ViewBag.Clinics = await _clinicService.GetClinicsAsync(activeOnly: true, ct);
        ViewBag.Specialties = await _clinicService.GetSpecialtiesAsync(ct);
        ViewBag.SelectedClinicId = clinicId;
        ViewBag.SelectedSpecialtyId = specialtyId;
        ViewBag.Search = search;

        var vets = await _vetService.GetVeterinariansAsync(clinicId, specialtyId, null, search, activeOnly: true, ct);
        return View(vets);
    }

    public IActionResult AccessDenied()
    {
        Response.StatusCode = 403;
        return View();
    }

    public IActionResult Error(int? statusCode = null)
    {
        ViewBag.StatusCode = statusCode ?? Response.StatusCode;
        return View();
    }
}
