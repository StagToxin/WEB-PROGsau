using VetClinic.Models;

namespace VetClinic.Models;

public class VaccineCatalogItem : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string TargetSpecies { get; set; } = "Tümü";
    public int DefaultIntervalDays { get; set; } = 365;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<PetVaccination> PetVaccinations { get; set; } = new List<PetVaccination>();
}

public class PetVaccination : AuditableEntity
{
    public int PetId { get; set; }
    public int? VaccineCatalogItemId { get; set; }
    public string VaccineName { get; set; } = string.Empty;
    public DateOnly AdministeredDate { get; set; }
    public DateOnly? NextDoseDate { get; set; }
    public string? BatchNumber { get; set; }
    public string? Notes { get; set; }
    public int? AppointmentId { get; set; }
    public int? AdministeredByUserId { get; set; }

    public Pet Pet { get; set; } = null!;
    public VaccineCatalogItem? VaccineCatalogItem { get; set; }
    public Appointment? Appointment { get; set; }
}
