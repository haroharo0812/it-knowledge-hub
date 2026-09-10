using ItHub.Web.Areas.Admin.ViewModels;
using ItHub.Web.Data;
using ItHub.Web.Models;
using ItHub.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Areas.Admin.Controllers;

/// <summary>サイト表示文言の編集。</summary>
public class SettingsController(AppDbContext db, AuditService audit)
    : AdminControllerBase
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "サイト設定";
        return View(new SettingsViewModel
        {
            Settings = await db.SiteSettings.AsNoTracking().OrderBy(s => s.Key).ToListAsync(ct),
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(Dictionary<string, string> values, CancellationToken ct)
    {
        var changed = 0;
        foreach (var (key, value) in values)
        {
            var row = await db.SiteSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
            if (row is null || row.Value == (value ?? string.Empty)) continue;
            row.Value = value ?? string.Empty;
            changed++;
        }

        if (changed > 0)
        {
            await db.SaveChangesAsync(ct);
            await audit.WriteAsync(ActorName, "settings.update", nameof(SiteSetting), null,
                $"{changed} 件を更新", ct);
        }

        // SiteSettingsService はスコープ単位のキャッシュなので、次のリクエストでは新しい値が読まれる
        Flash(changed > 0 ? $"{changed} 件の設定を更新しました。" : "変更はありませんでした。");
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>登録メンバーの一覧と権限。</summary>
public class MembersController(
    AppDbContext db,
    UserManager<AppUser> userManager,
    AuditService audit) : AdminControllerBase
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var users = await db.Users.OrderByDescending(u => u.CreatedAt).ToListAsync(ct);
        var ticketCounts = await db.Tickets.Where(t => t.OwnerUserId != null)
            .GroupBy(t => t.OwnerUserId!)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var rows = new List<MemberRow>();
        foreach (var u in users)
            rows.Add(new MemberRow(u, await userManager.GetRolesAsync(u),
                ticketCounts.TryGetValue(u.Id, out var c) ? c : 0));

        ViewData["Title"] = "メンバー";
        return View(new MemberListViewModel { Members = rows });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(string id, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return NotFound();

        if (user.Id == userManager.GetUserId(User))
        {
            Flash("自分自身を無効化することはできません。", "error");
            return RedirectToAction(nameof(Index));
        }

        user.IsActive = !user.IsActive;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(ActorName, "member.active", nameof(AppUser), user.Id,
            user.IsActive ? "有効化" : "無効化", ct);

        Flash($"{user.DisplayName} を{(user.IsActive ? "有効化" : "無効化")}しました。");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetRole(string id, string role, bool grant, CancellationToken ct)
    {
        if (!Roles.All.Contains(role)) return BadRequest();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return NotFound();

        if (role == Roles.Admin && !grant && user.Id == userManager.GetUserId(User))
        {
            Flash("自分自身から管理者権限を外すことはできません。", "error");
            return RedirectToAction(nameof(Index));
        }

        if (grant) await userManager.AddToRoleAsync(user, role);
        else await userManager.RemoveFromRoleAsync(user, role);

        await audit.WriteAsync(ActorName, "member.role", nameof(AppUser), user.Id,
            $"{role} を{(grant ? "付与" : "剥奪")}", ct);

        Flash($"{user.DisplayName} の権限を更新しました。");
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>公開範囲の変更などの操作履歴。</summary>
public class AuditController(AppDbContext db) : AdminControllerBase
{
    public async Task<IActionResult> Index(string? action, int take = 200, CancellationToken ct = default)
    {
        var query = db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(a => a.Action.StartsWith(action));

        ViewBag.Action = action;
        ViewBag.Actions = await db.AuditLogs.Select(a => a.Action).Distinct().OrderBy(a => a).ToListAsync(ct);

        ViewData["Title"] = "操作履歴";
        return View(await query.OrderByDescending(a => a.CreatedAt)
            .Take(Math.Clamp(take, 20, 1000)).ToListAsync(ct));
    }
}
