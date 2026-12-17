using System.ComponentModel.DataAnnotations;
using VetClinic.Models;

namespace VetClinic.DTOs;

public record ConsultationRevisionDto(
    int Id,
    DateTime EditedAt,
    string? ChangeSummary,
    string PreviousSnapshotJson
);

public record ConsultationNoteDto(
    int Id,
    int AppointmentId,
    int VeterinarianId,
    string VeterinarianName,
    string ChiefComplaint,
    string PhysicalExamFindings,
    string Diagnosis,
    string TreatmentApplied,
    string? Prescription,
    string? OwnerRecommendations,
    string? InternalNotes,
    decimal? RecordedWeightKg,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<ConsultationRevisionDto> Revisions
);

public class ConsultationNoteUpsertInput
{
    [Required]
    public int AppointmentId { get; set; }

    [Required(ErrorMessage = "Başvuru şikayeti zorunludur.")]
    [StringLength(1000)]
    [Display(Name = "Şikayet / Başvuru Nedeni")]
    public string ChiefComplaint { get; set; } = string.Empty;

    [Required(ErrorMessage = "Fiziksel muayene bulguları zorunludur.")]
    [StringLength(2000)]
    [Display(Name = "Fiziksel Muayene Bulguları")]
    public string PhysicalExamFindings { get; set; } = string.Empty;

    [Required(ErrorMessage = "Teşhis / ön tanı alanı zorunludur.")]
    [StringLength(1000)]
    [Display(Name = "Teşhis / Ön Tanı")]
    public string Diagnosis { get; set; } = string.Empty;

    [Required(ErrorMessage = "Uygulanan tedavi alanı zorunludur.")]
    [StringLength(2000)]
    [Display(Name = "Uygulanan Tedavi ve İşlemler")]
    public string TreatmentApplied { get; set; } = string.Empty;

    [StringLength(1000)]
    [Display(Name = "Reçete / İlaçlar")]
    public string? Prescription { get; set; }

    [StringLength(1000)]
    [Display(Name = "Hayvan Sahibine Öneriler (Sahibine Açık)")]
    public string? OwnerRecommendations { get; set; }

    [StringLength(1000)]
    [Display(Name = "Klinik İçi Gizli Not (Yalnız Hekim ve Yönetime Görünür)")]
    public string? InternalNotes { get; set; }

    [Range(typeof(decimal), "0.01", "250", ParseLimitsInInvariantCulture = true, ErrorMessage = "Kilo 0,01–250 kg aralığında olmalıdır.")]
    [Display(Name = "Muayene Sırasındaki Kilo (kg)")]
    public decimal? RecordedWeightKg { get; set; }

    [StringLength(250)]
    [Display(Name = "Düzenleme Özeti")]
    public string? ChangeSummary { get; set; }
}

public record AppointmentDto(
    int Id,
    int ClinicId,
    string ClinicName,
    int PetId,
    string PetName,
    string PetSpecies,
    string PetBreed,
    int OwnerUserId,
    string OwnerName,
    string OwnerEmail,
    int VeterinarianId,
    string VeterinarianName,
    string VeterinarianTitle,
    int MedicalServiceId,
    string ServiceName,
    DateTime StartTime,
    DateTime EndTime,
    int DurationMinutes,
    decimal SnapshotPrice,
    AppointmentStatus Status,
    string StatusDisplay,
    string StatusBadgeColor,
    BookingChannel Channel,
    string ChannelDisplay,
    string? OwnerNotes,
    string? RejectionReason,
    bool HasConsultationNote,
    ConsultationNoteDto? ConsultationNote
);

public class CreateAppointmentInput
{
    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    [Display(Name = "Evcil Hayvan")]
    public int PetId { get; set; }

    [Display(Name = "Klinik")]
    public int? ClinicId { get; set; }

    [Required(ErrorMessage = "Hizmet seçimi zorunludur.")]
    [Display(Name = "Hizmet")]
    public int MedicalServiceId { get; set; }

    /// <summary>
    /// Null veya 0 ise "Fark Etmez (İlk Uygun Hekim)" seçilmiş demektir.
    /// </summary>
    [Display(Name = "Veteriner Hekim")]
    public int? VeterinarianId { get; set; }

    [Required(ErrorMessage = "Randevu tarihi ve saati zorunludur.")]
    [Display(Name = "Randevu Tarihi ve Saati")]
    public DateTime StartTime { get; set; }

    [StringLength(1000)]
    [Display(Name = "Randevu Notu")]
    public string? OwnerNotes { get; set; }

    public BookingChannel Channel { get; set; } = BookingChannel.Web;
}

public record ServiceRevenueItemDto(
    int ServiceId,
    string ServiceName,
    string Category,
    int TotalAppointments,
    int ApprovedAppointments,
    int CompletedAppointments,
    int PendingAppointments,
    decimal ApprovedRevenue,
    decimal CompletedRevenue,
    decimal TotalConfirmedRevenue
);

public record VetRevenueItemDto(
    int VeterinarianId,
    string VeterinarianName,
    string ClinicName,
    int CompletedCount,
    int ApprovedCount,
    decimal TotalConfirmedRevenue
);

public record RevenueReportResponseDto(
    DateOnly StartDate,
    DateOnly EndDate,
    int? ClinicId,
    int TotalAppointments,
    decimal TotalConfirmedRevenue,
    decimal TotalCompletedRevenue,
    decimal TotalApprovedRevenue,
    IReadOnlyList<ServiceRevenueItemDto> ByService,
    IReadOnlyList<VetRevenueItemDto>? ByVeterinarian
);

public record DashboardSummaryDto(
    int TotalClinics,
    int TotalVeterinarians,
    int TotalPets,
    int TotalAppointments,
    int PendingAppointments,
    int UpcomingVaccinationsCount,
    decimal MonthlyConfirmedRevenue
);

public record PersonalAccessTokenDto(
    int Id,
    string Name,
    string TokenPrefix,
    DateTime CreatedAt,
    DateTime ExpiresAt,
    DateTime? RevokedAt,
    DateTime? LastUsedAt,
    bool IsActive
);

public record CreatedPatResultDto(
    int Id,
    string Name,
    string PlainTextToken,
    DateTime ExpiresAt
);
