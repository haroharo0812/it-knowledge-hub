using System.Net;
using ItHub.Web.Data;
using ItHub.Web.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ItHub.Tests;

/// <summary>ログイン後の閲覧範囲と、管理者による公開範囲の切り替え。</summary>
[Collection("web")]
public class AdminOperationTests(ItHubWebFactory factory)
{
    [Fact]
    public async Task メンバーはログインすると登録者限定の記事を読める()
    {
        var client = await NewMemberClientAsync();

        var html = await client.GetStringAsync("/knowledge/copilot-rollout-lessons");

        Assert.Contains("うまくいかなかった打ち手", html);   // 本文の見出し
    }

    [Fact]
    public async Task メンバーでも非公開記事は読めない()
    {
        var client = await NewMemberClientAsync();

        var response = await client.GetAsync("/knowledge/helpdesk-taxonomy-redesign");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task メンバーは管理画面に入れない()
    {
        var client = factory.NewClient();
        await LoginAsync(client, "member@localhost", "Member#2026");

        var response = await client.GetAsync("/Admin/Dashboard");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/denied", response.Headers.Location?.OriginalString ?? "");
    }

    [Fact]
    public async Task 管理者は依頼の公開範囲を切り替えられる()
    {
        var client = await factory.NewAdminClientAsync();
        var ticketId = await NewPrivateTicketIdAsync();

        var page = await client.GetStringAsync($"/Admin/Tickets/Details/{ticketId}");
        var response = await client.PostAsync("/Admin/Tickets/ChangeVisibility",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = ticketId.ToString(),
                ["to"] = nameof(Visibility.Public),
                ["publicSummary"] = "匿名化した公開用の要約です。",
                ["__RequestVerificationToken"] = ItHubWebFactory.ExtractAntiForgeryToken(page),
            }));

        response.EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ticket = await db.Tickets.AsNoTracking().FirstAsync(t => t.Id == ticketId);

        Assert.Equal(Visibility.Public, ticket.Visibility);
        Assert.Equal("匿名化した公開用の要約です。", ticket.PublicSummary);
    }

    [Fact]
    public async Task 公開用の要約なしでは公開に切り替わらない()
    {
        var client = await factory.NewAdminClientAsync();
        var ticketId = await NewPrivateTicketIdAsync();

        var page = await client.GetStringAsync($"/Admin/Tickets/Details/{ticketId}");
        await client.PostAsync("/Admin/Tickets/ChangeVisibility",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["id"] = ticketId.ToString(),
                ["to"] = nameof(Visibility.Public),
                ["publicSummary"] = "",
                ["__RequestVerificationToken"] = ItHubWebFactory.ExtractAntiForgeryToken(page),
            }));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ticket = await db.Tickets.AsNoTracking().FirstAsync(t => t.Id == ticketId);

        Assert.Equal(Visibility.Private, ticket.Visibility);
    }

    [Fact]
    public async Task 記事を保存すると公開範囲の変更が監査に残る()
    {
        var client = await factory.NewAdminClientAsync();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var article = await db.Articles.AsNoTracking().FirstAsync(a => a.Slug == "one-page-first");

        var page = await client.GetStringAsync($"/Admin/Articles/Edit/{article.Id}");
        var response = await client.PostAsync("/Admin/Articles/Save",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Id"] = article.Id.ToString(),
                ["Title"] = article.Title,
                ["Slug"] = article.Slug,
                ["Summary"] = article.Summary ?? "",
                ["Body"] = article.Body,
                ["Visibility"] = nameof(Visibility.Members),
                ["Status"] = nameof(ContentStatus.Published),
                ["__RequestVerificationToken"] = ItHubWebFactory.ExtractAntiForgeryToken(page),
            }));

        response.EnsureSuccessStatusCode();

        using var check = factory.Services.CreateScope();
        var db2 = check.ServiceProvider.GetRequiredService<AppDbContext>();
        var updated = await db2.Articles.AsNoTracking().FirstAsync(a => a.Id == article.Id);
        Assert.Equal(Visibility.Members, updated.Visibility);
        Assert.Contains(await db2.AuditLogs.AsNoTracking().ToListAsync(),
            a => a.Action == "article.visibility" && a.EntityId == article.Id.ToString());

        // 後続のテストに影響しないよう元に戻す
        var revert = await db2.Articles.FirstAsync(a => a.Id == article.Id);
        revert.Visibility = Visibility.Public;
        await db2.SaveChangesAsync();
    }

    private async Task<HttpClient> NewMemberClientAsync()
    {
        var client = factory.NewFollowingClient();
        await LoginAsync(client, "member@localhost", "Member#2026");
        return client;
    }

    private static async Task LoginAsync(HttpClient client, string email, string password)
    {
        var page = await client.GetStringAsync("/account/login");
        await client.PostAsync("/account/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email,
            ["Password"] = password,
            ["__RequestVerificationToken"] = ItHubWebFactory.ExtractAntiForgeryToken(page),
        }));
    }

    private async Task<int> NewPrivateTicketIdAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ticket = new Ticket
        {
            TicketNo = $"REQ-TEST-{Random.Shared.Next(1000, 9999)}",
            Title = "公開範囲の切り替え確認",
            Body = "本文",
            RequesterName = "依頼 太郎",
            RequesterEmail = "taro@example.com",
            AccessKeyHash = "dummy",
            Visibility = Visibility.Private,
        };
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();
        return ticket.Id;
    }
}
