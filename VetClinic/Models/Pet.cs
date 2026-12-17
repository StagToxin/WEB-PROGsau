using VetClinic.Models;

namespace VetClinic.Models;

public class Pet : AuditableEntity
{
    public int OwnerUserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Species { get; set; } = "Kedi";
    public string Breed { get; set; } = "Tekir";
    public string Gender { get; set; } = "Bilinmiyor";
    public DateOnly BirthDate { get; set; }
    public decimal CurrentWeightKg { get; set; }
    public string? MicrochipNumber { get; set; }
    public bool IsNeutered { get; set; }
    public string? PhotoUrl { get; set; }
    public string? Notes { get; set; }

    public ICollection<PetWeightLog> WeightLogs { get; set; } = new List<PetWeightLog>();
    public ICollection<PetVaccination> Vaccinations { get; set; } = new List<PetVaccination>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}

public class PetWeightLog
{
    public int Id { get; set; }
    public int PetId { get; set; }
    public decimal WeightKg { get; set; }
    public DateTime MeasuredAt { get; set; } = DateTime.UtcNow;
    public string? Note { get; set; }
    public int? RecordedByUserId { get; set; }

    public Pet Pet { get; set; } = null!;
}
