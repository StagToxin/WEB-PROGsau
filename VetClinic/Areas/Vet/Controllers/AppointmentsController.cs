using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinic.DTOs;
using VetClinic.Models;
using VetClinic.Services;

namespace VetClinic.Areas.Vet.Controllers;

[Area("Vet")]
[Authorize(Roles = $"{RoleNames.Veterinarian},{RoleNames.Admin}")]
public class AppointmentsController : Controller
{
    private readonly IAppointmentService _appointmentService;
    private readonly IConsultationService _consultationService;

    public AppointmentsController(
        IAppointmentService appointmentService,
        IConsultationService consultationService)
    {
        _appointmentService = appointmentService;
        _consultationService = consultationService;
    }

    public async Task<IActionResult> Index(AppointmentStatus? status, CancellationToken ct)
    {
        ViewBag.SelectedStatus = status;
        var list = await _appointmentService.GetAppointmentsForCurrentUserAsync(status, ct: ct);
        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, CancellationToken ct)
    {
        var res = await _appointmentService.ApproveAsync(id, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string rejectionReason, CancellationToken ct)
    {
        var res = await _appointmentService.RejectAsync(id, rejectionReason, ct);
        if (res.StatusCode == 403) return Forbid();
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Consult(int id, CancellationToken ct)
    {
        var apptRes = await _appointmentService.GetByIdAsync(id, ct);
        if (apptRes.StatusCode == 403) return Forbid();
        if (!apptRes.Succeeded || apptRes.Data is null) return NotFound();

        ViewBag.Appointment = apptRes.Data;
        var note = apptRes.Data.ConsultationNote;

        var input = note is not null
            ? new ConsultationNoteUpsertInput
            {
                AppointmentId = id,
                ChiefComplaint = note.ChiefComplaint,
                PhysicalExamFindings = note.PhysicalExamFindings,
                Diagnosis = note.Diagnosis,
                TreatmentApplied = note.TreatmentApplied,
                Prescription = note.Prescription,
                OwnerRecommendations = note.OwnerRecommendations,
                InternalNotes = note.InternalNotes,
                RecordedWeightKg = note.RecordedWeightKg
            }
            : new ConsultationNoteUpsertInput
            {
                AppointmentId = id,
                ChiefComplaint = apptRes.Data.OwnerNotes ?? string.Empty
            };

        return View(input);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Consult(ConsultationNoteUpsertInput input, CancellationToken ct)
    {
        var apptRes = await _appointmentService.GetByIdAsync(input.AppointmentId, ct);
        if (apptRes.StatusCode == 403) return Forbid();
        if (!apptRes.Succeeded || apptRes.Data is null) return NotFound();

        if (!ModelState.IsValid)
        {
            ViewBag.Appointment = apptRes.Data;
            return View(input);
        }

        var res = await _consultationService.CompleteAndUpsertNoteAsync(input, ct);
        if (res.StatusCode == 403) return Forbid();
        if (!res.Succeeded)
        {
            ModelState.AddModelError(string.Empty, res.Message);
            ViewBag.Appointment = apptRes.Data;
            return View(input);
        }

        TempData["SuccessMessage"] = res.Message;
        return RedirectToAction(nameof(Consult), new { id = input.AppointmentId });
    }
}
