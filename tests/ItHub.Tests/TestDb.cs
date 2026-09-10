using ItHub.Web.Data;
using ItHub.Web.Models;
using ItHub.Web.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ItHub.Tests;

/// <summary>
/// 単体テスト用のインメモリ DB。SQLite をメモリモードで使い、実際に SQL を通す。
/// 接続を保持している間だけ DB が存在するため、Dispose でまとめて破棄する。
/// </summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;

    public AppDbContext Db { get; }

    public TestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .EnableSensitiveDataLogging()
            .Options;

        Db = new AppDbContext(options);
        Db.Database.EnsureCreated();
    }

    public TicketService NewTicketService() =>
        new(Db, new AuditService(Db), NullLogger<TicketService>.Instance);

    /// <summary>テスト用の記事を 1 件作る。</summary>
    public Article AddArticle(string title, Visibility visibility, ContentStatus status = ContentStatus.Published,
        string? shareToken = null)
    {
        var article = new Article
        {
            Title = title,
            Slug = Slugger.ToSlug(title) + "-" + Guid.NewGuid().ToString("N")[..6],
            Body = "本文。",
            Visibility = visibility,
            Status = status,
            ShareToken = shareToken ?? TokenGenerator.NewShareToken(),
            PublishedAt = status == ContentStatus.Published ? DateTime.UtcNow : null,
        };
        Db.Articles.Add(article);
        Db.SaveChanges();
        return article;
    }

    public Ticket NewTicket(string title = "テスト依頼") => new()
    {
        Title = title,
        Body = "内容の説明です。",
        RequesterName = "依頼 太郎",
        RequesterEmail = "taro@example.com",
    };

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}
