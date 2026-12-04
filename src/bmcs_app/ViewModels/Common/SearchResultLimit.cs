namespace bmcs_app.ViewModels.Common;

/// <summary>
/// 検索モーダルの表示件数の上限。件数が多いときも打鍵ごとの絞り込みを軽く保つため、
/// 先頭から上限件数までだけを表示し、超えたら絞り込みを案内する。
/// </summary>
public static class SearchResultLimit
{
    public const int MaxResults = 1000;

    /// <summary>
    /// 先頭から<see cref="MaxResults"/>件までを取り出す。上限+1件目までしか走査しない。
    /// <paramref name="notice"/>は上限を超えたときの案内（超えていなければ空）。
    /// </summary>
    public static List<T> Take<T>(IEnumerable<T> source, out string notice)
    {
        var hits = source.Take(MaxResults + 1).ToList();
        if (hits.Count <= MaxResults)
        {
            notice = string.Empty;
            return hits;
        }

        hits.RemoveAt(MaxResults);
        notice = $"該当が{MaxResults:N0}件を超えたため、先頭{MaxResults:N0}件を表示しています。絞り込んでください。";
        return hits;
    }
}
