using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using VetClinic.Services;
using VetClinic.Models;
using VetClinic.Data;
using VetClinic.ViewModels;

namespace VetClinic.Controllers;

public class AccountController : Controller
{
    private const int MaxLoginAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(10);

    private readonly UserManager<AppUser> _userManager;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly IPersonalAccessTokenService _patService;
    private readonly IEmailSenderService _emailSender;
    private readonly IAuditService _audit;
    private readonly IMemoryCache _cache;

    public AccountController(
        UserManager<AppUser> userManager,
        SignInManager<AppUser> signInManager,
        IPersonalAccessTokenService patService,
        IEmailSenderService emailSender,
        IAuditService audit,
        IMemoryCache cache)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _patService = patService;
        _emailSender = emailSender;
        _audit = audit;
        _cache = cache;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToRoleHome();

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        var normalizedEmail = model.Email.Trim().ToLowerInvariant();
        var shadowKey = $"shadow_lock:{normalizedEmail}";

        var user = await _userManager.FindByEmailAsync(normalizedEmail);

        // Kayıtlı olmayan e-postalarda da kullanıcı sızıntısını (enumeration) önlemek için aynı 5 hak / 10 dk kilit sayacı gösterilir
        if (user is null)
        {
            var fails = _cache.GetOrCreate(shadowKey, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = LockoutDuration;
                return 0;
            }) + 1;

            _cache.Set(shadowKey, fails, LockoutDuration);

            if (fails >= MaxLoginAttempts)
            {
                model.RemainingAttempts = 0;
                ModelState.AddModelError(string.Empty, "Çok sayıda hatalı giriş denemesi yapıldı. Güvenliğiniz için giriş 10 dakika süreyle kilitlenmiştir.");
                return View(model);
            }

            model.RemainingAttempts = MaxLoginAttempts - fails;
            ModelState.AddModelError(string.Empty, $"E-posta veya şifre hatalı. Kalan giriş hakkınız: {model.RemainingAttempts}");
            return View(model);
        }

        if (!user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Hesabınız şu anda pasif durumdadır. Lütfen klinik yönetimiyle iletişime geçiniz.");
            return View(model);
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            model.RemainingAttempts = 0;
            ModelState.AddModelError(string.Empty, "Hesabınız 5 hatalı giriş nedeniyle 10 dakika süreyle geçici olarak kilitlenmiştir.");
            return View(model);
        }

        var check = await _signInManager.CheckPasswordSignInAsync(
            user,
            model.Password,
            lockoutOnFailure: true);

        if (check.Succeeded)
        {
            if (user.TwoFactorEnabled)
            {
                if (!model.RequiresTwoFactor || string.IsNullOrWhiteSpace(model.TwoFactorCode))
                {
                    var code = await _userManager.GenerateTwoFactorTokenAsync(user, TokenOptions.DefaultEmailProvider);
                    await _emailSender.SendEmailAsync(
                        normalizedEmail,
                        "PatiKlinik — İki Aşamalı Doğrulama Kodu",
                        $"<p>Giriş doğrulama kodunuz: <strong>{code}</strong></p>",
                        ct);

                    var isDev = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment();
                    model.RequiresTwoFactor = true;
                    model.InfoMessage = isDev
                        ? $"İki aşamalı doğrulama aktif. E-posta adresinize gönderilen 6 haneli kodu giriniz. (Geliştirme ortamı kodu: {code})"
                        : "İki aşamalı doğrulama aktif. E-posta adresinize gönderilen 6 haneli kodu giriniz.";
                    return View(model);
                }

                var validCode = await _userManager.VerifyTwoFactorTokenAsync(
                    user,
                    TokenOptions.DefaultEmailProvider,
                    model.TwoFactorCode.Trim());

                if (!validCode)
                {
                    model.RequiresTwoFactor = true;
                    ModelState.AddModelError(string.Empty, "Doğrulama kodu geçersiz veya süresi dolmuş.");
                    return View(model);
                }
            }

            await EnsureFullNameClaimAsync(user);
            await _signInManager.SignInAsync(user, model.RememberMe);
            await _audit.LogAsync("Login", "AppUser", user.Id.ToString(), user.Email, ct);

            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);

            return await RedirectToRoleHomeForUserAsync(user);
        }

        if (check.IsLockedOut)
        {
            model.RemainingAttempts = 0;
            ModelState.AddModelError(string.Empty, "5 hatalı giriş denemesi sonucunda hesabınız 10 dakika süreyle kilitlendi.");
            return View(model);
        }

        var failedCount = await _userManager.GetAccessFailedCountAsync(user);
        model.RemainingAttempts = Math.Max(0, MaxLoginAttempts - failedCount);
        ModelState.AddModelError(string.Empty, $"E-posta veya şifre hatalı. Kalan giriş hakkınız: {model.RemainingAttempts}");
        return View(model);
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToRoleHome();

        return View(new RegisterViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        var normalizedEmail = model.Email.Trim().ToLowerInvariant();
        var existing = await _userManager.FindByEmailAsync(normalizedEmail);
        if (existing is not null)
        {
            ModelState.AddModelError(nameof(model.Email), "Bu e-posta adresi sistemde zaten kayıtlı.");
            return View(model);
        }

        var user = new AppUser
        {
            UserName = normalizedEmail,
            Email = normalizedEmail,
            FullName = model.FullName.Trim(),
            PhoneNumber = model.PhoneNumber.Trim(),
            EmailConfirmed = true,
            IsActive = true
        };

        var createResult = await _userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            foreach (var error in createResult.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
            return View(model);
        }

        await _userManager.AddToRoleAsync(user, RoleNames.Member);
        await EnsureFullNameClaimAsync(user);

        await _emailSender.SendEmailAsync(
            normalizedEmail,
            "PatiKlinik — Hoş Geldiniz",
            $"<p>Merhaba {user.FullName}, PatiKlinik hayvan sahibi üyeliğiniz başarıyla oluşturuldu.</p>",
            ct);

        await _signInManager.SignInAsync(user, isPersistent: false);
        await _audit.LogAsync("Register", "AppUser", user.Id.ToString(), user.Email, ct);

        TempData["SuccessMessage"] = "Üyeliğiniz başarıyla oluşturuldu. Evcil hayvanınızı ekleyerek randevu alabilirsiniz.";
        return RedirectToAction("Index", "Dashboard", new { area = "Member" });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Profile(CancellationToken ct)
    {
        var vm = await BuildProfileViewModelAsync(ct: ct);
        return vm is null ? RedirectToAction(nameof(Login)) : View(vm);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile([Bind(Prefix = "Profile")] ProfileUpdateInput input, CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return RedirectToAction(nameof(Login));

        if (!ModelState.IsValid)
        {
            var invalidVm = await BuildProfileViewModelAsync(profileOverride: input, ct: ct);
            return View("Profile", invalidVm);
        }

        user.FullName = input.FullName.Trim();
        user.PhoneNumber = input.PhoneNumber?.Trim();
        await _userManager.UpdateAsync(user);
        await EnsureFullNameClaimAsync(user);
        await _signInManager.RefreshSignInAsync(user);

        TempData["SuccessMessage"] = "Profil bilgileriniz güncellendi.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword([Bind(Prefix = "PasswordInput")] ChangePasswordInput input)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return RedirectToAction(nameof(Login));

        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Lütfen şifre alanlarını kurallara uygun doldurunuz.";
            return RedirectToAction(nameof(Profile));
        }

        var res = await _userManager.ChangePasswordAsync(user, input.CurrentPassword, input.NewPassword);
        if (!res.Succeeded)
        {
            TempData["ErrorMessage"] = string.Join(" ", res.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Profile));
        }

        await _signInManager.RefreshSignInAsync(user);
        TempData["SuccessMessage"] = "Şifreniz başarıyla değiştirildi.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleTwoFactor()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return RedirectToAction(nameof(Login));

        var target = !user.TwoFactorEnabled;
        await _userManager.SetTwoFactorEnabledAsync(user, target);
        TempData["SuccessMessage"] = target
            ? "İki aşamalı doğrulama (2FA) tercihiniz etkinleştirildi."
            : "İki aşamalı doğrulama (2FA) kapatıldı.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateToken([Bind(Prefix = "NewTokenInput")] CreatePatInput input, CancellationToken ct)
    {
        var res = await _patService.CreateTokenAsync(input.Name, input.ValidDays, ct);
        if (!res.Succeeded || res.Data is null)
        {
            TempData["ErrorMessage"] = res.Message;
            return RedirectToAction(nameof(Profile));
        }

        TempData["NewPatPlain"] = res.Data.PlainTextToken;
        TempData["SuccessMessage"] = res.Message;
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RevokeToken(int tokenId, CancellationToken ct)
    {
        var res = await _patService.RevokeTokenAsync(tokenId, ct);
        TempData[res.Succeeded ? "SuccessMessage" : "ErrorMessage"] = res.Message;
        return RedirectToAction(nameof(Profile));
    }

    private async Task<ProfilePageViewModel?> BuildProfileViewModelAsync(
        ProfileUpdateInput? profileOverride = null,
        CancellationToken ct = default)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return null;

        var roles = await _userManager.GetRolesAsync(user);
        var tokens = await _patService.GetMyTokensAsync(ct);

        return new ProfilePageViewModel
        {
            Email = user.Email ?? string.Empty,
            Roles = roles.ToList(),
            TwoFactorEnabled = user.TwoFactorEnabled,
            Profile = profileOverride ?? new ProfileUpdateInput
            {
                FullName = user.FullName,
                PhoneNumber = user.PhoneNumber
            },
            Tokens = tokens,
            NewlyCreatedPlainToken = TempData["NewPatPlain"] as string
        };
    }

    private async Task EnsureFullNameClaimAsync(AppUser user)
    {
        var claims = await _userManager.GetClaimsAsync(user);
        var existing = claims.FirstOrDefault(c => c.Type == "full_name");
        if (existing is not null && existing.Value != user.FullName)
        {
            await _userManager.RemoveClaimAsync(user, existing);
            existing = null;
        }

        if (existing is null && !string.IsNullOrWhiteSpace(user.FullName))
        {
            await _userManager.AddClaimAsync(user, new Claim("full_name", user.FullName));
        }
    }

    private IActionResult RedirectToRoleHome()
    {
        if (User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.ClinicManager))
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        if (User.IsInRole(RoleNames.Veterinarian))
            return RedirectToAction("Index", "Dashboard", new { area = "Vet" });
        return RedirectToAction("Index", "Dashboard", new { area = "Member" });
    }

    private async Task<IActionResult> RedirectToRoleHomeForUserAsync(AppUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        if (roles.Contains(RoleNames.Admin) || roles.Contains(RoleNames.ClinicManager))
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        if (roles.Contains(RoleNames.Veterinarian))
            return RedirectToAction("Index", "Dashboard", new { area = "Vet" });
        return RedirectToAction("Index", "Dashboard", new { area = "Member" });
    }
}
