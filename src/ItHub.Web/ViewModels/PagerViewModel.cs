namespace ItHub.Web.ViewModels;

/// <summary>ページ送りの表示に必要な情報。現在の絞り込み条件をリンクへ引き継ぐ。</summary>
public class PagerViewModel
{
    public int Page { get; init; } = 1;
    public int TotalPages { get; init; } = 1;
    public int TotalCount { get; init; }
    public string Action { get; init; } = "Index";
    public string? Controller { get; init; }
    public string? Area { get; init; }
    /// <summary>page 以外のクエリ文字列(検索語やカテゴリなど)。</summary>
    public Dictionary<string, string?> RouteValues { get; init; } = [];

    public Dictionary<string, string?> ValuesFor(int page)
    {
        var v = new Dictionary<string, string?>(RouteValues) { ["page"] = page.ToString() };
        if (!string.IsNullOrEmpty(Area)) v["area"] = Area;
        return v;
    }

    /// <summary>表示するページ番号(前後2件と両端)。</summary>
    public IEnumerable<int> Window()
    {
        var from = Math.Max(1, Page - 2);
        var to = Math.Min(TotalPages, Page + 2);
        if (from > 1) yield return 1;
        for (var i = from; i <= to; i++) yield return i;
        if (to < TotalPages) yield return TotalPages;
    }
}
