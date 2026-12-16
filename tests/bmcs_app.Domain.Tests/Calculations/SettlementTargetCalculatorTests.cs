using bmcs_app.Domain.Calculations;
using bmcs_app.Domain.Entities;
using bmcs_app.Domain.Enums;

namespace bmcs_app.Domain.Tests.Calculations;

public class SettlementTargetCalculatorTests
{
    [Fact]
    public void 伝票単位都度は最終行だけに伝票税額を加える()
    {
        // 伝票A: 1,000 / 500 / 300（伝票税額180）、伝票B: 2,000（伝票税額200）。行の並びは順不同で渡す。
        var lines = new[]
        {
            NewLine(TaxUnit.SlipPerTransaction, "A", 3, 300m, 180m),
            NewLine(TaxUnit.SlipPerTransaction, "A", 1, 1000m, 180m),
            NewLine(TaxUnit.SlipPerTransaction, "B", 1, 2000m, 200m),
            NewLine(TaxUnit.SlipPerTransaction, "A", 2, 500m, 180m),
        };

        var targets = SettlementTargetCalculator.Compute(lines);

        Assert.Equal(1000m, targets[("A", 1)]);
        Assert.Equal(500m, targets[("A", 2)]);
        Assert.Equal(480m, targets[("A", 3)]);
        Assert.Equal(2200m, targets[("B", 1)]);

        // 伝票の対象額の合計は税込合計（税抜合計＋伝票税額）に一致する。
        Assert.Equal(1800m + 180m, targets.Where(t => t.Key.SalesSlipNumber == "A").Sum(t => t.Value));
    }

    [Theory]
    [InlineData(TaxUnit.Invoice, null)]
    [InlineData(TaxUnit.Slip, 180)]
    [InlineData(TaxUnit.Line, null)]
    public void 伝票単位都度以外は金額そのもの(TaxUnit taxUnit, int? slipTaxAmount)
    {
        var lines = new[]
        {
            NewLine(taxUnit, "A", 1, 1000m, slipTaxAmount),
            NewLine(taxUnit, "A", 2, 800m, slipTaxAmount),
        };

        var targets = SettlementTargetCalculator.Compute(lines);

        Assert.Equal(1000m, targets[("A", 1)]);
        Assert.Equal(800m, targets[("A", 2)]);
    }

    private static Sales NewLine(TaxUnit taxUnit, string slipNumber, short lineNumber, decimal amount, decimal? slipTaxAmount) => new()
    {
        SalesSlipNumber = slipNumber,
        LineNumber = lineNumber,
        SlipDate = new DateOnly(2026, 12, 1),
        CustomerCode = "CUS001",
        TaxUnit = taxUnit,
        CustomerName = "テスト得意先",
        SlipType = SlipType.Sales,
        ProductCode = "PRD001",
        ProductName = "テスト商品",
        Quantity = 1m,
        UnitPrice = amount,
        Amount = amount,
        CostPrice = 0m,
        TaxCategory = TaxCategory.Standard,
        TaxRate = 10m,
        SlipTaxAmount = slipTaxAmount,
        DeliveryNoteIssueCount = 0,
        BillingStatus = BillingLinkStatus.Unbilled,
        SettlementStatus = SettlementStatus.Unsettled,
        SettledAmount = 0m,
        CreatedBy = "TEST",
        CreatedAt = DateTime.Now,
        UpdatedBy = "TEST",
        UpdatedAt = DateTime.Now,
    };
}
