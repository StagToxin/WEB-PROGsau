using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VetClinic.Data;
using VetClinic.Security;

namespace VetClinic.Controllers.Api;

public record TokenRequestDto(
    [Required, EmailAddress] string Email,
    [Required] string Password
);

public record TokenResponseDto(
    string AccessToken,
    string TokenType,
    DateTime ExpiresAtUtc,
    string Email,
    string FullName,
    IReadOnlyList<string> Roles
);

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting("auth")]
public class AuthController : ControllerBase
{
    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly JwtTokenGenerator _jwtGenerator;

    public AuthController(
        UserManager<AppUser> userManager,
        SignInManager<AppUser> signInManager,
        JwtTokenGenerator jwtGenerator)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _jwtGenerator = jwtGenerator;
    }

    [HttpPost("token")]
    [ProducesResponseType(typeof(TokenResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateToken([FromBody] TokenRequestDto request)
    {
        var user = await _userManager.FindByEmailAsync(request.Email.Trim().ToLowerInvariant());
        if (user is null || !user.IsActive)
            return Unauthorized(new { message = "E-posta veya şifre hatalı." });

        var check = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (check.IsLockedOut)
            return StatusCode(StatusCodes.Status423Locked, new { message = "Hesap geçici olarak kilitlenmiştir." });

        if (!check.Succeeded)
            return Unauthorized(new { message = "E-posta veya şifre hatalı." });

        var roles = await _userManager.GetRolesAsync(user);
        var (token, expiresAt) = _jwtGenerator.GenerateToken(user, roles);

        return Ok(new TokenResponseDto(
            token,
            "Bearer",
            expiresAt,
            user.Email ?? string.Empty,
            user.FullName,
            roles.ToList()));
    }
}
