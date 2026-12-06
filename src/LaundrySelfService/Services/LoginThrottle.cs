using Microsoft.Extensions.Caching.Memory;

namespace LaundrySelfService.Services;

/// <summary>
/// In-memory failed-login tracker. Five failures for the same IP and username
/// block further attempts for fifteen minutes without counting successful logins.
/// </summary>
public sealed class LoginThrottle(IMemoryCache cache)
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    public bool IsBlocked(string? ip, string username, out TimeSpan retryAfter)
    {
        retryAfter = TimeSpan.Zero;

        if (!cache.TryGetValue(Key(ip, username), out Attempt? attempt) || attempt is null)
        {
            return false;
        }

        lock (attempt)
        {
            if (attempt.Count < MaxFailures)
            {
                return false;
            }

            var remaining = attempt.ExpiresAt - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                return false;
            }

            retryAfter = remaining;
            return true;
        }
    }

    public void RecordFailure(string? ip, string username)
    {
        var key = Key(ip, username);
        var expiresAt = DateTimeOffset.UtcNow + Window;

        var attempt = cache.GetOrCreate(key, _ => new Attempt());
        if (attempt is null)
        {
            return;
        }

        lock (attempt)
        {
            attempt.Count++;
            attempt.ExpiresAt = expiresAt;
        }

        cache.Set(key, attempt, Window);
    }

    public void Reset(string? ip, string username) => cache.Remove(Key(ip, username));

    private static string Key(string? ip, string username) =>
        $"{ip ?? "unknown"}|{username.Trim().ToLowerInvariant()}";

    private sealed class Attempt
    {
        public int Count { get; set; }
        public DateTimeOffset ExpiresAt { get; set; }
    }
}
