using System.ComponentModel.DataAnnotations;

namespace VetClinic.DTOs;

public record PetWeightLogDto(
    int Id,
    decimal WeightKg,
    DateTime MeasuredAt,
    string? Note
);

public record PetDto(
    int Id,
    int OwnerUserId,
    string OwnerName,
    string OwnerEmail,
    string Name,
    string Species,
    string Breed,
    string Gender,
    DateOnly BirthDate,
    string AgeDisplay,
    decimal CurrentWeightKg,
    string? MicrochipNumber,
    bool IsNeutered,
    string? PhotoUrl,
    string? Notes,
    int VaccinationCount,
    int AppointmentCount,
    IReadOnlyList<PetWeightLogDto> WeightHistory
);

public class PetUpsertInput
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Evcil hayvan adı zorunludur.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Ad en az 2 karakter olmalıdır.")]
    [Display(Name = "Evcil Hayvan Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür seçimi zorunludur.")]
    [StringLength(60)]
    [Display(Name = "Tür")]
    public string Species { get; set; } = "Kedi";

    [Required(ErrorMessage = "Irk seçimi zorunludur.")]
    [StringLength(100)]
    [Display(Name = "Irk")]
    public string Breed { get; set; } = "Tekir";

    [StringLength(100)]
    [Display(Name = "Özel Irk Adı (Diğer seçildiyse)")]
    public string? CustomBreed { get; set; }

    [Required(ErrorMessage = "Cinsiyet seçimi zorunludur.")]
    [Display(Name = "Cinsiyet")]
    public string Gender { get; set; } = "Dişi";

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [Display(Name = "Doğum Tarihi")]
    public DateOnly BirthDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddYears(-1));

    [Required(ErrorMessage = "Kilo bilgisi zorunludur.")]
    [Range(typeof(decimal), "0.01", "250", ParseLimitsInInvariantCulture = true, ErrorMessage = "Kilo 0,01 ile 250 kg arasında olmalıdır.")]
    [Display(Name = "Güncel Kilo (kg)")]
    public decimal CurrentWeightKg { get; set; } = 3.5m;

    [StringLength(60)]
    [Display(Name = "Mikroçip Numarası")]
    public string? MicrochipNumber { get; set; }

    [Display(Name = "Kısırlaştırılmış mı?")]
    public bool IsNeutered { get; set; }

    public string? PhotoUrl { get; set; }

    [StringLength(1000)]
    [Display(Name = "Özel Notlar / Alerjiler")]
    public string? Notes { get; set; }
}

public class PetWeightInput
{
    [Required]
    public int PetId { get; set; }

    [Required(ErrorMessage = "Kilo değeri zorunludur.")]
    [Range(typeof(decimal), "0.01", "250", ParseLimitsInInvariantCulture = true, ErrorMessage = "Kilo 0,01 ile 250 kg arasında olmalıdır.")]
    public decimal WeightKg { get; set; }

    [StringLength(250)]
    public string? Note { get; set; }
}

public record VaccineCatalogItemDto(
    int Id,
    string Name,
    string TargetSpecies,
    int DefaultIntervalDays,
    string? Description
);

public record PetVaccinationDto(
    int Id,
    int PetId,
    string PetName,
    string PetSpecies,
    string PetBreed,
    int? VaccineCatalogItemId,
    string VaccineName,
    DateOnly AdministeredDate,
    DateOnly? NextDoseDate,
    int? DaysUntilNextDose,
    bool IsUpcoming,
    bool IsOverdue,
    string? BatchNumber,
    string? Notes,
    int? AppointmentId
);

public record PetVaccinationScheduleDto(
    int PetId,
    string PetName,
    string Species,
    string Breed,
    DateOnly BirthDate,
    IReadOnlyList<PetVaccinationDto> PastVaccinations,
    IReadOnlyList<PetVaccinationDto> UpcomingVaccinations
);

public class PetVaccinationUpsertInput
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    [Display(Name = "Evcil Hayvan")]
    public int PetId { get; set; }

    [Display(Name = "Aşı Kataloğu")]
    public int? VaccineCatalogItemId { get; set; }

    [StringLength(150)]
    [Display(Name = "Katalog Dışı Özel Aşı Adı (Hekim/Yönetici)")]
    public string? CustomVaccineName { get; set; }

    [Required(ErrorMessage = "Uygulama tarihi zorunludur.")]
    [Display(Name = "Yapıldığı Tarih")]
    public DateOnly AdministeredDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Display(Name = "Bir Sonraki Doz Tarihi")]
    public DateOnly? NextDoseDate { get; set; }

    [StringLength(80)]
    [Display(Name = "Seri / Lot No")]
    public string? BatchNumber { get; set; }

    [StringLength(500)]
    [Display(Name = "Notlar")]
    public string? Notes { get; set; }

    [Display(Name = "İlişkili Randevu")]
    public int? AppointmentId { get; set; }
}
