using VetClinic.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using VetClinic.Services;
using VetClinic.DTOs;
using VetClinic.Models;

namespace VetClinic.Services;

public interface IPersonalAccessTokenService
{
    Task<List<PersonalAccessTokenDto>> GetMyTokensAsync(CancellationToken ct = default);
    Task<ServiceResult<CreatedPatResultDto>> CreateTokenAsync(string name, int validDays = 90, CancellationToken ct = default);
    Task<ServiceResult> RevokeTokenAsync(int tokenId, CancellationToken ct = default);
    Task<int?> ValidateTokenAndGetUserIdAsync(string rawToken, CancellationToken ct = default);
}

public class PersonalAccessTokenService : IPersonalAccessTokenService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public PersonalAccessTokenService(
        AppDbContext db,
        ICurrentUserService currentUser,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<List<PersonalAccessTokenDto>> GetMyTokensAsync(CancellationToken ct = default)
    {
        if (_currentUser.UserId is null)
            return [];

        var uid = _currentUser.UserId.Value;
        var tokens = await _db.PersonalAccessTokens.AsNoTracking()
            .Where(t => t.UserId == uid)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);

        return tokens
            .Select(t => new PersonalAccessTokenDto(
                t.Id,
                t.Name,
                t.TokenPrefix,
                t.CreatedAt,
                t.ExpiresAt,
                t.RevokedAt,
                t.LastUsedAt,
                t.IsActive))
            .ToList();
    }

    public async Task<ServiceResult<CreatedPatResultDto>> CreateTokenAsync(
        string name,
        int validDays = 90,
        CancellationToken ct = default)
    {
        if (_currentUser.UserId is null)
            return ServiceResult<CreatedPatResultDto>.Forbidden();

        if (string.IsNullOrWhiteSpace(name))
            return ServiceResult<CreatedPatResultDto>.Fail("Erişim anahtarı için açıklayıcı bir isim giriniz.");

        validDays = Math.Clamp(validDays, 1, 365);

        var randomBytes = RandomNumberGenerator.GetBytes(24);
        var rawToken = $"vtk_{Convert.ToHexString(randomBytes).ToLowerInvariant()}";
        var prefix = rawToken[..10];
        var hash = ComputeSha256(rawToken);
        var expiresAt = DateTime.UtcNow.AddDays(validDays);

        var entity = new PersonalAccessToken
        {
            UserId = _currentUser.UserId.Value,
            Name = name.Trim(),
            TokenPrefix = prefix,
            TokenHash = hash,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt
        };

        _db.PersonalAccessTokens.Add(entity);
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("CreatePAT", "PersonalAccessToken", entity.Id.ToString(), entity.Name, ct);

        return ServiceResult<CreatedPatResultDto>.Created(
            new CreatedPatResultDto(entity.Id, entity.Name, rawToken, expiresAt),
            "MCP kişisel erişim anahtarı oluşturuldu. Güvenlik nedeniyle bu anahtar yalnızca bir kez gösterilir.");
    }

    public async Task<ServiceResult> RevokeTokenAsync(int tokenId, CancellationToken ct = default)
    {
        if (_currentUser.UserId is null)
            return ServiceResult.Forbidden();

        var token = await _db.PersonalAccessTokens
            .FirstOrDefaultAsync(t => t.Id == tokenId && t.UserId == _currentUser.UserId.Value, ct);

        if (token is null)
            return ServiceResult.NotFound("Erişim anahtarı bulunamadı.");

        token.RevokedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.LogAsync("RevokePAT", "PersonalAccessToken", token.Id.ToString(), token.Name, ct);

        return ServiceResult.Ok("Kişisel erişim anahtarı iptal edildi.");
    }

    public async Task<int?> ValidateTokenAndGetUserIdAsync(string rawToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
            return null;

        var trimmed = rawToken.Trim();
        var hash = ComputeSha256(trimmed);

        var token = await _db.PersonalAccessTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (token is null || !token.IsActive)
            return null;

        token.LastUsedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return token.UserId;
    }

    public static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
