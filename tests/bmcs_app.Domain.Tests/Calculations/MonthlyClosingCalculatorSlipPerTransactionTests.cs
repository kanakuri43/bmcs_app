using bmcs_app.Domain.Calculations;
using bmcs_app.Domain.Entities;
using bmcs_app.Domain.Enums;

namespace bmcs_app.Domain.Tests.Calculations;

/// <summary>伝票単位（都度）（tax_unit=4）の得意先の元帳・月次締めの金額。</summary>
public class MonthlyClosingCalculatorSlipPerTransactionTests
{
    private static readonly DateOnly From = new(2026, 12, 1);
    private static readonly DateOnly To = new(2026, 12, 31);

    [Fact]
    public void 伝票ごとの税額を消費税と税率別内訳に積み上げ入金は明細入金から引く()
    {
        var customer = new Customer
        {
            CustomerCode = "C4", CustomerName = "都度伝票", ClosingDay = 0, TaxUnit = TaxUnit.SlipPerTransaction,
            RoundingType = RoundingType.Floor, PrintRepresentativeFlag = false, BillingCustomerCode = "C4",
            CreatedBy = "T", CreatedAt = DateTime.Now, UpdatedBy = "T", UpdatedAt = DateTime.Now,
        };

        // 伝票A: 標準1,000（税100）＋軽減500（税40）→ 伝票税額140。伝票B: 標準300 → 30。
        var slipA = new[] { NewLine("A", 1, 1000m, TaxCategory.Standard, 10m), NewLine("A", 2, 500m, TaxCategory.Reduced, 8m) };
        var slipB = new[] { NewLine("B", 1, 300m, TaxCategory.Standard, 10m) };
        SalesTaxAmountAssigner.Assign(slipA, RoundingType.Floor);
        SalesTaxAmountAssigner.Assign(slipB, RoundingType.Floor);

        // 伝票Bだけ入金（税込330）。
        var receipt = new DetailReceipt
        {
            DetailReceiptNumber = "R1", LineNumber = 1, ReceiptDate = new DateOnly(2026, 12, 20), CustomerCode = "C4",
            CustomerName = "都度伝票", DepositMethodCode = "CASH", ReceiptAmount = 330m,
            TargetType = DetailReceiptTargetType.SalesLine, TargetSalesSlipNumber = "B", TargetSalesLineNumber = 1,
            AllocatedAmount = 330m, FeeAdjustmentAmount = 0m, AllocationStatus = AllocationStatus.FullyAllocated,
            CreatedBy = "T", CreatedAt = DateTime.Now, UpdatedBy = "T", UpdatedAt = DateTime.Now,
        };
        var cash = new DepositMethod { DepositMethodCode = "CASH", DepositMethodName = "現金", RequiresBankAccount = false, RequiresBillDueDate = false, DisplayOrder = 1, CreatedBy = "T", CreatedAt = DateTime.Now, UpdatedBy = "T", UpdatedAt = DateTime.Now };

        var input = new CustomerLedgerInput(customer, From, To, [.. slipA, .. slipB], [], [], [receipt], [], [cash]);
        var ledger = CustomerLedgerBuilder.Build(input);
        var amounts = MonthlyClosingCalculator.Calculate(input, ledger, previousClosingBalance: null);

        Assert.Equal(1970m - 330m, ledger.ClosingBalance);
        Assert.Equal(1800m, amounts.SalesAmount);
        Assert.Equal(170m, amounts.TaxAmount);
        Assert.Equal(330m, amounts.ReceiptAmount);
        Assert.Equal(1640m, amounts.ClosingBalance);
        Assert.Equal(1300m, amounts.Breakdown.StandardRateTaxableAmount);
        Assert.Equal(130m, amounts.Breakdown.StandardRateTaxAmount);
        Assert.Equal(500m, amounts.Breakdown.ReducedRateTaxableAmount);
        Assert.Equal(40m, amounts.Breakdown.ReducedRateTaxAmount);
    }

    private static Sales NewLine(string slip, short line, decimal amount, TaxCategory category, decimal rate) => new()
    {
        SalesSlipNumber = slip, LineNumber = line, SlipDate = new DateOnly(2026, 12, 10), CustomerCode = "C4",
        TaxUnit = TaxUnit.SlipPerTransaction, CustomerName = "都度伝票", SlipType = SlipType.Sales, ProductCode = "P",
        ProductName = "商品", Quantity = 1m, UnitPrice = amount, Amount = amount, CostPrice = 0m, TaxCategory = category,
        TaxRate = rate, DeliveryNoteIssueCount = 0, BillingStatus = BillingLinkStatus.Unbilled,
        SettlementStatus = SettlementStatus.Unsettled, SettledAmount = 0m,
        CreatedBy = "T", CreatedAt = DateTime.Now, UpdatedBy = "T", UpdatedAt = DateTime.Now,
    };
}
