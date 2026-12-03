using LaundrySelfService.Models;
using LaundrySelfService.Services;

namespace LaundrySelfService.Tests;

public class PricingServiceTests
{
    private readonly PricingService _sut = new();

    [Fact]
    public void Price_sums_service_and_items()
    {
        var result = _sut.Price(15000m, new[] { (1, 2, 2000m), (2, 1, 5000m) });

        Assert.Equal(15000m, result.ServicePrice);
        Assert.Equal(2, result.Items.Count);
        Assert.Equal(4000m, result.Items[0].SubTotal);
        Assert.Equal(5000m, result.Items[1].SubTotal);
        Assert.Equal(24000m, result.Total);
    }

    [Fact]
    public void Price_without_items_returns_service_price()
    {
        var result = _sut.Price(22000m, Array.Empty<(int, int, decimal)>());

        Assert.Empty(result.Items);
        Assert.Equal(22000m, result.Total);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Price_rejects_non_positive_quantity(int quantity)
    {
        Assert.Throws<BusinessRuleException>(() =>
            _sut.Price(15000m, new[] { (1, quantity, 2000m) }));
    }

    [Fact]
    public void Price_rejects_negative_service_price()
    {
        Assert.Throws<BusinessRuleException>(() =>
            _sut.Price(-1m, Array.Empty<(int, int, decimal)>()));
    }

    [Fact]
    public void Price_rejects_negative_unit_price()
    {
        Assert.Throws<BusinessRuleException>(() =>
            _sut.Price(15000m, new[] { (1, 1, -2000m) }));
    }
}
