using VetClinic.Models;

namespace VetClinic.Models;

public class Veterinarian : AuditableEntity
{
    public int UserId { get; set; }
    public int ClinicId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Title { get; set; } = "Vet. Hek.";
    public string LicenseNumber { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Biography { get; set; }
    public int YearsOfExperience { get; set; } = 1;
    public bool IsActive { get; set; } = true;

    public Clinic Clinic { get; set; } = null!;
    public ICollection<VeterinarianSpecialty> VeterinarianSpecialties { get; set; } = new List<VeterinarianSpecialty>();
    public ICollection<VeterinarianService> VeterinarianServices { get; set; } = new List<VeterinarianService>();
    public ICollection<VeterinarianSchedule> Schedules { get; set; } = new List<VeterinarianSchedule>();
    public ICollection<VeterinarianLeave> Leaves { get; set; } = new List<VeterinarianLeave>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}

public class VeterinarianSpecialty
{
    public int VeterinarianId { get; set; }
    public int SpecialtyId { get; set; }

    public Veterinarian Veterinarian { get; set; } = null!;
    public Specialty Specialty { get; set; } = null!;
}

public class VeterinarianService
{
    public int VeterinarianId { get; set; }
    public int MedicalServiceId { get; set; }

    public Veterinarian Veterinarian { get; set; } = null!;
    public MedicalService MedicalService { get; set; } = null!;
}

public class VeterinarianSchedule
{
    public int Id { get; set; }
    public int VeterinarianId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsWorking { get; set; } = true;

    public Veterinarian Veterinarian { get; set; } = null!;
}

public class VeterinarianLeave
{
    public int Id { get; set; }
    public int VeterinarianId { get; set; }
    public DateTime StartDateTime { get; set; }
    public DateTime EndDateTime { get; set; }
    public string Reason { get; set; } = string.Empty;

    public Veterinarian Veterinarian { get; set; } = null!;
}
