namespace LaundrySelfService.Services;

/// <summary>Machine lifecycle helpers shared by the dashboard and history pages.</summary>
public class MachineService(TransactionService transactions)
{
    public Task FinishAsync(int transactionId, CancellationToken ct) =>
        transactions.FinishAsync(transactionId, ct);
}
