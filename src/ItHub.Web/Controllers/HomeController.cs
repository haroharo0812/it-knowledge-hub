using ItHub.Web.Data;
using ItHub.Web.Models;
using ItHub.Web.Services;
using ItHub.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Controllers;

/// <summary>公開ページ共通の土台。閲覧者の権限をここで一度だけ組み立てる。</summary>
public abstract class PublicControllerBase : Controller
{
    protected ViewerContext Viewer => _viewer ??= ViewerContext.From(User);
    private ViewerContext? _viewer;

    protected void Flash(string message, string kind = "success")
    {
        TempData["Flash"] = message;
        TempData["FlashKind"] = kind;
    }
}

public class HomeController(AppDbContext db, SiteSettingsService settings) : PublicControllerBase
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var vm = new HomeViewModel
        {
            HeroTitle = await settings.GetAsync(SiteSettingsService.HeroTitle,
                "IT の調べた・作った・つまずいたを、共有して仕事にする。", ct),
            HeroLead = await settings.GetAsync(SiteSettingsService.HeroLead, "", ct),
            ResponseNote = await settings.GetAsync(SiteSettingsService.ResponseNote, "", ct),

            Offerings = await db.ServiceOfferings.AsNoTracking()
                .Where(o => o.IsActive).OrderBy(o => o.SortOrder).ToListAsync(ct),

            LatestArticles = await db.Articles.AsNoTracking()
                .Include(a => a.Category)
                .ListVisibleTo(Viewer)
                .OrderByDescending(a => a.IsPinned).ThenByDescending(a => a.PublishedAt)
                .Take(6).ToListAsync(ct),

            Works = await db.WorkItems.AsNoTracking()
                .ListVisibleTo(Viewer).OrderBy(w => w.SortOrder).Take(4).ToListAsync(ct),

            PublicTickets = await db.Tickets.AsNoTracking()
                .Where(t => t.Visibility == Visibility.Public)
                .OrderByDescending(t => t.CreatedAt).Take(3).ToListAsync(ct),

            // 誰でも読める記事の件数。閲覧者ごとに数字が変わらないよう Public 固定で数える。
            PublishedArticleCount = await db.Articles.CountAsync(
                a => a.Status == ContentStatus.Published && a.Visibility == Visibility.Public, ct),
            HandledTicketCount = await db.Tickets.CountAsync(ct),
            CategoryCount = await db.Categories.CountAsync(ct),
        };

        return View(vm);
    }

    public async Task<IActionResult> About(CancellationToken ct)
    {
        var skills = await db.Skills.AsNoTracking().OrderBy(s => s.SortOrder).ToListAsync(ct);
        var vm = new AboutViewModel
        {
            OwnerName = await settings.GetAsync(SiteSettingsService.OwnerName, "サイト運営者", ct),
            OwnerRole = await settings.GetAsync(SiteSettingsService.OwnerRole, "", ct),
            OwnerBio = await settings.GetAsync(SiteSettingsService.OwnerBio, "", ct),
            ContactEmail = await settings.GetAsync(SiteSettingsService.ContactEmail, "", ct),
            ResponseNote = await settings.GetAsync(SiteSettingsService.ResponseNote, "", ct),
            SkillGroups = [.. skills.GroupBy(s => s.Category)],
            Offerings = await db.ServiceOfferings.AsNoTracking()
                .Where(o => o.IsActive).OrderBy(o => o.SortOrder).ToListAsync(ct),
        };
        ViewData["Title"] = "プロフィール";
        return View(vm);
    }

    public async Task<IActionResult> Works(CancellationToken ct)
    {
        var visible = await db.WorkItems.AsNoTracking()
            .ListVisibleTo(Viewer).OrderBy(w => w.SortOrder).ToListAsync(ct);

        var vm = new WorksViewModel
        {
            Works = visible,
            PublicTickets = await db.Tickets.AsNoTracking()
                .ListVisibleTo(Viewer)
                .OrderByDescending(t => t.CreatedAt).ToListAsync(ct),
            HiddenForGuestCount = Viewer.IsMember
                ? 0
                : await db.WorkItems.CountAsync(w => w.Visibility == Visibility.Members, ct),
        };
        ViewData["Title"] = "実績";
        return View(vm);
    }

    /// <summary>プライバシーの取り扱い(依頼フォームから参照する)。</summary>
    public IActionResult Privacy()
    {
        ViewData["Title"] = "個人情報の取り扱い";
        return View();
    }

    [Route("home/status/{code:int}")]
    public IActionResult Status(int code)
    {
        ViewData["Title"] = code == 404 ? "ページが見つかりません" : $"エラー ({code})";
        ViewData["NoIndex"] = true;
        return View(code);
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Error()
    {
        ViewData["Title"] = "エラー";
        ViewData["NoIndex"] = true;
        return View();
    }
}
