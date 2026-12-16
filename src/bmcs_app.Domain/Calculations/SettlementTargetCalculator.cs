using bmcs_app.Domain.Entities;
using bmcs_app.Domain.Enums;

namespace bmcs_app.Domain.Calculations;

/// <summary>
/// 売上明細行の消込対象額（入金を充当できる上限）を求める。
/// 原則は <c>sales.amount</c> そのもの（外税の消費税分は行レベルの消込に載せない）。
/// 伝票単位（都度）（<see cref="TaxUnit.SlipPerTransaction"/>）だけは、明細入金が伝票まるごとで
/// 税込合計を充当するため、伝票の最終行（行番号が最大の行）に <c>slip_tax_amount</c> を加える
/// （docs/design_document.md 16-1、判断理由は docs/decisions.md「入金・消込」節）。
/// </summary>
public static class SettlementTargetCalculator
{
    /// <param name="lines">
    /// 対象の売上明細行（論理削除済みを除く）。伝票単位（都度）の伝票は全行を含めること
    /// （一部だけ渡すと最終行の判定を誤る）。
    /// </param>
    public static Dictionary<(string SalesSlipNumber, short LineNumber), decimal> Compute(IEnumerable<Sales> lines)
    {
        var targets = new Dictionary<(string SalesSlipNumber, short LineNumber), decimal>();
        foreach (var slip in lines.GroupBy(s => s.SalesSlipNumber))
        {
            var lastLineNumber = slip.Max(s => s.LineNumber);
            foreach (var line in slip)
            {
                var target = line.Amount;
                if (line.TaxUnit == TaxUnit.SlipPerTransaction && line.LineNumber == lastLineNumber)
                {
                    target += line.SlipTaxAmount ?? 0m;
                }

                targets[(line.SalesSlipNumber, line.LineNumber)] = target;
            }
        }

        return targets;
    }
}
