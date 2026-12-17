using VetClinic.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VetClinic.Services;
using VetClinic.DTOs;
using VetClinic.Models;

namespace VetClinic.Services;

public interface IConsultationService
{
    Task<ServiceResult<ConsultationNoteDto>> GetByAppointmentIdAsync(int appointmentId, CancellationToken ct = default);
    Task<ServiceResult<int>> CompleteAndUpsertNoteAsync(ConsultationNoteUpsertInput input, CancellationToken ct = default);
}

public class ConsultationService : IConsultationService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IResourceAuthorizationService _authz;
    private readonly IAuditService _audit;

    public ConsultationService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IResourceAuthorizationService authz,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _authz = authz;
        _audit = audit;
    }

    public async Task<ServiceResult<ConsultationNoteDto>> GetByAppointmentIdAsync(int appointmentId, CancellationToken ct = default)
    {
        if (!await _authz.CanViewAppointmentAsync(appointmentId, ct))
            return ServiceResult<ConsultationNoteDto>.Forbidden();

        var note = await _db.ConsultationNotes
            .AsNoTracking()
            .Include(c => c.Veterinarian)
            .Include(c => c.Revisions)
            .FirstOrDefaultAsync(c => c.AppointmentId == appointmentId, ct);

        if (note is null)
            return ServiceResult<ConsultationNoteDto>.NotFound("Bu randevu için girilmiş muayene notu bulunamadı.");

        var canSeeInternal = await _authz.CanViewInternalNotesAsync(appointmentId, ct);

        var revisions = canSeeInternal
            ? note.Revisions
                .OrderByDescending(r => r.EditedAt)
                .Select(r => new ConsultationRevisionDto(r.Id, r.EditedAt, r.ChangeSummary, r.PreviousSnapshotJson))
                .ToList()
            : [];

        return ServiceResult<ConsultationNoteDto>.Ok(new ConsultationNoteDto(
            note.Id,
            note.AppointmentId,
            note.VeterinarianId,
            $"{note.Veterinarian.Title} {note.Veterinarian.FullName}",
            note.ChiefComplaint,
            note.PhysicalExamFindings,
            note.Diagnosis,
            note.TreatmentApplied,
            note.Prescription,
            note.OwnerRecommendations,
            canSeeInternal ? note.InternalNotes : null,
            note.RecordedWeightKg,
            note.CreatedAt,
            note.UpdatedAt,
            revisions));
    }

    public async Task<ServiceResult<int>> CompleteAndUpsertNoteAsync(
        ConsultationNoteUpsertInput input,
        CancellationToken ct = default)
    {
        if (!await _authz.CanCompleteAppointmentAsync(input.AppointmentId, ct))
            return ServiceResult<int>.Forbidden("Muayene tamamlama ve muayene notu girme yetkisi ilgili veteriner hekime aittir.");

        var appt = await _db.Appointments
            .Include(a => a.Pet)
            .FirstOrDefaultAsync(a => a.Id == input.AppointmentId, ct);

        if (appt is null)
            return ServiceResult<int>.NotFound("Randevu bulunamadı.");

        if (appt.Status is AppointmentStatus.Cancelled or AppointmentStatus.Rejected)
            return ServiceResult<int>.Fail("İptal edilmiş veya reddedilmiş randevuya muayene notu girilemez.");

        // Randevuyu tamamlandı durumuna geçir
        if (appt.Status != AppointmentStatus.Completed)
        {
            appt.Status = AppointmentStatus.Completed;
            appt.CompletedAt = DateTime.UtcNow;
            appt.ApprovedAt ??= DateTime.UtcNow;
            appt.ApprovedByUserId ??= _currentUser.UserId;
        }

        // Muayene sırasında tartım girildiyse hayvanın güncel kilosunu ve geçmiş tablosunu güncelle
        if (input.RecordedWeightKg.HasValue && input.RecordedWeightKg.Value > 0)
        {
            appt.Pet.CurrentWeightKg = input.RecordedWeightKg.Value;
            _db.PetWeightLogs.Add(new PetWeightLog
            {
                PetId = appt.PetId,
                WeightKg = input.RecordedWeightKg.Value,
                MeasuredAt = DateTime.UtcNow,
                Note = $"Muayene tartımı (Randevu #{appt.Id})",
                RecordedByUserId = _currentUser.UserId
            });
        }

        var existing = await _db.ConsultationNotes
            .FirstOrDefaultAsync(c => c.AppointmentId == appt.Id, ct);

        if (existing is null)
        {
            var note = new ConsultationNote
            {
                AppointmentId = appt.Id,
                VeterinarianId = appt.VeterinarianId,
                ChiefComplaint = input.ChiefComplaint.Trim(),
                PhysicalExamFindings = input.PhysicalExamFindings.Trim(),
                Diagnosis = input.Diagnosis.Trim(),
                TreatmentApplied = input.TreatmentApplied.Trim(),
                Prescription = string.IsNullOrWhiteSpace(input.Prescription) ? null : input.Prescription.Trim(),
                OwnerRecommendations = string.IsNullOrWhiteSpace(input.OwnerRecommendations) ? null : input.OwnerRecommendations.Trim(),
                InternalNotes = string.IsNullOrWhiteSpace(input.InternalNotes) ? null : input.InternalNotes.Trim(),
                RecordedWeightKg = input.RecordedWeightKg
            };

            _db.ConsultationNotes.Add(note);
            await _db.SaveChangesAsync(ct);
            await _audit.LogAsync("CompleteWithNote", "ConsultationNote", note.Id.ToString(), $"Randevu #{appt.Id}", ct);
            return ServiceResult<int>.Created(note.Id, "Randevu tamamlandı ve muayene notu kaydedildi.");
        }

        // Düzenlemede eski sürüm saklanır
        var snapshot = JsonSerializer.Serialize(new
        {
            existing.ChiefComplaint,
            existing.PhysicalExamFindings,
            existing.Diagnosis,
            existing.TreatmentApplied,
            existing.Prescription,
            existing.OwnerRecommendations,
            existing.InternalNotes,
            existing.RecordedWeightKg,
            SavedAt = existing.UpdatedAt ?? existing.CreatedAt
        });

        _db.ConsultationNoteRevisions.Add(new ConsultationNoteRevision
        {
            ConsultationNoteId = existing.Id,
            EditedAt = DateTime.UtcNow,
            EditedByUserId = _currentUser.UserId ?? 0,
            PreviousSnapshotJson = snapshot,
            ChangeSummary = string.IsNullOrWhiteSpace(input.ChangeSummary)
                ? "Muayene bulgu ve tedavi bilgileri güncellendi."
                : input.ChangeSummary.Trim()
        });

        existing.ChiefComplaint = input.ChiefComplaint.Trim();
        existing.PhysicalExamFindings = input.PhysicalExamFindings.Trim();
        existing.Diagnosis = input.Diagnosis.Trim();
        existing.TreatmentApplied = input.TreatmentApplied.Trim();
        existing.Prescription = string.IsNullOrWhiteSpace(input.Prescription) ? null : input.Prescription.Trim();
        existing.OwnerRecommendations = string.IsNullOrWhiteSpace(input.OwnerRecommendations) ? null : input.OwnerRecommendations.Trim();
        existing.InternalNotes = string.IsNullOrWhiteSpace(input.InternalNotes) ? null : input.InternalNotes.Trim();
        existing.RecordedWeightKg = input.RecordedWeightKg;

        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("UpdateWithRevision", "ConsultationNote", existing.Id.ToString(), $"Randevu #{appt.Id}", ct);

        return ServiceResult<int>.Ok(existing.Id, "Muayene notu güncellendi ve önceki sürüm arşivlendi.");
    }
}
