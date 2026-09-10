using ItHub.Web.Models;
using ItHub.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Tests;

/// <summary>公開範囲の判定。情報が漏れないことを確かめる中心のテスト。</summary>
public class VisibilityPolicyTests
{
    private static readonly ViewerContext Anonymous = ViewerContext.Anonymous;
    private static readonly ViewerContext Member = new(true, false, "u1", "メンバー");
    private static readonly ViewerContext Admin = new(true, true, "u0", "管理者");

    [Fact]
    public void 未ログインの一覧には公開記事だけが出る()
    {
        using var t = new TestDb();
        t.AddArticle("公開", Visibility.Public);
        t.AddArticle("リンク限定", Visibility.Unlisted);
        t.AddArticle("登録者限定", Visibility.Members);
        t.AddArticle("非公開", Visibility.Private);

        var titles = t.Db.Articles.ListVisibleTo(Anonymous).Select(a => a.Title).ToList();

        Assert.Equal(["公開"], titles);
    }

    [Fact]
    public void ログイン中の一覧には公開と登録者限定が出る()
    {
        using var t = new TestDb();
        t.AddArticle("公開", Visibility.Public);
        t.AddArticle("リンク限定", Visibility.Unlisted);
        t.AddArticle("登録者限定", Visibility.Members);
        t.AddArticle("非公開", Visibility.Private);

        var titles = t.Db.Articles.ListVisibleTo(Member).Select(a => a.Title).OrderBy(x => x).ToList();

        Assert.Equal(["公開", "登録者限定"], titles);
    }

    [Fact]
    public void 管理者の一覧には下書きも非公開も出る()
    {
        using var t = new TestDb();
        t.AddArticle("公開", Visibility.Public);
        t.AddArticle("下書き", Visibility.Public, ContentStatus.Draft);
        t.AddArticle("非公開", Visibility.Private);

        Assert.Equal(3, t.Db.Articles.ListVisibleTo(Admin).Count());
    }

    [Fact]
    public void 下書きは公開範囲が公開でも一覧に出ない()
    {
        using var t = new TestDb();
        t.AddArticle("下書き", Visibility.Public, ContentStatus.Draft);

        Assert.Empty(t.Db.Articles.ListVisibleTo(Anonymous));
        Assert.Empty(t.Db.Articles.ListVisibleTo(Member));
    }

    [Theory]
    [InlineData(Visibility.Public, true, true, true)]
    [InlineData(Visibility.Members, false, true, true)]
    [InlineData(Visibility.Unlisted, false, false, true)]
    [InlineData(Visibility.Private, false, false, true)]
    public void 記事を直接開けるかは公開範囲で決まる(Visibility visibility,
        bool anonymousCanView, bool memberCanView, bool adminCanView)
    {
        var article = new Article
        {
            Visibility = visibility,
            Status = ContentStatus.Published,
            ShareToken = "TOKEN",
        };

        Assert.Equal(anonymousCanView, VisibilityPolicy.CanView(article, Anonymous));
        Assert.Equal(memberCanView, VisibilityPolicy.CanView(article, Member));
        Assert.Equal(adminCanView, VisibilityPolicy.CanView(article, Admin));
    }

    [Fact]
    public void リンク限定は正しい共有トークンがあれば開ける()
    {
        var article = new Article
        {
            Visibility = Visibility.Unlisted,
            Status = ContentStatus.Published,
            ShareToken = "SHARE-TOKEN-1",
        };

        Assert.True(VisibilityPolicy.CanView(article, Anonymous, "SHARE-TOKEN-1"));
        Assert.False(VisibilityPolicy.CanView(article, Anonymous, "SHARE-TOKEN-2"));
        Assert.False(VisibilityPolicy.CanView(article, Anonymous, ""));
        Assert.False(VisibilityPolicy.CanView(article, Anonymous, null));
    }

    [Fact]
    public void 非公開記事は共有トークンを添えても開けない()
    {
        var article = new Article
        {
            Visibility = Visibility.Private,
            Status = ContentStatus.Published,
            ShareToken = "SHARE-TOKEN-1",
        };

        Assert.False(VisibilityPolicy.CanView(article, Anonymous, "SHARE-TOKEN-1"));
        Assert.False(VisibilityPolicy.CanView(article, Member, "SHARE-TOKEN-1"));
    }

    [Fact]
    public void 下書きは共有トークンがあっても開けない()
    {
        var article = new Article
        {
            Visibility = Visibility.Unlisted,
            Status = ContentStatus.Draft,
            ShareToken = "SHARE-TOKEN-1",
        };

        Assert.False(VisibilityPolicy.CanView(article, Anonymous, "SHARE-TOKEN-1"));
        Assert.True(VisibilityPolicy.CanView(article, Admin, null));
    }

    [Fact]
    public void 実績の一覧も同じ規則で絞られる()
    {
        using var t = new TestDb();
        t.Db.WorkItems.AddRange(
            new WorkItem { Title = "公開実績", Visibility = Visibility.Public },
            new WorkItem { Title = "限定実績", Visibility = Visibility.Members },
            new WorkItem { Title = "非公開実績", Visibility = Visibility.Private });
        t.Db.SaveChanges();

        Assert.Single(t.Db.WorkItems.ListVisibleTo(Anonymous));
        Assert.Equal(2, t.Db.WorkItems.ListVisibleTo(Member).Count());
        Assert.Equal(3, t.Db.WorkItems.ListVisibleTo(Admin).Count());
    }

    [Fact]
    public void 公開に切り替えたチケットだけが実績一覧に出る()
    {
        using var t = new TestDb();
        t.Db.Tickets.AddRange(
            new Ticket { TicketNo = "A", Title = "公開", Body = "b", RequesterName = "n",
                RequesterEmail = "e@example.com", AccessKeyHash = "h", Visibility = Visibility.Public },
            new Ticket { TicketNo = "B", Title = "非公開", Body = "b", RequesterName = "n",
                RequesterEmail = "e@example.com", AccessKeyHash = "h", Visibility = Visibility.Private });
        t.Db.SaveChanges();

        Assert.Single(t.Db.Tickets.ListVisibleTo(Anonymous));
        Assert.Equal(2, t.Db.Tickets.ListVisibleTo(Admin).Count());
    }

    [Fact]
    public void 閲覧者の権限から見える最大範囲が決まる()
    {
        Assert.Equal(Visibility.Public, Anonymous.MaxVisibility);
        Assert.Equal(Visibility.Members, Member.MaxVisibility);
        Assert.Equal(Visibility.Private, Admin.MaxVisibility);
    }
}
