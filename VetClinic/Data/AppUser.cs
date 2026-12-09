using Microsoft.AspNetCore.Identity;

namespace VetClinic.Data;

public class AppUser : IdentityUser<int>
{
    public string FullName { get; set; } = string.Empty;
    public int? ManagedClinicId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;
}

public class AppRole : IdentityRole<int>
{
    public string? Description { get; set; }

    public AppRole() { }

    public AppRole(string roleName, string? description = null) : base(roleName)
    {
        Description = description;
    }
}
