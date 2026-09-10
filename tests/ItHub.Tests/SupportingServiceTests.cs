using ItHub.Web.Services;

namespace ItHub.Tests;

public class TokenGeneratorTests
{
    [Fact]
    public void 照会キーは4文字ずつ区切られる()
    {
        var key = TokenGenerator.NewAccessKey();

        Assert.Equal(19, key.Length);
        Assert.Equal(4, key.Split('-').Length);
        Assert.All(key.Split('-'), part => Assert.Equal(4, part.Length));
    }

    [Fact]
    public void 照会キーに紛らわしい文字は使わない()
    {
        // 0/O/1/I/L は電話や紙で取り違えるため除外している
        for (var i = 0; i < 50; i++)
            Assert.DoesNotContain(TokenGenerator.NewAccessKey(), c => "01OIL".Contains(c));
    }

    [Fact]
    public void 共有トークンは毎回異なる()
    {
        var tokens = Enumerable.Range(0, 100).Select(_ => TokenGenerator.NewShareToken()).ToList();

        Assert.Equal(tokens.Count, tokens.Distinct().Count());
        Assert.All(tokens, t => Assert.Equal(32, t.Length));
    }

    [Theory]
    [InlineData("abcd-efgh", "ABCDEFGH")]
    [InlineData("  ABCD EFGH  ", "ABCDEFGH")]
    [InlineData("a-b-c-d", "ABCD")]
    public void 入力の揺れは正規化で吸収する(string input, string expected)
    {
        Assert.Equal(expected, TokenGenerator.Normalize(input));
    }

    [Fact]
    public void ハッシュは同じ入力に対して安定する()
    {
        var hash = TokenGenerator.Hash("ABCD-EFGH-JKMN-PQRS");

        Assert.Equal(hash, TokenGenerator.Hash("abcdefghjkmnpqrs"));
        Assert.NotEqual(hash, TokenGenerator.Hash("ABCD-EFGH-JKMN-PQRT"));
    }

    [Fact]
    public void 照合は正しいキーのときだけ通る()
    {
        var key = TokenGenerator.NewAccessKey();
        var hash = TokenGenerator.Hash(key);

        Assert.True(TokenGenerator.Verify(key, hash));
        Assert.False(TokenGenerator.Verify("", hash));
        Assert.False(TokenGenerator.Verify(key, ""));
        Assert.False(TokenGenerator.Verify(TokenGenerator.NewAccessKey(), hash));
    }
}

public class SluggerTests
{
    [Theory]
    [InlineData("Hello World", "hello-world")]
    [InlineData("ASP.NET Core 10", "asp-net-core-10")]
    [InlineData("  Multiple   Spaces  ", "multiple-spaces")]
    [InlineData("Already-A-Slug", "already-a-slug")]
    public void 英数字はそのままスラッグになる(string input, string expected)
    {
        Assert.Equal(expected, Slugger.ToSlug(input));
    }

    [Fact]
    public void 日本語だけの見出しでも空にならない()
    {
        var slug = Slugger.ToSlug("公開範囲の設計");

        Assert.False(string.IsNullOrWhiteSpace(slug));
        Assert.Matches("^[a-z0-9-]+$", slug);
    }

    [Fact]
    public void 英数字混じりの日本語は英数字部分が残る()
    {
        Assert.Equal("sql-server", Slugger.ToSlug("SQL Server の設定"));
    }

    [Fact]
    public void 長すぎるスラッグは切り詰められる()
    {
        var slug = Slugger.ToSlug(new string('a', 200));

        Assert.Equal(80, slug.Length);
    }

    [Fact]
    public void 空文字でも識別子が返る()
    {
        Assert.False(string.IsNullOrWhiteSpace(Slugger.ToSlug(null)));
        Assert.False(string.IsNullOrWhiteSpace(Slugger.ToSlug("   ")));
    }
}

public class MarkdownServiceTests
{
    private readonly MarkdownService _markdown = new();

    [Fact]
    public void 外部からの入力では生HTMLを通さない()
    {
        var html = _markdown.ToHtml("<script>alert(1)</script> 本文", trusted: false).Value ?? "";

        Assert.DoesNotContain("<script>", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public void 管理者の記事では表などの拡張が使える()
    {
        var html = _markdown.ToHtml("| A | B |\n| --- | --- |\n| 1 | 2 |", trusted: true).Value ?? "";

        Assert.Contains("<table", html);
    }

    [Fact]
    public void 外部リンクは新しいタブで開く()
    {
        var html = _markdown.ToHtml("[例](https://example.com)", trusted: true).Value ?? "";

        Assert.Contains("target=\"_blank\"", html);
        Assert.Contains("rel=\"noopener noreferrer\"", html);
    }

    [Fact]
    public void 目次の項目は本文の見出しidと一致する()
    {
        var (html, toc) = _markdown.ToHtmlWithToc("""
            # 大見出し

            ## 最初の節

            本文。

            ### 小見出し

            本文。
            """);

        Assert.Equal(2, toc.Count);
        Assert.Equal("最初の節", toc[0].Text);
        Assert.Equal(2, toc[0].Level);
        Assert.Equal(3, toc[1].Level);
        Assert.All(toc, item => Assert.Contains($"id=\"{item.Id}\"", html.Value));
    }

    [Fact]
    public void コードブロック内の見出しは目次に含めない()
    {
        var (_, toc) = _markdown.ToHtmlWithToc("""
            ## 本物の見出し

            ```
            ## コードの中の見出し
            ```
            """);

        Assert.Single(toc);
        Assert.Equal("本物の見出し", toc[0].Text);
    }

    [Fact]
    public void 抜粋は記号を落として長さで切る()
    {
        var excerpt = MarkdownService.Excerpt("## 見出し\n\n**強調**した本文です。", 10);

        Assert.DoesNotContain("#", excerpt);
        Assert.DoesNotContain("**", excerpt);
        Assert.EndsWith("…", excerpt);
    }

    [Fact]
    public void 空の本文では空文字を返す()
    {
        Assert.Equal(string.Empty, MarkdownService.Excerpt(null));
        Assert.Equal(string.Empty, _markdown.ToHtml("").Value);
    }
}

public class FormatTests
{
    [Fact]
    public void UTCの日時はローカル時刻で表示される()
    {
        var utc = new DateTime(2026, 9, 10, 0, 0, 0, DateTimeKind.Utc);
        var expected = utc.ToLocalTime().ToString("yyyy/MM/dd HH:mm");

        Assert.Equal(expected, Fmt.DateTime(utc));
    }

    [Fact]
    public void 未設定の日時はダッシュで表示される()
    {
        Assert.Equal("—", Fmt.Date((DateTime?)null));
        Assert.Equal("—", Fmt.DateTime((DateTime?)null));
    }

    [Theory]
    [InlineData(0, "たった今")]
    [InlineData(30, "30分前")]
    [InlineData(60 * 3, "3時間前")]
    [InlineData(60 * 24 * 2, "2日前")]
    [InlineData(60 * 24 * 60, "2か月前")]
    [InlineData(60 * 24 * 400, "1年前")]
    public void 相対表記は経過時間に応じて単位が変わる(int minutesAgo, string expected)
    {
        Assert.Equal(expected, Fmt.Relative(DateTime.UtcNow.AddMinutes(-minutesAgo)));
    }

    [Theory]
    [InlineData(512, "512 B")]
    [InlineData(2048, "2 KB")]
    [InlineData(5 * 1024 * 1024, "5 MB")]
    public void ファイルサイズは読みやすい単位になる(long bytes, string expected)
    {
        Assert.Equal(expected, Fmt.Bytes(bytes));
    }
}

public class AttachmentStoreTests
{
    [Theory]
    [InlineData("shiryo.pdf", 1024, true)]
    [InlineData("screenshot.PNG", 1024, true)]
    [InlineData("script.exe", 1024, false)]
    [InlineData("macro.docm", 1024, false)]
    [InlineData("empty.pdf", 0, false)]
    public void 添付できる拡張子とサイズを制限する(string fileName, long size, bool expected)
    {
        Assert.Equal(expected, AttachmentStore.IsAllowed(fileName, size));
    }

    [Fact]
    public void 上限を超えるサイズは受け付けない()
    {
        Assert.False(AttachmentStore.IsAllowed("big.zip", AttachmentStore.MaxBytes + 1));
        Assert.True(AttachmentStore.IsAllowed("ok.zip", AttachmentStore.MaxBytes));
    }
}
