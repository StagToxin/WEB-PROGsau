using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using VetClinic.Services;
using VetClinic.Data;

namespace VetClinic.Security;

public static class AuthSchemes
{
    public const string McpPat = "McpPatBearer";
    public const string ApiOrCookiePolicy = "ApiOrCookiePolicy";
    public const string McpPolicy = "McpPatPolicy";
}

public class McpPatAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly IPersonalAccessTokenService _patService;
    private readonly UserManager<AppUser> _userManager;

    public McpPatAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IPersonalAccessTokenService patService,
        UserManager<AppUser> userManager)
        : base(options, logger, encoder)
    {
        _patService = patService;
        _userManager = userManager;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("Authorization", out var headerValues))
            return AuthenticateResult.NoResult();

        var header = headerValues.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var rawToken = header["Bearer ".Length..].Trim();
        if (string.IsNullOrWhiteSpace(rawToken))
            return AuthenticateResult.Fail("Bearer erişim anahtarı boş.");

        var userId = await _patService.ValidateTokenAndGetUserIdAsync(rawToken, Context.RequestAborted);
        if (!userId.HasValue)
            return AuthenticateResult.Fail("Geçersiz, süresi dolmuş veya iptal edilmiş kişisel erişim anahtarı.");

        var user = await _userManager.FindByIdAsync(userId.Value.ToString());
        if (user is null || !user.IsActive)
            return AuthenticateResult.Fail("Erişim anahtarı sahibi kullanıcı aktif değil.");

        var roles = await _userManager.GetRolesAsync(user);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Email ?? user.UserName ?? string.Empty),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new("full_name", user.FullName)
        };

        foreach (var role in roles)
            claims.Add(new Claim(ClaimTypes.Role, role));

        var identity = new ClaimsIdentity(claims, AuthSchemes.McpPat);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, AuthSchemes.McpPat);

        return AuthenticateResult.Success(ticket);
    }
}

public static class JwtSigningKeyProvider
{
    // Geliştirme ortamında user-secrets girilmemişse süreç içi rastgele 256-bit anahtar üretir (repoya gizli anahtar yazılmaz!)
    private static readonly byte[] EphemeralDevKey = RandomNumberGenerator.GetBytes(32);

    public static SymmetricSecurityKey GetSigningKey(IConfiguration configuration)
    {
        var configuredKey = configuration["Jwt:SigningKey"];
        if (!string.IsNullOrWhiteSpace(configuredKey) && Encoding.UTF8.GetByteCount(configuredKey) >= 32)
        {
            return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuredKey));
        }

        return new SymmetricSecurityKey(EphemeralDevKey);
    }
}

public class JwtTokenGenerator
{
    private readonly IConfiguration _configuration;

    public JwtTokenGenerator(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public (string Token, DateTime ExpiresAtUtc) GenerateToken(AppUser user, IEnumerable<string> roles)
    {
        var key = JwtSigningKeyProvider.GetSigningKey(_configuration);
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var issuer = _configuration["Jwt:Issuer"] ?? "PatiKlinik.Web";
        var audience = _configuration["Jwt:Audience"] ?? "PatiKlinik.ApiClients";
        var expiryMinutes = int.TryParse(_configuration["Jwt:ExpiryMinutes"], out var m) ? m : 120;
        var expires = DateTime.UtcNow.AddMinutes(expiryMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Name, user.Email ?? string.Empty),
            new("full_name", user.FullName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        foreach (var role in roles)
            claims.Add(new Claim(ClaimTypes.Role, role));

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expires,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
