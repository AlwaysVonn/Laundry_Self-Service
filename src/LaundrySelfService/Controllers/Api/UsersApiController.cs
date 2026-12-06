using System.Security.Claims;
using LaundrySelfService.Data;
using LaundrySelfService.Models;
using LaundrySelfService.ViewModels.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Controllers.Api;

[Route("api/v1/users")]
[Authorize(Roles = "Admin")]
public class UsersApiController(AppDbContext db) : ApiControllerBase
{
    private readonly PasswordHasher<User> _hasher = new();

    [HttpGet]
    public async Task<ActionResult<PagedResponse<UserDto>>> List(
        string? q,
        UserRole? role,
        string? sort,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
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

        query = sort switch
        {
            "name_desc" => query.OrderByDescending(u => u.FullName).ThenBy(u => u.UserId),
            "username_asc" => query.OrderBy(u => u.Username),
            "username_desc" => query.OrderByDescending(u => u.Username),
            "role_asc" => query.OrderBy(u => u.Role).ThenBy(u => u.FullName),
            _ => query.OrderBy(u => u.FullName).ThenBy(u => u.UserId)
        };

        var (currentPage, size, skip) = Paging(page, pageSize);
        var total = await query.CountAsync(ct);
        var items = await query
            .Skip(skip)
            .Take(size)
            .ToListAsync(ct);

        return Ok(PagedResponse<UserDto>.Create(
            items.Select(ToDto).ToList(),
            currentPage,
            size,
            total));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserDto>> Get(int id, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == id, ct);
        return user is null ? NotFound() : Ok(ToDto(user));
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> Create(UserCreateRequest request, CancellationToken ct)
    {
        var username = request.Username.Trim();

        if (await db.Users.AnyAsync(u => u.Username == username, ct))
        {
            throw new BusinessRuleException("Username sudah digunakan.");
        }

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Username = username,
            Role = request.Role
        };
        user.PasswordHash = _hasher.HashPassword(user, request.Password);

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = user.UserId }, ToDto(user));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UserUpdateRequest request, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == id, ct)
            ?? throw new KeyNotFoundException("Pengguna tidak ditemukan.");

        var username = request.Username.Trim();

        if (await db.Users.AnyAsync(u => u.Username == username && u.UserId != id, ct))
        {
            throw new BusinessRuleException("Username sudah digunakan.");
        }

        if (user.Role == UserRole.Admin && request.Role != UserRole.Admin &&
            await db.Users.CountAsync(u => u.Role == UserRole.Admin, ct) <= 1)
        {
            throw new BusinessRuleException("Tidak dapat menurunkan role administrator terakhir.");
        }

        user.FullName = request.FullName.Trim();
        user.Username = username;
        user.Role = request.Role;

        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            user.PasswordHash = _hasher.HashPassword(user, request.Password);
        }

        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == id, ct)
            ?? throw new KeyNotFoundException("Pengguna tidak ditemukan.");

        if (CurrentUserId() == id)
        {
            throw new BusinessRuleException("Anda tidak dapat menghapus akun yang sedang digunakan.");
        }

        if (user.Role == UserRole.Admin &&
            await db.Users.CountAsync(u => u.Role == UserRole.Admin, ct) <= 1)
        {
            throw new BusinessRuleException("Administrator terakhir tidak dapat dihapus.");
        }

        if (await db.Transactions.AnyAsync(t => t.UserId == id, ct))
        {
            throw new BusinessRuleException(
                $"Pengguna {user.Username} tidak dapat dihapus karena sudah memiliki riwayat transaksi.");
        }

        db.Users.Remove(user);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private int? CurrentUserId() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private static UserDto ToDto(User user) => new(
        user.UserId,
        user.FullName,
        user.Username,
        user.Role.ToString(),
        Labels.UserRoleLabel(user.Role));
}
