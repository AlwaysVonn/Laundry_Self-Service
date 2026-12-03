namespace LaundrySelfService.Models;

public class User
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Cashier;

    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
}
