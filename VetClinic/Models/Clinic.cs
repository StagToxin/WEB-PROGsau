using VetClinic.Models;

namespace VetClinic.Models;

public class Clinic : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = "Sakarya";
    public string District { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string TimeZoneId { get; set; } = "Europe/Istanbul";
    public bool IsActive { get; set; } = true;
    public int? ManagerUserId { get; set; }

    public ICollection<ClinicWorkingHour> WorkingHours { get; set; } = new List<ClinicWorkingHour>();
    public ICollection<ClinicClosedDay> ClosedDays { get; set; } = new List<ClinicClosedDay>();
    public ICollection<ClinicService> ClinicServices { get; set; } = new List<ClinicService>();
    public ICollection<Veterinarian> Veterinarians { get; set; } = new List<Veterinarian>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}

public class ClinicWorkingHour
{
    public int Id { get; set; }
    public int ClinicId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsClosed { get; set; }

    public Clinic Clinic { get; set; } = null!;
}

public class ClinicClosedDay
{
    public int Id { get; set; }
    public int ClinicId { get; set; }
    public DateOnly Date { get; set; }
    public string Reason { get; set; } = string.Empty;

    public Clinic Clinic { get; set; } = null!;
}
