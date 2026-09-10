using ItHub.Web.Areas.Admin.ViewModels;
using ItHub.Web.Data;
using ItHub.Web.Models;
using ItHub.Web.Services;
using ItHub.Web.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Areas.Admin.Controllers;

/// <summary>ナレッジ記事の管理。公開範囲と公開状態はここで切り替える。</summary>
public class ArticlesController(
    AppDbContext db,
    AuditService audit,
    UserManager<AppUser> userManager) : AdminControllerBase
{
    private const int PageSize = 20;

    public async Task<IActionResult> Index(string? q, Visibility? visibility, ContentStatus? status,
        int? categoryId, int page = 1, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        var query = db.Articles.AsNoTracking().Include(a => a.Category).AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(a => a.Title.Contains(term) || a.Slug.Contains(term));
        }
        if (visibility is not null) query = query.Where(a => a.Visibility == visibility);
        if (status is not null) query = query.Where(a => a.Status == status);
        if (categoryId is not null) query = query.Where(a => a.CategoryId == categoryId);

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(a => a.UpdatedAt)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(ct);

        ViewData["Title"] = "ナレッジ記事";
        return View(new ArticleListViewModel
        {
            Result = new PagedResult<Article> { Items = items, Page = page, PageSize = PageSize, TotalCount = total },
            Categories = await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder).ToListAsync(ct),
            Query = q, Visibility = visibility, Status = status, CategoryId = categoryId,
        });
    }

    public async Task<IActionResult> Create(CancellationToken ct)
    {
        ViewData["Title"] = "記事の新規作成";
        return View("Edit", await FillAsync(new ArticleEditViewModel(), ct));
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var a = await db.Articles.Include(x => x.ArticleTags)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a is null) return NotFound();

        var vm = new ArticleEditViewModel
        {
            Id = a.Id, Title = a.Title, Slug = a.Slug, Summary = a.Summary, Body = a.Body,
            CategoryId = a.CategoryId, Visibility = a.Visibility, Status = a.Status,
            IsPinned = a.IsPinned, ShareToken = a.ShareToken, ViewCount = a.ViewCount,
            PublishedAt = a.PublishedAt,
            TagIds = [.. a.ArticleTags.Select(t => t.TagId)],
        };

        ViewData["Title"] = "記事の編集";
        return View(await FillAsync(vm, ct));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(ArticleEditViewModel vm, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            ViewData["Title"] = vm.IsNew ? "記事の新規作成" : "記事の編集";
            return View("Edit", await FillAsync(vm, ct));
        }

        var slug = string.IsNullOrWhiteSpace(vm.Slug) ? Slugger.ToSlug(vm.Title) : vm.Slug.Trim();
        if (await db.Articles.AnyAsync(a => a.Slug == slug && a.Id != vm.Id, ct))
        {
            ModelState.AddModelError(nameof(vm.Slug), "同じスラッグの記事が既に存在します。別の値にしてください。");
            ViewData["Title"] = vm.IsNew ? "記事の新規作成" : "記事の編集";
            return View("Edit", await FillAsync(vm, ct));
        }

        Article article;
        Visibility? previousVisibility = null;

        if (vm.IsNew)
        {
            article = new Article
            {
                ShareToken = TokenGenerator.NewShareToken(),
                AuthorId = userManager.GetUserId(User),
                CreatedAt = DateTime.UtcNow,
            };
            db.Articles.Add(article);
        }
        else
        {
            article = await db.Articles.Include(a => a.ArticleTags)
                .FirstOrDefaultAsync(a => a.Id == vm.Id, ct)
                ?? throw new InvalidOperationException("編集対象の記事が見つかりません。");
            previousVisibility = article.Visibility;
        }

        article.Title = vm.Title.Trim();
        article.Slug = slug;
        article.Summary = string.IsNullOrWhiteSpace(vm.Summary) ? null : vm.Summary.Trim();
        article.Body = vm.Body;
        article.CategoryId = vm.CategoryId;
        article.Visibility = vm.Visibility;
        article.Status = vm.Status;
        article.IsPinned = vm.IsPinned;

        // 初めて公開するときだけ公開日時を打つ(再編集で日付が動かないようにする)
        if (vm.Status == ContentStatus.Published) article.PublishedAt ??= DateTime.UtcNow;

        // タグの差し替え
        article.ArticleTags.Clear();
        foreach (var tagId in vm.TagIds.Distinct())
            article.ArticleTags.Add(new ArticleTag { TagId = tagId });

        await db.SaveChangesAsync(ct);

        if (previousVisibility is not null && previousVisibility != vm.Visibility)
            await audit.WriteAsync(ActorName, "article.visibility", nameof(Article), article.Id.ToString(),
                $"{previousVisibility} -> {vm.Visibility}", ct);
        else if (vm.IsNew)
            await audit.WriteAsync(ActorName, "article.create", nameof(Article), article.Id.ToString(),
                $"{vm.Visibility} / {vm.Status}", ct);

        Flash($"「{article.Title}」を保存しました(公開範囲: {DisplayNames.Of(article.Visibility)})。");
        return RedirectToAction(nameof(Edit), new { id = article.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegenerateToken(int id, CancellationToken ct)
    {
        var a = await db.Articles.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a is null) return NotFound();

        a.ShareToken = TokenGenerator.NewShareToken();
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(ActorName, "article.retoken", nameof(Article), id.ToString(), null, ct);

        Flash("共有URLを再発行しました。以前のURLは開けなくなります。", "warn");
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var a = await db.Articles.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a is null) return NotFound();

        db.Articles.Remove(a);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(ActorName, "article.delete", nameof(Article), id.ToString(), a.Title, ct);

        Flash($"「{a.Title}」を削除しました。");
        return RedirectToAction(nameof(Index));
    }

    private async Task<ArticleEditViewModel> FillAsync(ArticleEditViewModel vm, CancellationToken ct)
    {
        vm.Categories = await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder).ToListAsync(ct);
        vm.Tags = await db.Tags.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct);
        return vm;
    }
}
