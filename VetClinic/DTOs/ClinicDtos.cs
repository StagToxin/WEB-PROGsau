using System.ComponentModel.DataAnnotations;

namespace VetClinic.DTOs;

public record WorkingIntervalDto(
    int Id,
    DayOfWeek DayOfWeek,
    string DayNameTr,
    string StartTime,
    string EndTime,
    bool IsClosed
);

public record ClinicClosedDayDto(
    int Id,
    DateOnly Date,
    string Reason
);

public record ClinicDto(
    int Id,
    string Name,
    string City,
    string District,
    string Address,
    string Phone,
    string Email,
    string? Description,
    bool IsActive,
    int? ManagerUserId,
    int VeterinarianCount,
    IReadOnlyList<WorkingIntervalDto> WorkingHours,
    IReadOnlyList<ClinicClosedDayDto> ClosedDays
);

public class ClinicUpsertInput
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Klinik adı zorunludur.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Klinik adı 3–150 karakter arasında olmalıdır.")]
    [Display(Name = "Klinik Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "İl bilgisi zorunludur.")]
    [StringLength(80)]
    [Display(Name = "İl")]
    public string City { get; set; } = "Sakarya";

    [Required(ErrorMessage = "İlçe bilgisi zorunludur.")]
    [StringLength(80)]
    [Display(Name = "İlçe")]
    public string District { get; set; } = string.Empty;

    [Required(ErrorMessage = "Açık adres zorunludur.")]
    [StringLength(350)]
    [Display(Name = "Açık Adres")]
    public string Address { get; set; } = string.Empty;

    [Required(ErrorMessage = "Telefon numarası zorunludur.")]
    [StringLength(30)]
    [Display(Name = "Telefon")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-posta adresi zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = string.Empty;

    [StringLength(800)]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }

    [Display(Name = "Aktif Klinik")]
    public bool IsActive { get; set; } = true;

    public List<int> OfferedServiceIds { get; set; } = new();
}

public class WorkingHourInput
{
    public int ClinicId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    public TimeOnly StartTime { get; set; } = new(9, 0);

    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    public TimeOnly EndTime { get; set; } = new(18, 0);

    public bool IsClosed { get; set; }
}

public class ClosedDayInput
{
    public int ClinicId { get; set; }

    [Required(ErrorMessage = "Tarih zorunludur.")]
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(7));

    [Required(ErrorMessage = "Kapalı olma nedeni zorunludur.")]
    [StringLength(200)]
    public string Reason { get; set; } = string.Empty;
}

public record MedicalServiceDto(
    int Id,
    string Name,
    string Category,
    string? Description,
    int DurationMinutes,
    decimal BasePrice,
    bool IsActive
);

public class MedicalServiceUpsertInput
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Hizmet adı en az 2 karakter olmalıdır.")]
    [Display(Name = "Hizmet Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Kategori zorunludur.")]
    [StringLength(80)]
    [Display(Name = "Kategori")]
    public string Category { get; set; } = "Muayene";

    [StringLength(800)]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Süre zorunludur.")]
    [Range(15, 360, ErrorMessage = "Hizmet süresi 15 ile 360 dakika arasında olmalıdır.")]
    [Display(Name = "Süre (Dakika)")]
    public int DurationMinutes { get; set; } = 30;

    [Required(ErrorMessage = "Ücret zorunludur.")]
    [Range(typeof(decimal), "0", "250000", ParseLimitsInInvariantCulture = true, ErrorMessage = "Ücret 0 ile 250.000 ₺ arasında olmalıdır.")]
    [Display(Name = "Ücret (₺)")]
    public decimal BasePrice { get; set; } = 500m;

    [Display(Name = "Aktif Hizmet")]
    public bool IsActive { get; set; } = true;
}

public record SpecialtyDto(
    int Id,
    string Name,
    string? Description,
    string TargetSpeciesCsv
);
