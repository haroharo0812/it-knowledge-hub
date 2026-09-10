using System.Net;
using System.Text.RegularExpressions;
using Markdig;
using Microsoft.AspNetCore.Html;

namespace ItHub.Web.Services;

/// <summary>目次の 1 項目。</summary>
public sealed record TocItem(int Level, string Text, string Id);

/// <summary>Markdown を HTML にする。信頼できる書き手かどうかでパイプラインを分ける。</summary>
public partial class MarkdownService
{
    // 管理者が書く記事。表や脚注などの拡張と、見出しへの id 自動付与を有効にする。
    private readonly MarkdownPipeline _trusted = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .UseAutoLinks()
        .Build();

    // 依頼者など外部からの入力。生 HTML を禁止して埋め込みスクリプトを通さない。
    private readonly MarkdownPipeline _untrusted = new MarkdownPipelineBuilder()
        .UseAutoLinks()
        .DisableHtml()
        .Build();

    public HtmlString ToHtml(string? markdown, bool trusted = false) =>
        string.IsNullOrWhiteSpace(markdown) ? HtmlString.Empty : new HtmlString(Render(markdown, trusted));

    /// <summary>本文の HTML と、そこから抜き出した目次を同時に返す。</summary>
    public (HtmlString Html, List<TocItem> Toc) ToHtmlWithToc(string? markdown, bool trusted = true)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return (HtmlString.Empty, []);
        var html = Render(markdown, trusted);
        return (new HtmlString(html), ExtractToc(html));
    }

    private string Render(string markdown, bool trusted)
    {
        var html = Markdown.ToHtml(markdown, trusted ? _trusted : _untrusted);
        // 外部リンクは新しいタブで開く(サイト全体の方針)
        return ExternalLink().Replace(html,
            m => $"<a href=\"{m.Groups[1].Value}\" target=\"_blank\" rel=\"noopener noreferrer\"");
    }

    /// <summary>
    /// 描画済み HTML から見出しを拾う。Markdig が振った id をそのまま使うので、
    /// 目次のリンク先と本文のアンカーが必ず一致する。
    /// </summary>
    public static List<TocItem> ExtractToc(string html)
    {
        var items = new List<TocItem>();
        foreach (Match m in HeadingTag().Matches(html))
        {
            var level = int.Parse(m.Groups["level"].Value);
            var id = m.Groups["id"].Value;
            var text = WebUtility.HtmlDecode(Tags().Replace(m.Groups["text"].Value, string.Empty)).Trim();
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(text)) continue;
            items.Add(new TocItem(level, text, id));
        }
        return items;
    }

    /// <summary>本文から抜粋を作る(要約が未入力のときの代替)。</summary>
    public static string Excerpt(string? markdown, int length = 140)
    {
        if (string.IsNullOrWhiteSpace(markdown)) return string.Empty;
        var text = Markdown.ToPlainText(markdown).Replace('\n', ' ').Replace('\r', ' ');
        text = MultiSpace().Replace(text, " ").Trim();
        return text.Length <= length ? text : string.Concat(text.AsSpan(0, length), "…");
    }

    [GeneratedRegex("<a href=\"(https?://[^\"]+)\"")]
    private static partial Regex ExternalLink();
    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex MultiSpace();
    [GeneratedRegex("<h(?<level>[23])[^>]*\\sid=\"(?<id>[^\"]*)\"[^>]*>(?<text>.*?)</h[23]>", RegexOptions.Singleline)]
    private static partial Regex HeadingTag();
    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tags();
}
