using VetClinic.Models;

namespace VetClinic.Models;

public class Appointment : AuditableEntity
{
    public int ClinicId { get; set; }
    public int PetId { get; set; }
    public int OwnerUserId { get; set; }
    public int VeterinarianId { get; set; }
    public int MedicalServiceId { get; set; }

    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public int DurationMinutes { get; set; }
    public decimal SnapshotPrice { get; set; }

    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;
    public BookingChannel Channel { get; set; } = BookingChannel.Web;

    public string? OwnerNotes { get; set; }
    public string? RejectionReason { get; set; }

    public DateTime? ApprovedAt { get; set; }
    public int? ApprovedByUserId { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }

    public Clinic Clinic { get; set; } = null!;
    public Pet Pet { get; set; } = null!;
    public Veterinarian Veterinarian { get; set; } = null!;
    public MedicalService MedicalService { get; set; } = null!;
    public ConsultationNote? ConsultationNote { get; set; }
    public ICollection<PetVaccination> LinkedVaccinations { get; set; } = new List<PetVaccination>();
}

public class ConsultationNote : AuditableEntity
{
    public int AppointmentId { get; set; }
    public int VeterinarianId { get; set; }

    public string ChiefComplaint { get; set; } = string.Empty;
    public string PhysicalExamFindings { get; set; } = string.Empty;
    public string Diagnosis { get; set; } = string.Empty;
    public string TreatmentApplied { get; set; } = string.Empty;
    public string? Prescription { get; set; }
    public string? OwnerRecommendations { get; set; }
    public string? InternalNotes { get; set; }
    public decimal? RecordedWeightKg { get; set; }

    public Appointment Appointment { get; set; } = null!;
    public Veterinarian Veterinarian { get; set; } = null!;
    public ICollection<ConsultationNoteRevision> Revisions { get; set; } = new List<ConsultationNoteRevision>();
}

public class ConsultationNoteRevision
{
    public int Id { get; set; }
    public int ConsultationNoteId { get; set; }
    public DateTime EditedAt { get; set; } = DateTime.UtcNow;
    public int EditedByUserId { get; set; }
    public string PreviousSnapshotJson { get; set; } = string.Empty;
    public string? ChangeSummary { get; set; }

    public ConsultationNote ConsultationNote { get; set; } = null!;
}
