using ItHub.Web.Areas.Admin.ViewModels;
using ItHub.Web.Data;
using ItHub.Web.Models;
using ItHub.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Areas.Admin.Controllers;

/// <summary>カテゴリとタグ。1 画面で一覧と編集をまかなう。</summary>
public class TaxonomyController(AppDbContext db) : AdminControllerBase
{
    public async Task<IActionResult> Index(int? editCategory, int? editTag, CancellationToken ct)
    {
        ViewData["Title"] = "カテゴリ / タグ";
        return View(await BuildAsync(editCategory, editTag, ct));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCategory(Category input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            Flash("カテゴリ名を入力してください。", "error");
            return RedirectToAction(nameof(Index));
        }

        var slug = string.IsNullOrWhiteSpace(input.Slug) ? Slugger.ToSlug(input.Name, 60) : input.Slug.Trim();
        if (await db.Categories.AnyAsync(c => c.Slug == slug && c.Id != input.Id, ct))
        {
            Flash($"スラッグ「{slug}」は既に使われています。", "error");
            return RedirectToAction(nameof(Index));
        }

        var entity = input.Id == 0
            ? db.Categories.Add(new Category()).Entity
            : await db.Categories.FirstOrDefaultAsync(c => c.Id == input.Id, ct);
        if (entity is null) return NotFound();

        entity.Name = input.Name.Trim();
        entity.Slug = slug;
        entity.Description = input.Description?.Trim();
        entity.ColorHex = string.IsNullOrWhiteSpace(input.ColorHex) ? "#5B8DEF" : input.ColorHex;
        entity.SortOrder = input.SortOrder;
        await db.SaveChangesAsync(ct);

        Flash($"カテゴリ「{entity.Name}」を保存しました。");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCategory(int id, CancellationToken ct)
    {
        var c = await db.Categories.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return NotFound();

        db.Categories.Remove(c);   // 記事側の CategoryId は SetNull で外れる
        await db.SaveChangesAsync(ct);
        Flash($"カテゴリ「{c.Name}」を削除しました。所属していた記事は未分類になります。", "warn");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTag(Tag input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            Flash("タグ名を入力してください。", "error");
            return RedirectToAction(nameof(Index));
        }

        var slug = string.IsNullOrWhiteSpace(input.Slug) ? Slugger.ToSlug(input.Name, 40) : input.Slug.Trim();
        if (await db.Tags.AnyAsync(t => t.Slug == slug && t.Id != input.Id, ct))
        {
            Flash($"スラッグ「{slug}」は既に使われています。", "error");
            return RedirectToAction(nameof(Index));
        }

        var entity = input.Id == 0
            ? db.Tags.Add(new Tag()).Entity
            : await db.Tags.FirstOrDefaultAsync(t => t.Id == input.Id, ct);
        if (entity is null) return NotFound();

        entity.Name = input.Name.Trim();
        entity.Slug = slug;
        await db.SaveChangesAsync(ct);

        Flash($"タグ「{entity.Name}」を保存しました。");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTag(int id, CancellationToken ct)
    {
        var t = await db.Tags.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return NotFound();

        db.Tags.Remove(t);
        await db.SaveChangesAsync(ct);
        Flash($"タグ「{t.Name}」を削除しました。");
        return RedirectToAction(nameof(Index));
    }

    private async Task<TaxonomyViewModel> BuildAsync(int? editCategory, int? editTag, CancellationToken ct)
    {
        var catUsage = await db.Articles.Where(a => a.CategoryId != null)
            .GroupBy(a => a.CategoryId!.Value)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var tagUsage = await db.ArticleTags
            .GroupBy(at => at.TagId)
            .Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);

        return new TaxonomyViewModel
        {
            Categories = await db.Categories.AsNoTracking().OrderBy(c => c.SortOrder).ToListAsync(ct),
            Tags = await db.Tags.AsNoTracking().OrderBy(t => t.Name).ToListAsync(ct),
            CategoryUsage = catUsage.ToDictionary(x => x.Key, x => x.Count),
            TagUsage = tagUsage.ToDictionary(x => x.Key, x => x.Count),
            EditingCategory = editCategory is null
                ? new Category()
                : await db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.Id == editCategory, ct) ?? new Category(),
            EditingTag = editTag is null
                ? new Tag()
                : await db.Tags.AsNoTracking().FirstOrDefaultAsync(t => t.Id == editTag, ct) ?? new Tag(),
        };
    }
}

/// <summary>トップページに並べる提供メニュー。</summary>
public class OfferingsController(AppDbContext db) : AdminControllerBase
{
    public async Task<IActionResult> Index(int? edit, CancellationToken ct)
    {
        ViewData["Title"] = "提供メニュー";
        ViewBag.Editing = edit is null
            ? new ServiceOffering { SortOrder = await NextSortAsync(ct) }
            : await db.ServiceOfferings.AsNoTracking().FirstOrDefaultAsync(o => o.Id == edit, ct)
              ?? new ServiceOffering();
        return View(await db.ServiceOfferings.AsNoTracking().OrderBy(o => o.SortOrder).ToListAsync(ct));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(ServiceOffering input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Title))
        {
            Flash("タイトルを入力してください。", "error");
            return RedirectToAction(nameof(Index));
        }

        var entity = input.Id == 0
            ? db.ServiceOfferings.Add(new ServiceOffering()).Entity
            : await db.ServiceOfferings.FirstOrDefaultAsync(o => o.Id == input.Id, ct);
        if (entity is null) return NotFound();

        entity.Title = input.Title.Trim();
        entity.Description = input.Description?.Trim() ?? string.Empty;
        entity.PriceNote = input.PriceNote?.Trim();
        entity.LeadTimeNote = input.LeadTimeNote?.Trim();
        entity.Icon = string.IsNullOrWhiteSpace(input.Icon) ? "◆" : input.Icon.Trim();
        entity.DefaultRequestType = input.DefaultRequestType;
        entity.SortOrder = input.SortOrder;
        entity.IsActive = input.IsActive;
        await db.SaveChangesAsync(ct);

        Flash($"「{entity.Title}」を保存しました。");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var o = await db.ServiceOfferings.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (o is null) return NotFound();
        db.ServiceOfferings.Remove(o);
        await db.SaveChangesAsync(ct);
        Flash($"「{o.Title}」を削除しました。");
        return RedirectToAction(nameof(Index));
    }

    private async Task<int> NextSortAsync(CancellationToken ct) =>
        await db.ServiceOfferings.AnyAsync(ct)
            ? await db.ServiceOfferings.MaxAsync(o => o.SortOrder, ct) + 1
            : 1;
}

/// <summary>実績。公開範囲を 1 件ずつ持つ。</summary>
public class WorksController(AppDbContext db, AuditService audit) : AdminControllerBase
{
    public async Task<IActionResult> Index(int? edit, CancellationToken ct)
    {
        ViewData["Title"] = "実績";
        ViewBag.Editing = edit is null
            ? new WorkItem { SortOrder = await NextSortAsync(ct) }
            : await db.WorkItems.AsNoTracking().FirstOrDefaultAsync(w => w.Id == edit, ct) ?? new WorkItem();
        return View(await db.WorkItems.AsNoTracking().OrderBy(w => w.SortOrder).ToListAsync(ct));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(WorkItem input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Title))
        {
            Flash("タイトルを入力してください。", "error");
            return RedirectToAction(nameof(Index));
        }

        var isNew = input.Id == 0;
        var entity = isNew
            ? db.WorkItems.Add(new WorkItem()).Entity
            : await db.WorkItems.FirstOrDefaultAsync(w => w.Id == input.Id, ct);
        if (entity is null) return NotFound();

        var before = entity.Visibility;
        entity.Title = input.Title.Trim();
        entity.ClientLabel = input.ClientLabel?.Trim();
        entity.Period = input.Period?.Trim();
        entity.Summary = input.Summary?.Trim() ?? string.Empty;
        entity.Technologies = input.Technologies?.Trim();
        entity.Visibility = input.Visibility;
        entity.SortOrder = input.SortOrder;
        await db.SaveChangesAsync(ct);

        if (!isNew && before != entity.Visibility)
            await audit.WriteAsync(ActorName, "work.visibility", nameof(WorkItem), entity.Id.ToString(),
                $"{before} -> {entity.Visibility}", ct);

        Flash($"「{entity.Title}」を保存しました(公開範囲: {DisplayNames.Of(entity.Visibility)})。");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var w = await db.WorkItems.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (w is null) return NotFound();
        db.WorkItems.Remove(w);
        await db.SaveChangesAsync(ct);
        Flash($"「{w.Title}」を削除しました。");
        return RedirectToAction(nameof(Index));
    }

    private async Task<int> NextSortAsync(CancellationToken ct) =>
        await db.WorkItems.AnyAsync(ct) ? await db.WorkItems.MaxAsync(w => w.SortOrder, ct) + 1 : 1;
}

/// <summary>プロフィールページのスキル一覧。</summary>
public class SkillsController(AppDbContext db) : AdminControllerBase
{
    public async Task<IActionResult> Index(int? edit, CancellationToken ct)
    {
        ViewData["Title"] = "スキル";
        ViewBag.Editing = edit is null
            ? new Skill { SortOrder = await NextSortAsync(ct) }
            : await db.Skills.AsNoTracking().FirstOrDefaultAsync(s => s.Id == edit, ct) ?? new Skill();
        return View(await db.Skills.AsNoTracking().OrderBy(s => s.SortOrder).ToListAsync(ct));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(Skill input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || string.IsNullOrWhiteSpace(input.Category))
        {
            Flash("分類とスキル名を入力してください。", "error");
            return RedirectToAction(nameof(Index));
        }

        var entity = input.Id == 0
            ? db.Skills.Add(new Skill()).Entity
            : await db.Skills.FirstOrDefaultAsync(s => s.Id == input.Id, ct);
        if (entity is null) return NotFound();

        entity.Category = input.Category.Trim();
        entity.Name = input.Name.Trim();
        entity.Level = Math.Clamp(input.Level, 1, 5);
        entity.Note = input.Note?.Trim();
        entity.SortOrder = input.SortOrder;
        await db.SaveChangesAsync(ct);

        Flash($"「{entity.Name}」を保存しました。");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var s = await db.Skills.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (s is null) return NotFound();
        db.Skills.Remove(s);
        await db.SaveChangesAsync(ct);
        Flash($"「{s.Name}」を削除しました。");
        return RedirectToAction(nameof(Index));
    }

    private async Task<int> NextSortAsync(CancellationToken ct) =>
        await db.Skills.AnyAsync(ct) ? await db.Skills.MaxAsync(s => s.SortOrder, ct) + 1 : 1;
}
