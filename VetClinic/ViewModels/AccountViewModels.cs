using System.ComponentModel.DataAnnotations;
using VetClinic.DTOs;

namespace VetClinic.ViewModels;

public class HomeIndexViewModel
{
    public IReadOnlyList<ClinicDto> Clinics { get; init; } = [];
    public IReadOnlyList<MedicalServiceDto> FeaturedServices { get; init; } = [];
    public IReadOnlyList<VeterinarianDto> FeaturedVeterinarians { get; init; } = [];
}

public class LoginViewModel
{
    [Required(ErrorMessage = "E-posta adresi zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [Display(Name = "E-posta Adresi")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Beni Hatırla")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
    public int? RemainingAttempts { get; set; }
    public bool RequiresTwoFactor { get; set; }

    [Display(Name = "Doğrulama Kodu (6 Haneli)")]
    public string? TwoFactorCode { get; set; }

    public string? InfoMessage { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "Ad soyad en az 3 karakter olmalıdır.")]
    [Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-posta adresi zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [Display(Name = "E-posta Adresi")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Telefon numarası zorunludur.")]
    [StringLength(30, MinimumLength = 10, ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    [Display(Name = "Telefon Numarası")]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Şifre en az 8 karakter olmalı; büyük harf, küçük harf ve rakam içermelidir.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre tekrarı zorunludur.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Şifreler birbiriyle eşleşmiyor.")]
    [Display(Name = "Şifre Tekrarı")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ProfileUpdateInput
{
    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(150, MinimumLength = 3)]
    [Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = string.Empty;

    [StringLength(30)]
    [Display(Name = "Telefon Numarası")]
    public string? PhoneNumber { get; set; }
}

public class ChangePasswordInput
{
    [Required(ErrorMessage = "Mevcut şifrenizi giriniz.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mevcut Şifre")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yeni şifre zorunludur.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Yeni şifre en az 8 karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Yeni Şifre")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yeni şifre tekrarı zorunludur.")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Yeni şifreler eşleşmiyor.")]
    [Display(Name = "Yeni Şifre Tekrarı")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}

public class CreatePatInput
{
    [Required(ErrorMessage = "Anahtar adı zorunludur (ör. VS Code MCP).")]
    [StringLength(120, MinimumLength = 2)]
    public string Name { get; set; } = "VS Code MCP İstemcisi";

    [Range(1, 365)]
    public int ValidDays { get; set; } = 90;
}

public class ProfilePageViewModel
{
    public string Email { get; init; } = string.Empty;
    public IReadOnlyList<string> Roles { get; init; } = [];
    public bool TwoFactorEnabled { get; init; }
    public ProfileUpdateInput Profile { get; init; } = new();
    public ChangePasswordInput PasswordInput { get; init; } = new();
    public CreatePatInput NewTokenInput { get; init; } = new();
    public IReadOnlyList<PersonalAccessTokenDto> Tokens { get; init; } = [];
    public string? NewlyCreatedPlainToken { get; init; }
}
