using Microsoft.EntityFrameworkCore;

namespace LaundrySelfService.Data;

/// <summary>
/// Helpers for PostgreSQL's xmin optimistic concurrency token. A conflict means
/// another user saved the row between the read and the write, so the caller has
/// to reload before trying again.
/// </summary>
public static class ConcurrencyExtensions
{
    public const string ChangedMessage = "Data telah berubah, muat ulang.";

    /// <summary>
    /// Saves and returns false when the row version no longer matches. The caller
    /// shows <see cref="ChangedMessage"/> and hands the form back to the user.
    /// </summary>
    public static async Task<bool> TrySaveChangesAsync(this DbContext db, CancellationToken ct = default)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    /// <summary>
    /// Trusts the row version that came back from a form or API client instead of
    /// the value read moments ago. That makes a stale edit fail deterministically
    /// even when the conflicting write happened before the request started.
    /// </summary>
    public static void SetOriginalVersion<TEntity>(this DbContext db, TEntity entity, uint? version)
        where TEntity : class
    {
        if (!version.HasValue)
        {
            return;
        }

        var entry = db.Entry(entity);
        entry.Property("Version").OriginalValue = version.Value;

        // Force an UPDATE so the token is actually checked even when no scalar
        // value changed, for example when only a transaction's child rows were
        // edited. Without this EF would skip the row and the conflict would go
        // unnoticed.
        entry.State = EntityState.Modified;
    }
}
