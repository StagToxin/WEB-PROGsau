using System.Net;
using System.Net.Mail;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using VetClinic.Services;
using VetClinic.Models;
using VetClinic.Data;

namespace VetClinic.Services;

public class UserDirectoryService : IUserDirectoryService
{
    private readonly UserManager<AppUser> _userManager;
    private readonly AppDbContext _db;

    public UserDirectoryService(UserManager<AppUser> userManager, AppDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    public async Task<UserSummaryDto?> GetUserByIdAsync(int userId, CancellationToken ct = default)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return null;

        var roles = await _userManager.GetRolesAsync(user);
        var lockedOut = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow;

        return new UserSummaryDto(
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            user.PhoneNumber,
            roles.ToList(),
            user.ManagedClinicId,
            user.TwoFactorEnabled,
            lockedOut);
    }

    public async Task<Dictionary<int, UserSummaryDto>> GetUsersByIdsAsync(IEnumerable<int> userIds, CancellationToken ct = default)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0) return new Dictionary<int, UserSummaryDto>();

        var users = await _db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToListAsync(ct);

        var userRoles = await (
            from ur in _db.UserRoles
            join r in _db.Roles on ur.RoleId equals r.Id
            where ids.Contains(ur.UserId)
            select new { ur.UserId, RoleName = r.Name ?? string.Empty }
        ).ToListAsync(ct);

        var roleLookup = userRoles
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.RoleName).ToList());

        return users.ToDictionary(
            u => u.Id,
            u => new UserSummaryDto(
                u.Id,
                u.Email ?? string.Empty,
                u.FullName,
                u.PhoneNumber,
                roleLookup.TryGetValue(u.Id, out var r) ? r : [],
                u.ManagedClinicId,
                u.TwoFactorEnabled,
                u.LockoutEnd.HasValue && u.LockoutEnd.Value > DateTimeOffset.UtcNow));
    }

    public async Task<List<UserSummaryDto>> GetAllUsersAsync(CancellationToken ct = default)
    {
        var ids = await _db.Users.AsNoTracking().OrderBy(u => u.Id).Select(u => u.Id).ToListAsync(ct);
        var dict = await GetUsersByIdsAsync(ids, ct);
        return ids.Where(dict.ContainsKey).Select(id => dict[id]).ToList();
    }

    public async Task<int?> GetManagedClinicIdAsync(int userId, CancellationToken ct = default)
    {
        return await _db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.ManagedClinicId)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<ServiceResult<int>> CreateStaffUserAsync(
        string email,
        string fullName,
        string phone,
        string password,
        string role,
        int? managedClinicId = null,
        CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var existing = await _userManager.FindByEmailAsync(normalized);
        if (existing is not null)
        {
            if (!await _userManager.IsInRoleAsync(existing, role))
                await _userManager.AddToRoleAsync(existing, role);

            if (managedClinicId.HasValue)
            {
                existing.ManagedClinicId = managedClinicId;
                await _userManager.UpdateAsync(existing);
            }

            return ServiceResult<int>.Ok(existing.Id, "Mevcut kullanıcı hesabı ilişkilendirildi.");
        }

        var user = new AppUser
        {
            UserName = normalized,
            Email = normalized,
            FullName = fullName.Trim(),
            PhoneNumber = phone.Trim(),
            EmailConfirmed = true,
            ManagedClinicId = managedClinicId,
            IsActive = true
        };

        var createResult = await _userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            var errors = string.Join(" ", createResult.Errors.Select(e => e.Description));
            return ServiceResult<int>.Fail($"Kullanıcı oluşturulamadı: {errors}");
        }

        await _userManager.AddToRoleAsync(user, role);
        return ServiceResult<int>.Created(user.Id, "Personel hesabı oluşturuldu.");
    }

    public async Task<ServiceResult> AssignClinicManagerAsync(int userId, int? clinicId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId.ToString());
        if (user is null)
            return ServiceResult.NotFound("Kullanıcı bulunamadı.");

        var previouslyManaged = await _db.Clinics
            .Where(c => c.ManagerUserId == userId)
            .ToListAsync(ct);

        foreach (var prev in previouslyManaged)
            prev.ManagerUserId = null;

        user.ManagedClinicId = clinicId;

        if (clinicId.HasValue)
        {
            var targetClinic = await _db.Clinics.FirstOrDefaultAsync(c => c.Id == clinicId.Value, ct);
            if (targetClinic is null)
                return ServiceResult.NotFound("Seçilen klinik bulunamadı.");

            targetClinic.ManagerUserId = userId;

            if (!await _userManager.IsInRoleAsync(user, Models.RoleNames.ClinicManager))
                await _userManager.AddToRoleAsync(user, Models.RoleNames.ClinicManager);
        }
        else
        {
            if (await _userManager.IsInRoleAsync(user, Models.RoleNames.ClinicManager))
                await _userManager.RemoveFromRoleAsync(user, Models.RoleNames.ClinicManager);

            var remainingRoles = await _userManager.GetRolesAsync(user);
            if (remainingRoles.Count == 0)
                await _userManager.AddToRoleAsync(user, Models.RoleNames.Member);
        }

        await _userManager.UpdateAsync(user);
        await _userManager.UpdateSecurityStampAsync(user);
        await _db.SaveChangesAsync(ct);

        return ServiceResult.Ok(clinicId.HasValue
            ? "Klinik yöneticisi ataması kaydedildi."
            : "Klinik yöneticisi ataması ve rol etiketi kaldırıldı.");
    }
}

public class AuditService : IAuditService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public AuditService(AppDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task LogAsync(string action, string entityName, string? entityId = null, string? details = null, CancellationToken ct = default)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = _currentUser.UserId,
            UserEmail = _currentUser.Email,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            Details = details,
            IpAddress = _currentUser.IpAddress,
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(ct);
    }
}

public class FallbackEmailSenderService : IEmailSenderService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<FallbackEmailSenderService> _logger;

    public FallbackEmailSenderService(IConfiguration configuration, ILogger<FallbackEmailSenderService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendEmailAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        var host = _configuration["Smtp:Host"];
        var user = _configuration["Smtp:Username"];
        var password = _configuration["Smtp:Password"];
        var from = _configuration["Smtp:From"] ?? user;

        if (!string.IsNullOrWhiteSpace(host) && !string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(password))
        {
            try
            {
                var port = int.TryParse(_configuration["Smtp:Port"], out var p) ? p : 587;
                using var client = new SmtpClient(host, port)
                {
                    EnableSsl = true,
                    Credentials = new NetworkCredential(user, password)
                };

                using var message = new MailMessage(from!, toEmail, subject, htmlBody)
                {
                    IsBodyHtml = true
                };

                await client.SendMailAsync(message, ct);
                _logger.LogInformation("E-posta SMTP üzerinden gönderildi: {ToEmail} - {Subject}", toEmail, subject);
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "SMTP gönderimi başarısız oldu, yerel günlük kaydına düşülüyor: {ToEmail}", toEmail);
            }
        }

        _logger.LogInformation("[E-POSTA SİMÜLASYONU] Alıcı: {ToEmail} | Konu: {Subject}", toEmail, subject);
    }
}
