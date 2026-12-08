using VetClinic.Models;

namespace VetClinic.Models;

public class MedicalService : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "Muayene";
    public string? Description { get; set; }
    public int DurationMinutes { get; set; } = 30;
    public decimal BasePrice { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<ClinicService> ClinicServices { get; set; } = new List<ClinicService>();
    public ICollection<VeterinarianService> VeterinarianServices { get; set; } = new List<VeterinarianService>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}

public class ClinicService
{
    public int ClinicId { get; set; }
    public int MedicalServiceId { get; set; }
    public decimal? CustomPrice { get; set; }
    public bool IsActive { get; set; } = true;

    public Clinic Clinic { get; set; } = null!;
    public MedicalService MedicalService { get; set; } = null!;
}

public class Specialty : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string TargetSpeciesCsv { get; set; } = string.Empty;

    public ICollection<VeterinarianSpecialty> VeterinarianSpecialties { get; set; } = new List<VeterinarianSpecialty>();

    public bool MatchesSpecies(string? species)
    {
        if (string.IsNullOrWhiteSpace(species) || string.IsNullOrWhiteSpace(TargetSpeciesCsv))
            return false;

        return TargetSpeciesCsv
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(s => string.Equals(s, species.Trim(), StringComparison.OrdinalIgnoreCase));
    }
}
