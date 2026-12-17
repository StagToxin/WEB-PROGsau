namespace VetClinic.Models;

public static class RoleNames
{
    public const string Admin = "Admin";
    public const string ClinicManager = "KlinikYoneticisi";
    public const string Veterinarian = "Veteriner";
    public const string Member = "Uye";

    public static readonly string[] All =
    [
        Admin,
        ClinicManager,
        Veterinarian,
        Member
    ];
}
