using System.Net;
using ItHub.Web.Data;
using ItHub.Web.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ItHub.Tests;

/// <summary>
/// HTTP 経由での公開範囲の確認。判定ロジックだけでなく、実際の画面に出るかどうかを見る。
/// </summary>
[Collection("web")]
public class AccessControlTests(ItHubWebFactory factory)
{
    private const string PublicSlug = "visibility-four-levels";
    private const string MembersSlug = "copilot-rollout-lessons";
    private const string UnlistedSlug = "iaas-publish-checklist";
    private const string PrivateSlug = "helpdesk-taxonomy-redesign";

    [Fact]
    public async Task 公開ページは未ログインでも開ける()
    {
        var client = factory.NewClient();

        foreach (var url in new[] { "/", "/knowledge", "/home/works", "/home/about", "/request", "/track" })
        {
            var response = await client.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} が {response.StatusCode} を返しました");
        }
    }

    [Fact]
    public async Task 公開記事は未ログインで読める()
    {
        var client = factory.NewClient();

        var response = await client.GetAsync($"/knowledge/{PublicSlug}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("公開範囲を 4 段階で持つ設計にした理由", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task 非公開記事は未ログインでは見つからない()
    {
        var client = factory.NewClient();

        var response = await client.GetAsync($"/knowledge/{PrivateSlug}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task 登録者限定記事は未ログインだと本文が出ずに案内が出る()
    {
        var client = factory.NewClient();

        var html = await client.GetStringAsync($"/knowledge/{MembersSlug}");

        Assert.Contains("登録者限定", html);
        Assert.Contains("メンバー登録", html);
        Assert.DoesNotContain("うまくいかなかった打ち手", html);   // 本文の一部
    }

    [Fact]
    public async Task 一覧に登録者限定と非公開の記事は載らない()
    {
        var client = factory.NewClient();

        var html = await client.GetStringAsync("/knowledge");

        Assert.Contains("公開範囲を 4 段階で持つ設計にした理由", html);
        Assert.DoesNotContain("Copilot 展開でつまずいた点", html);
        Assert.DoesNotContain("ヘルプデスク問い合わせの分類", html);
        Assert.DoesNotContain("IaaS 公開前のチェックリスト", html);   // リンク限定は一覧に出さない
    }

    [Fact]
    public async Task リンク限定記事はスラッグ経由では開けない()
    {
        var client = factory.NewClient();

        var response = await client.GetAsync($"/knowledge/{UnlistedSlug}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task リンク限定記事は共有URLなら開ける()
    {
        var token = await ShareTokenOfAsync(UnlistedSlug);
        var client = factory.NewClient();

        var response = await client.GetAsync($"/s/{token}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("IaaS 公開前のチェックリスト", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task 共有トークンが違えば開けない()
    {
        var client = factory.NewClient();

        var response = await client.GetAsync("/s/WRONGTOKENWRONGTOKENWRONGTOKEN12");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task 非公開記事の共有トークンでは開けない()
    {
        var token = await ShareTokenOfAsync(PrivateSlug);
        var client = factory.NewClient();

        var response = await client.GetAsync($"/s/{token}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task 管理画面は未ログインだとログイン画面へ送られる()
    {
        var client = factory.NewClient();

        foreach (var url in new[] { "/Admin/Dashboard", "/Admin/Tickets", "/Admin/Articles", "/Admin/Members" })
        {
            var response = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/account/login", response.Headers.Location?.OriginalString ?? "");
        }
    }

    [Fact]
    public async Task 管理者はログイン後に管理画面へ入れる()
    {
        var client = await factory.NewAdminClientAsync();

        var html = await client.GetStringAsync("/Admin/Dashboard");

        Assert.Contains("ダッシュボード", html);
        Assert.Contains("管理コンソール", html);
    }

    [Fact]
    public async Task 管理者の記事一覧には非公開も下書きも並ぶ()
    {
        var client = await factory.NewAdminClientAsync();

        var html = await client.GetStringAsync("/Admin/Articles");

        Assert.Contains("ヘルプデスク問い合わせの分類を作り直した", html);
        Assert.Contains("下書き", html);
    }

    [Fact]
    public async Task 未ログインでは依頼者の個人情報が公開ページに出ない()
    {
        var client = factory.NewClient();

        var html = await client.GetStringAsync("/home/works");

        // 公開している依頼の記録は要約のみ。依頼者名やメールは出さない。
        Assert.DoesNotContain("tanaka@example.com", html);
        Assert.DoesNotContain("田中 一郎", html);
        Assert.Contains("公開の同意をいただいた要約のみ", html);
    }

    [Fact]
    public async Task 存在しないURLは404ページを返す()
    {
        var client = factory.NewClient();

        var response = await client.GetAsync("/knowledge/no-such-article");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<string> ShareTokenOfAsync(string slug)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var article = await db.Articles.AsNoTracking().FirstAsync(a => a.Slug == slug);
        return article.ShareToken;
    }
}
