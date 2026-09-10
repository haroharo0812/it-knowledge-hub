using System.Net;
using System.Text.RegularExpressions;
using ItHub.Web.Data;
using ItHub.Web.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ItHub.Tests;

/// <summary>依頼フォームから発行・照会までを HTTP で通す。</summary>
[Collection("web")]
public class TicketFlowTests(ItHubWebFactory factory)
{
    [Fact]
    public async Task 依頼フォームから発行すると受付番号と照会キーが表示される()
    {
        var client = factory.NewFollowingClient();
        var (ticketNo, accessKey, _) = await IssueAsync(client, "統合テストからの依頼");

        Assert.Matches(@"^REQ-\d{6}-\d{4}$", ticketNo);
        Assert.Matches(@"^[A-Z0-9]{4}(-[A-Z0-9]{4}){3}$", accessKey);
    }

    [Fact]
    public async Task 発行された依頼は非公開で保存される()
    {
        var client = factory.NewFollowingClient();
        var (ticketNo, _, _) = await IssueAsync(client, "非公開の確認用依頼");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ticket = await db.Tickets.AsNoTracking().FirstAsync(t => t.TicketNo == ticketNo);

        Assert.Equal(Visibility.Private, ticket.Visibility);
        Assert.Equal(TicketStatus.New, ticket.Status);
        Assert.Null(ticket.PublicSummary);
    }

    [Fact]
    public async Task 正しい受付番号と照会キーで進捗を照会できる()
    {
        var client = factory.NewFollowingClient();
        var (ticketNo, accessKey, title) = await IssueAsync(client, "照会できるかの確認");

        var html = await LookupAsync(client, ticketNo, accessKey);

        Assert.Contains(ticketNo, html);
        Assert.Contains(title, html);
    }

    [Fact]
    public async Task 照会キーが違うと内容を出さない()
    {
        var client = factory.NewFollowingClient();
        var (ticketNo, _, title) = await IssueAsync(client, "誤ったキーの確認");

        var html = await LookupAsync(client, ticketNo, "ZZZZ-ZZZZ-ZZZZ-ZZZZ");

        Assert.Contains("一致しませんでした", html);
        Assert.DoesNotContain(title, html);
    }

    [Fact]
    public async Task 社内メモは依頼者の照会画面に出ない()
    {
        var client = factory.NewFollowingClient();
        var (ticketNo, accessKey, _) = await IssueAsync(client, "社内メモの確認");

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var ticket = await db.Tickets.FirstAsync(t => t.TicketNo == ticketNo);
            db.TicketComments.AddRange(
                new TicketComment { TicketId = ticket.Id, AuthorName = "管理者", IsStaff = true,
                    IsInternal = false, Body = "依頼者にも見える返信です。" },
                new TicketComment { TicketId = ticket.Id, AuthorName = "管理者", IsStaff = true,
                    IsInternal = true, Body = "依頼者には見えない社内メモです。" });
            await db.SaveChangesAsync();
        }

        var html = await LookupAsync(client, ticketNo, accessKey);

        Assert.Contains("依頼者にも見える返信です。", html);
        Assert.DoesNotContain("依頼者には見えない社内メモです。", html);
    }

    [Fact]
    public async Task 必須項目が空なら発行されない()
    {
        var client = factory.NewFollowingClient();
        var page = await client.GetStringAsync("/request");

        var response = await client.PostAsync("/request", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Title"] = "",
            ["Body"] = "短い",
            ["RequesterName"] = "",
            ["RequesterEmail"] = "not-an-email",
            ["AgreePrivacy"] = "false",
            ["RequestType"] = nameof(RequestType.Consulting),
            ["__RequestVerificationToken"] = ItHubWebFactory.ExtractAntiForgeryToken(page),
        }));

        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);   // 完了画面へは進まない
        Assert.Contains("件名を入力してください。", html);
        Assert.Contains("メールアドレスの形式が正しくありません。", html);
    }

    [Fact]
    public async Task 同意にチェックがないと発行されない()
    {
        var client = factory.NewFollowingClient();
        var page = await client.GetStringAsync("/request");

        var response = await client.PostAsync("/request", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Title"] = "同意なしの依頼",
            ["Body"] = "十分な長さの本文を入力しています。",
            ["RequesterName"] = "依頼 太郎",
            ["RequesterEmail"] = "taro@example.com",
            ["AgreePrivacy"] = "false",
            ["RequestType"] = nameof(RequestType.Consulting),
            ["__RequestVerificationToken"] = ItHubWebFactory.ExtractAntiForgeryToken(page),
        }));

        Assert.Contains("個人情報の取り扱いへの同意が必要です。", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CSRFトークンがない送信は拒否される()
    {
        var client = factory.NewClient();

        var response = await client.PostAsync("/request", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Title"] = "トークンなし",
            ["Body"] = "十分な長さの本文を入力しています。",
            ["RequesterName"] = "依頼 太郎",
            ["RequesterEmail"] = "taro@example.com",
            ["AgreePrivacy"] = "true",
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task 自動投稿よけの入力欄が埋まっていると保存しない()
    {
        var client = factory.NewFollowingClient();
        var page = await client.GetStringAsync("/request");

        int before;
        using (var scope = factory.Services.CreateScope())
            before = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Tickets.CountAsync();

        await client.PostAsync("/request", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Title"] = "自動投稿のふり",
            ["Body"] = "十分な長さの本文を入力しています。",
            ["RequesterName"] = "bot",
            ["RequesterEmail"] = "bot@example.com",
            ["AgreePrivacy"] = "true",
            ["RequestType"] = nameof(RequestType.Consulting),
            ["Website"] = "http://spam.example.com",
            ["__RequestVerificationToken"] = ItHubWebFactory.ExtractAntiForgeryToken(page),
        }));

        using var check = factory.Services.CreateScope();
        var after = await check.ServiceProvider.GetRequiredService<AppDbContext>().Tickets.CountAsync();
        Assert.Equal(before, after);
    }

    /// <summary>依頼フォームを実際に送信し、受付番号・照会キー・件名を取り出す。</summary>
    private static async Task<(string TicketNo, string AccessKey, string Title)> IssueAsync(
        HttpClient client, string title)
    {
        var page = await client.GetStringAsync("/request");

        var response = await client.PostAsync("/request", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Title"] = title,
            ["Body"] = "統合テストから送信した本文です。十分な長さがあります。",
            ["RequestType"] = nameof(RequestType.Development),
            ["RequesterName"] = "依頼 太郎",
            ["RequesterEmail"] = "taro@example.com",
            ["RequesterCompany"] = "テスト株式会社",
            ["AgreePrivacy"] = "true",
            ["__RequestVerificationToken"] = ItHubWebFactory.ExtractAntiForgeryToken(page),
        }));

        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();

        var ticketNo = Regex.Match(html, @"REQ-\d{6}-\d{4}").Value;
        var accessKey = Regex.Match(html, @"[A-Z0-9]{4}(?:-[A-Z0-9]{4}){3}").Value;
        Assert.False(string.IsNullOrEmpty(ticketNo), "受付番号が完了画面に出ていません。");
        Assert.False(string.IsNullOrEmpty(accessKey), "照会キーが完了画面に出ていません。");
        return (ticketNo, accessKey, title);
    }

    private static async Task<string> LookupAsync(HttpClient client, string ticketNo, string accessKey)
    {
        var page = await client.GetStringAsync("/track");

        var response = await client.PostAsync("/track", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["TicketNo"] = ticketNo,
            ["AccessKey"] = accessKey,
            ["__RequestVerificationToken"] = ItHubWebFactory.ExtractAntiForgeryToken(page),
        }));

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }
}
