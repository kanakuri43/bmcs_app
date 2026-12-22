using bmcs_app.Domain.Entities;
using bmcs_app.Domain.Enums;

namespace bmcs_app.Domain.Tests.Entities;

public class BankAccountTests
{
    [Theory]
    [InlineData("鶴岡", "鶴岡支店")]
    [InlineData("本店", "本店")]
    [InlineData("鶴岡支店", "鶴岡支店")]
    [InlineData("本店営業部", "本店営業部")]
    [InlineData("県庁出張所", "県庁出張所")]
    public void 支店名は店舗の種類が無いときだけ支店を補う(string branchName, string expected)
    {
        var account = new BankAccount
        {
            BankAccountCode = "1",
            BankName = "山形銀行",
            BranchName = branchName,
            AccountType = BankAccountType.Ordinary,
            AccountNumber = "9999999",
            AccountHolderName = "テスト",
            DisplayOrder = 1,
            CreatedBy = "TEST",
            CreatedAt = default,
            UpdatedBy = "TEST",
            UpdatedAt = default,
        };

        Assert.Equal(expected, account.BranchDisplayName);
    }
}
