using ItHub.Web.Data;
using ItHub.Web.Models;
using ItHub.Web.Services;
using ItHub.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Controllers;

/// <summary>情報共有(ナレッジ)の公開側。</summary>
public class KnowledgeController(AppDbContext db, MarkdownService markdown) : PublicControllerBase
{
    private const int PageSize = 9;

    public async Task<IActionResult> Index(string? q, string? category, string? tag,
        string sort = "new", int page = 1, CancellationToken ct = default)
    {
        page = Math.Max(1, page);

        var query = db.Articles.AsNoTracking()
            .Include(a => a.Category)
            .Include(a => a.ArticleTags).ThenInclude(at => at.Tag)
            .ListVisibleTo(Viewer);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(a => a.Title.Contains(term)
                                     || (a.Summary != null && a.Summary.Contains(term))
                                     || a.Body.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(a => a.Category != null && a.Category.Slug == category);

        if (!string.IsNullOrWhiteSpace(tag))
            query = query.Where(a => a.ArticleTags.Any(at => at.Tag.Slug == tag));

        query = sort switch
        {
            "popular" => query.OrderByDescending(a => a.ViewCount).ThenByDescending(a => a.PublishedAt),
            "old" => query.OrderBy(a => a.PublishedAt),
            _ => query.OrderByDescending(a => a.IsPinned).ThenByDescending(a => a.PublishedAt),
        };

        var total = await query.CountAsync(ct);
        var items = await query.Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(ct);

        var vm = new KnowledgeListViewModel
        {
            Result = new PagedResult<Article>
            {
                Items = items, Page = page, PageSize = PageSize, TotalCount = total,
            },
            Categories = await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder).ToListAsync(ct),
            Tags = await db.Tags.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct),
            Query = q, CategorySlug = category, TagSlug = tag, Sort = sort,
        };

        ViewData["Title"] = "ナレッジ";
        return View(vm);
    }

    /// <summary>記事本文。公開範囲に合わない場合は 404 相当にして、存在自体を伏せる。</summary>
    public async Task<IActionResult> Details(string slug, CancellationToken ct)
    {
        var article = await LoadAsync(a => a.Slug == slug, ct);
        if (article is null) return NotFound();

        if (!VisibilityPolicy.CanView(article, Viewer))
        {
            // 登録者限定なら、ログインすれば読める旨を案内する
            if (article.Visibility == Visibility.Members && !Viewer.IsMember
                && article.Status == ContentStatus.Published)
            {
                ViewData["Title"] = article.Title;
                return View("MembersOnly", article);
            }
            return NotFound();
        }

        return await RenderAsync(article, viaShareLink: false, ct);
    }

    /// <summary>リンク限定記事の共有URL。/s/{token} で開く。</summary>
    [Route("s/{token}")]
    public async Task<IActionResult> Shared(string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token)) return NotFound();

        var article = await LoadAsync(a => a.ShareToken == token, ct);
        if (article is null) return NotFound();
        if (!VisibilityPolicy.CanView(article, Viewer, token)) return NotFound();

        return await RenderAsync(article, viaShareLink: true, ct);
    }

    private Task<Article?> LoadAsync(
        System.Linq.Expressions.Expression<Func<Article, bool>> predicate, CancellationToken ct) =>
        db.Articles
            .Include(a => a.Category)
            .Include(a => a.Author)
            .Include(a => a.ArticleTags).ThenInclude(at => at.Tag)
            .FirstOrDefaultAsync(predicate, ct);

    private async Task<IActionResult> RenderAsync(Article article, bool viaShareLink, CancellationToken ct)
    {
        var (html, toc) = markdown.ToHtmlWithToc(article.Body);

        var related = await db.Articles.AsNoTracking()
            .Include(a => a.Category)
            .ListVisibleTo(Viewer)
            .Where(a => a.Id != article.Id && a.CategoryId == article.CategoryId)
            .OrderByDescending(a => a.PublishedAt)
            .Take(3).ToListAsync(ct);

        // 閲覧数は記事本体の更新日時を動かさないよう、直接 UPDATE で加算する
        await db.Articles.Where(a => a.Id == article.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.ViewCount, a => a.ViewCount + 1), ct);

        ViewData["Title"] = article.Title;
        ViewData["Description"] = article.Summary ?? MarkdownService.Excerpt(article.Body);
        if (article.Visibility != Visibility.Public) ViewData["NoIndex"] = true;

        return View("Details", new ArticleDetailViewModel
        {
            Article = article,
            BodyHtml = html,
            Toc = toc,
            Related = related,
            ViaShareLink = viaShareLink,
        });
    }
}
