using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinic.DTOs;
using VetClinic.Models;
using VetClinic.Services;

namespace VetClinic.Areas.Member.Controllers;

[Area("Member")]
[Authorize(Roles = $"{RoleNames.Member},{RoleNames.Admin}")]
public class PetsController : Controller
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private readonly IPetService _petService;
    private readonly IVaccinationService _vaccinationService;
    private readonly IAppointmentService _appointmentService;
    private readonly IWebHostEnvironment _env;

    public PetsController(
        IPetService petService,
        IVaccinationService vaccinationService,
        IAppointmentService appointmentService,
        IWebHostEnvironment env)
    {
        _petService = petService;
        _vaccinationService = vaccinationService;
        _appointmentService = appointmentService;
        _env = env;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var pets = await _petService.GetMyPetsAsync(ct);
        return View(pets);
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var res = await _petService.GetPetByIdAsync(id, ct);
        if (res.StatusCode == 403) return Forbid();
        if (!res.Succeeded || res.Data is null) return NotFound();

        var schedule = await _vaccinationService.GetScheduleByPetIdAsync(id, ct);
        var appts = await _appointmentService.GetAppointmentsForCurrentUserAsync(ct: ct);

        ViewBag.Schedule = schedule.Data;
        ViewBag.Appointments = appts.Where(a => a.PetId == id).ToList();

        return View(res.Data);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View("Upsert", new PetUpsertInput());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PetUpsertInput input, IFormFile? photoFile, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View("Upsert", input);

        var photoRes = await SavePhotoIfPresentAsync(photoFile, ct);
        if (photoRes.Error is not null)
        {
            ModelState.AddModelError(string.Empty, photoRes.Error);
            return View("Upsert", input);
        }

        input.PhotoUrl = photoRes.Url;
        var res = await _petService.CreatePetAsync(input, ct: ct);
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            return View("Upsert", input);
        }

        TempData["SuccessMessage"] = res.Message;
        return RedirectToAction(nameof(Details), new { id = res.Data });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var res = await _petService.GetPetByIdAsync(id, ct);
        if (res.StatusCode == 403) return Forbid();
        if (!res.Succeeded || res.Data is null) return NotFound();

        var p = res.Data;
        var knownBreeds = PetCatalog.SpeciesBreeds.TryGetValue(p.Species, out var list) ? list : [];
        var isKnown = knownBreeds.Any(b => string.Equals(b, p.Breed, StringComparison.OrdinalIgnoreCase) && b != "Diğer");

        return View("Upsert", new PetUpsertInput
        {
            Id = p.Id,
            Name = p.Name,
            Species = p.Species,
            Breed = isKnown ? p.Breed : "Diğer",
            CustomBreed = isKnown ? null : p.Breed,
            Gender = p.Gender,
            BirthDate = p.BirthDate,
            CurrentWeightKg = p.CurrentWeightKg,
            MicrochipNumber = p.MicrochipNumber,
            IsNeutered = p.IsNeutered,
            PhotoUrl = p.PhotoUrl,
            Notes = p.Notes
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PetUpsertInput input, IFormFile? photoFile, CancellationToken ct)
    {
        input.Id = id;
        if (!ModelState.IsValid)
            return View("Upsert", input);

        var photoRes = await SavePhotoIfPresentAsync(photoFile, ct);
        if (photoRes.Error is not null)
        {
            ModelState.AddModelError(string.Empty, photoRes.Error);
            return View("Upsert", input);
        }

        if (photoRes.Url is not null)
            input.PhotoUrl = photoRes.Url;

        var res = await _petService.UpdatePetAsync(id, input, ct);
        if (res.StatusCode == 403) return Forbid();
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            return View("Upsert", input);
        }

        TempData["SuccessMessage"] = res.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var res = await _petService.DeletePetAsync(id, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddWeight(PetWeightInput input, CancellationToken ct)
    {
        var res = await _petService.AddWeightLogAsync(input, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Details), new { id = input.PetId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteWeight(int weightLogId, int petId, CancellationToken ct)
    {
        var res = await _petService.DeleteWeightLogAsync(weightLogId, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Details), new { id = petId });
    }

    private async Task<(string? Url, string? Error)> SavePhotoIfPresentAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return (null, null);

        if (file.Length > 3 * 1024 * 1024)
            return (null, "Fotoğraf boyutu en fazla 3 MB olabilir.");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            return (null, "Yalnızca .jpg, .jpeg, .png ve .webp uzantılı fotoğraflar yüklenebilir.");

        var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "pets");
        Directory.CreateDirectory(uploadsDir);

        var fileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(uploadsDir, fileName);

        await using var stream = System.IO.File.Create(fullPath);
        await file.CopyToAsync(stream, ct);

        return ($"/uploads/pets/{fileName}", null);
    }
}
