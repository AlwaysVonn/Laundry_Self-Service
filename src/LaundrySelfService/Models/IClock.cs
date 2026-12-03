namespace LaundrySelfService.Models;

public interface IClock
{
    DateTime Now { get; }
}
