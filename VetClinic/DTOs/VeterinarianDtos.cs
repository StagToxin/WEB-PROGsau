using System.ComponentModel.DataAnnotations;

namespace VetClinic.DTOs;

public record VeterinarianScheduleDto(
    int Id,
    DayOfWeek DayOfWeek,
    string DayNameTr,
    string StartTime,
    string EndTime,
    bool IsWorking
);

public record VeterinarianLeaveDto(
    int Id,
    DateTime StartDateTime,
    DateTime EndDateTime,
    string Reason
);

public record VeterinarianDto(
    int Id,
    int UserId,
    int ClinicId,
    string ClinicName,
    string FullName,
    string Title,
    string LicenseNumber,
    string Phone,
    string Email,
    string? Biography,
    int YearsOfExperience,
    bool IsActive,
    IReadOnlyList<string> Specialties,
    IReadOnlyList<int> SpecialtyIds,
    IReadOnlyList<string> Services,
    IReadOnlyList<int> ServiceIds,
    IReadOnlyList<VeterinarianScheduleDto> Schedules,
    IReadOnlyList<VeterinarianLeaveDto> Leaves
);

public class VeterinarianUpsertInput
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Klinik seçimi zorunludur.")]
    [Display(Name = "Görevli Olduğu Klinik")]
    public int ClinicId { get; set; }

    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(150, MinimumLength = 3)]
    [Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ünvan zorunludur.")]
    [StringLength(60)]
    [Display(Name = "Ünvan")]
    public string Title { get; set; } = "Vet. Hek.";

    [Required(ErrorMessage = "Oda sicil / diploma numarası zorunludur.")]
    [StringLength(60)]
    [Display(Name = "Sicil No")]
    public string LicenseNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Telefon numarası zorunludur.")]
    [StringLength(30)]
    [Display(Name = "Telefon")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-posta adresi zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [Display(Name = "Kurumsal E-posta")]
    public string Email { get; set; } = string.Empty;

    [StringLength(100, MinimumLength = 8, ErrorMessage = "Şifre en az 8 karakter olmalıdır.")]
    [Display(Name = "Başlangıç Şifresi (Yeni Kayıt)")]
    public string? InitialPassword { get; set; }

    [Range(0, 60, ErrorMessage = "Deneyim süresi 0–60 yıl aralığında olmalıdır.")]
    [Display(Name = "Deneyim (Yıl)")]
    public int YearsOfExperience { get; set; } = 3;

    [StringLength(1000)]
    [Display(Name = "Özgeçmiş")]
    public string? Biography { get; set; }

    [Display(Name = "Aktif Görevde")]
    public bool IsActive { get; set; } = true;

    public List<int> SpecialtyIds { get; set; } = new();
    public List<int> ServiceIds { get; set; } = new();
}

public class VetScheduleInput
{
    public int VeterinarianId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; } = new(9, 0);
    public TimeOnly EndTime { get; set; } = new(18, 0);
    public bool IsWorking { get; set; } = true;
}

public class VetLeaveInput
{
    public int VeterinarianId { get; set; }

    [Required(ErrorMessage = "Başlangıç tarihi zorunludur.")]
    public DateTime StartDateTime { get; set; } = DateTime.Today.AddDays(3).AddHours(9);

    [Required(ErrorMessage = "Bitiş tarihi zorunludur.")]
    public DateTime EndDateTime { get; set; } = DateTime.Today.AddDays(3).AddHours(18);

    [Required(ErrorMessage = "İzin açıklaması zorunludur.")]
    [StringLength(250)]
    public string Reason { get; set; } = string.Empty;
}

public record AvailableVetSlotDto(
    int VeterinarianId,
    string VeterinarianName,
    string Title,
    int ClinicId,
    string ClinicName,
    bool MatchesPetSpeciesSpecialty,
    IReadOnlyList<string> Specialties,
    IReadOnlyList<string> AvailableTimes
);
