namespace bmcs_app.Domain.Enums;

/// <summary>得意先の消費税計算単位（customer.tax_unit）。</summary>
/// <remarks>
/// 請求単位・伝票単位は締め得意先、内税明細単位・伝票単位（都度）は都度得意先（closing_day=0）。
/// 分岐は値を直接比べず、意味ごとの判定（<see cref="TaxUnitExtensions"/>）を使う。
/// EF Core のクエリ内では拡張メソッドが翻訳できないため、値を列挙して比べる。
/// </remarks>
public enum TaxUnit : byte
{
    /// <summary>請求単位（外税・締め得意先）。</summary>
    Invoice = 1,

    /// <summary>伝票単位（外税・締め得意先）。</summary>
    Slip = 2,

    /// <summary>内税明細単位（内税・都度得意先）。</summary>
    Line = 3,

    /// <summary>伝票単位（都度）（外税・都度得意先）。明細請求書を使わず、納品書を適格請求書とする。</summary>
    SlipPerTransaction = 4,
}

/// <summary><see cref="TaxUnit"/> の意味ごとの判定。</summary>
public static class TaxUnitExtensions
{
    /// <summary>都度得意先（締めを行わない。closing_day=0）か。</summary>
    public static bool IsPerTransaction(this TaxUnit taxUnit) => taxUnit is TaxUnit.Line or TaxUnit.SlipPerTransaction;

    /// <summary>締め得意先（請求締めの対象）か。</summary>
    public static bool IsClosing(this TaxUnit taxUnit) => taxUnit is TaxUnit.Invoice or TaxUnit.Slip;

    /// <summary>内税（単価・金額が税込）か。</summary>
    public static bool IsTaxInclusive(this TaxUnit taxUnit) => taxUnit is TaxUnit.Line;

    /// <summary>伝票ごとに税額を確定する（<c>slip_tax_amount</c> を持つ）か。</summary>
    public static bool HasSlipTax(this TaxUnit taxUnit) => taxUnit is TaxUnit.Slip or TaxUnit.SlipPerTransaction;
}
