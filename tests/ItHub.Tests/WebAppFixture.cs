using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using ItHub.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ItHub.Tests;

/// <summary>
/// アプリ全体を起動して HTTP 経由で確かめるための土台。
/// 本番と同じ SQL Server(専用 LocalDB インスタンス)を使い、DB 名だけテスト用に分ける。
/// </summary>
public class ItHubWebFactory : WebApplicationFactory<Program>
{
    public const string TestConnectionString =
        "Server=(localdb)\\ItHub;Database=ItHubDb_Test;Trusted_Connection=True;TrustServerCertificate=True";

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = TestConnectionString,
            ["Storage:AttachmentPath"] = Path.Combine(Path.GetTempPath(), "ithub-test-attachments"),
            // 連投制限はテストの妨げになるため上限を上げておく(仕組み自体は本番と同じ)
            ["RateLimits:TicketSubmitPerWindow"] = "1000",
            ["RateLimits:TrackLookupPerWindow"] = "1000",
        }));
        builder.UseEnvironment("Development");
        return base.CreateHost(builder);
    }

    /// <summary>テスト用 DB を作り直してから起動する。</summary>
    public async Task ResetDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureDeletedAsync();
        // 削除後の再投入はホストの起動時処理と同じ経路を通す
        await DbSeeder.InitializeAsync(scope.ServiceProvider, scope.ServiceProvider
            .GetRequiredService<IConfiguration>());
    }

    public HttpClient NewClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        HandleCookies = true,
    });

    public HttpClient NewFollowingClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = true,
        HandleCookies = true,
    });

    /// <summary>管理者としてログイン済みのクライアントを返す。</summary>
    public async Task<HttpClient> NewAdminClientAsync()
    {
        var client = NewFollowingClient();
        var page = await client.GetStringAsync("/account/login");

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = "admin@localhost",
            ["Password"] = "Admin#2026",
            ["__RequestVerificationToken"] = ExtractAntiForgeryToken(page),
        });
        var response = await client.PostAsync("/account/login", form);
        response.EnsureSuccessStatusCode();
        return client;
    }

    public static string ExtractAntiForgeryToken(string html)
    {
        var m = Regex.Match(html,
            """<input name="__RequestVerificationToken" type="hidden" value="([^"]+)" """.TrimEnd());
        if (!m.Success)
            m = Regex.Match(html, """name="__RequestVerificationToken"[^>]*value="([^"]+)""");
        return m.Success ? m.Groups[1].Value : throw new InvalidOperationException("CSRF トークンが見つかりません。");
    }
}

[CollectionDefinition("web")]
public class WebCollection : ICollectionFixture<ItHubWebFactory>;
