namespace bmcs_app.Domain.Enums;

/// <summary>請求書のフォーマット区分（customer.invoice_format）。印字だけの違いで、請求データは常に残高を持つ。</summary>
public enum InvoiceFormat : byte
{
    /// <summary>前回請求額・ご入金額を含む残高を印字する（従来の請求書）。</summary>
    A = 1,

    /// <summary>残高を印字せず、今回の売上・消費税だけを印字する。</summary>
    B = 2,
}
