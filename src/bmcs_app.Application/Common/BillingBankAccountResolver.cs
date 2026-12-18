using bmcs_app.Domain.Entities;
using bmcs_app.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace bmcs_app.Application.Common;

/// <summary>帳票（納品書・請求書・明細請求書）に印字する振込先口座の解決。</summary>
internal static class BillingBankAccountResolver
{
    /// <summary>
    /// 得意先マスタに紐づいた振込先口座を、スロット順（口座1→口座2）で解決する
    /// （論理削除済みの口座・得意先が見つからない場合は空リスト）。
    /// </summary>
    public static async Task<IReadOnlyList<BankAccount>> ResolveBillingBankAccountsAsync(
        this BmcsDbContext dbContext, Customer? customer, CancellationToken cancellationToken)
    {
        var codes = new[] { customer?.BankAccountCode1, customer?.BankAccountCode2 }
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code!)
            .ToList();
        if (codes.Count == 0)
        {
            return [];
        }

        var accounts = await dbContext.BankAccounts
            .AsNoTracking()
            .Where(b => codes.Contains(b.BankAccountCode) && !b.IsDeleted)
            .ToDictionaryAsync(b => b.BankAccountCode, cancellationToken);

        return codes
            .Where(accounts.ContainsKey)
            .Select(code => accounts[code])
            .ToList();
    }
}
