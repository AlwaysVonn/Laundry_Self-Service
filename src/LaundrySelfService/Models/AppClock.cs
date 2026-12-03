namespace LaundrySelfService.Models;

public sealed class AppClock : IClock
{
    private static readonly TimeZoneInfo Wib = ResolveWib();

    public DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Wib);

    private static TimeZoneInfo ResolveWib()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Jakarta");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        }
    }
}
