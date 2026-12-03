namespace LaundrySelfService.Models;

public class Payment
{
    public int PaymentId { get; set; }
    public int TransactionId { get; set; }
    public PaymentMethod Method { get; set; }
    public decimal AmountPaid { get; set; }
    public DateTime PaidAt { get; set; }

    public Transaction Transaction { get; set; } = null!;
}
