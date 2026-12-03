using System.Security.Claims;
using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers;

[Authorize(Roles = "Admin")]
public class PenggunaController(AppDbContext db) : Controller
{
    private readonly PasswordHasher<User> _hasher = new();

    public async Task<IActionResult> Index(string? q, UserRole? role, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(term) ||
                u.Username.ToLower().Contains(term));
        }

        if (role.HasValue)
        {
            query = query.Where(u => u.Role == role.Value);
        }

        ViewData["Title"] = "Pengguna";
        ViewBag.Query = q;
        ViewBag.Role = role?.ToString();

        var users = await query.OrderBy(u => u.FullName).ToListAsync(ct);
        return View(users);
    }

    [HttpGet]
    public IActionResult Create()
    {
        ViewData["Title"] = "Tambah Pengguna";
        return View(new UserFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserFormViewModel vm, CancellationToken ct)
    {
        ViewData["Title"] = "Tambah Pengguna";
        Normalise(vm);

        if (string.IsNullOrWhiteSpace(vm.Password))
        {
            ModelState.AddModelError(nameof(vm.Password), "Password wajib diisi untuk pengguna baru.");
        }

        if (await db.Users.AnyAsync(u => u.Username == vm.Username, ct))
        {
            ModelState.AddModelError(nameof(vm.Username), "Username sudah digunakan.");
        }

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        var user = new User
        {
            FullName = vm.FullName,
            Username = vm.Username,
            Role = vm.Role
        };
        user.PasswordHash = _hasher.HashPassword(user, vm.Password!);

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        TempData["Success"] = $"Pengguna {user.Username} berhasil ditambahkan.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == id, ct);
        if (user is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Edit Pengguna";
        return View(ToForm(user));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, UserFormViewModel vm, CancellationToken ct)
    {
        if (id != vm.UserId)
        {
            return NotFound();
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == id, ct);
        if (user is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Edit Pengguna";
        Normalise(vm);

        if (await db.Users.AnyAsync(u => u.Username == vm.Username && u.UserId != id, ct))
        {
            ModelState.AddModelError(nameof(vm.Username), "Username sudah digunakan.");
        }

        // Downgrading the only administrator would lock everyone out of admin features.
        if (user.Role == UserRole.Admin && vm.Role != UserRole.Admin &&
            await db.Users.CountAsync(u => u.Role == UserRole.Admin, ct) <= 1)
        {
            ModelState.AddModelError(nameof(vm.Role), "Tidak dapat menurunkan role administrator terakhir.");
        }

        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        user.FullName = vm.FullName;
        user.Username = vm.Username;
        user.Role = vm.Role;

        if (!string.IsNullOrWhiteSpace(vm.Password))
        {
            user.PasswordHash = _hasher.HashPassword(user, vm.Password);
        }

        await db.SaveChangesAsync(ct);
        TempData["Success"] = $"Pengguna {user.Username} berhasil diperbarui.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == id, ct);
        if (user is null)
        {
            return NotFound();
        }

        ViewData["Title"] = "Hapus Pengguna";
        ViewBag.IsSelf = CurrentUserId() == id;
        ViewBag.IsLastAdmin = user.Role == UserRole.Admin &&
                              await db.Users.CountAsync(u => u.Role == UserRole.Admin, ct) <= 1;
        ViewBag.HasTransactions = await db.Transactions.AnyAsync(t => t.UserId == id, ct);
        return View(user);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == id, ct);
        if (user is null)
        {
            return NotFound();
        }

        if (CurrentUserId() == id)
        {
            TempData["Error"] = "Anda tidak dapat menghapus akun yang sedang digunakan.";
            return RedirectToAction(nameof(Index));
        }

        if (user.Role == UserRole.Admin &&
            await db.Users.CountAsync(u => u.Role == UserRole.Admin, ct) <= 1)
        {
            TempData["Error"] = "Administrator terakhir tidak dapat dihapus.";
            return RedirectToAction(nameof(Index));
        }

        if (await db.Transactions.AnyAsync(t => t.UserId == id, ct))
        {
            TempData["Error"] = $"Pengguna {user.Username} tidak dapat dihapus karena sudah memiliki riwayat transaksi.";
            return RedirectToAction(nameof(Index));
        }

        db.Users.Remove(user);
        await db.SaveChangesAsync(ct);
        TempData["Success"] = $"Pengguna {user.Username} berhasil dihapus.";
        return RedirectToAction(nameof(Index));
    }

    private int? CurrentUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private static void Normalise(UserFormViewModel vm)
    {
        vm.FullName = vm.FullName.Trim();
        vm.Username = vm.Username.Trim();
    }

    private static UserFormViewModel ToForm(User user) => new()
    {
        UserId = user.UserId,
        FullName = user.FullName,
        Username = user.Username,
        Role = user.Role
    };
}
