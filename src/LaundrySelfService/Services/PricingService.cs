using LaundrySelfService.Models;

namespace LaundrySelfService.Services;

public sealed record PricedItem(int ProductId, int Quantity, decimal UnitPrice, decimal SubTotal);

public sealed record PricedTransaction(decimal ServicePrice, IReadOnlyList<PricedItem> Items, decimal Total);

public class PricingService
{
    public PricedTransaction Price(
        decimal servicePrice,
        IEnumerable<(int ProductId, int Quantity, decimal UnitPrice)> items)
    {
        if (servicePrice < 0)
        {
            throw new BusinessRuleException("Harga layanan tidak boleh negatif.");
        }

        var pricedItems = new List<PricedItem>();
        var total = servicePrice;

        foreach (var (productId, quantity, unitPrice) in items)
        {
            if (quantity <= 0)
            {
                throw new BusinessRuleException("Jumlah produk harus lebih dari 0.");
            }

            if (unitPrice < 0)
            {
                throw new BusinessRuleException("Harga produk tidak boleh negatif.");
            }

            var subTotal = quantity * unitPrice;
            pricedItems.Add(new PricedItem(productId, quantity, unitPrice, subTotal));
            total += subTotal;
        }

        return new PricedTransaction(servicePrice, pricedItems, total);
    }
}
