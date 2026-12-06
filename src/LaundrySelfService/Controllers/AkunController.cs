using System.Security.Claims;
using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.Services;
using LaundrySelfService.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers;

public class AkunController(AppDbContext db, LoginThrottle throttle) : Controller
{
    private readonly PasswordHasher<User> _hasher = new();

    [AllowAnonymous]
    [HttpGet("/login")]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Dashboard");
        }

        ViewData["Title"] = "Masuk";
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost("/login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel vm, CancellationToken ct)
    {
        ViewData["Title"] = "Masuk";

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        var username = vm.Username.Trim();
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        if (throttle.IsBlocked(ip, username, out var retryAfter))
        {
            Response.StatusCode = StatusCodes.Status429TooManyRequests;
            var minutes = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalMinutes));
            ModelState.AddModelError(string.Empty,
                $"Terlalu banyak percobaan login. Coba lagi dalam {minutes} menit.");
            return View(vm);
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username, ct);

        if (user is null)
        {
            throttle.RecordFailure(ip, username);
            ModelState.AddModelError(string.Empty, "Username atau password salah.");
            return View(vm);
        }

        var verification = _hasher.VerifyHashedPassword(user, user.PasswordHash, vm.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            throttle.RecordFailure(ip, username);
            ModelState.AddModelError(string.Empty, "Username atau password salah.");
            return View(vm);
        }

        throttle.Reset(ip, username);

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _hasher.HashPassword(user, vm.Password);
            await db.SaveChangesAsync(ct);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.GivenName, user.FullName),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = vm.RememberMe });

        if (!string.IsNullOrWhiteSpace(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
        {
            return LocalRedirect(vm.ReturnUrl);
        }

        return RedirectToAction("Index", "Dashboard");
    }

    [Authorize]
    [HttpPost("/logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect("/login");
    }

    [Authorize]
    [HttpGet("/akun/password")]
    public IActionResult ChangePassword()
    {
        ViewData["Title"] = "Ganti Password";
        return View(new ChangePasswordViewModel());
    }

    [Authorize]
    [HttpPost("/akun/password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel vm, CancellationToken ct)
    {
        ViewData["Title"] = "Ganti Password";

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Redirect("/login");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId, ct);
        if (user is null)
        {
            return Redirect("/login");
        }

        var verification = _hasher.VerifyHashedPassword(user, user.PasswordHash, vm.CurrentPassword);
        if (verification == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(nameof(vm.CurrentPassword), "Password saat ini tidak sesuai.");
            return View(vm);
        }

        user.PasswordHash = _hasher.HashPassword(user, vm.NewPassword);
        await db.SaveChangesAsync(ct);

        TempData["Success"] = "Password berhasil diperbarui.";
        return RedirectToAction("Index", "Dashboard");
    }
}
