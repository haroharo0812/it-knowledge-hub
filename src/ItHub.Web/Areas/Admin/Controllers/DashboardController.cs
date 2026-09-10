using ItHub.Web.Areas.Admin.ViewModels;
using ItHub.Web.Data;
using ItHub.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Areas.Admin.Controllers;

public class DashboardController(AppDbContext db) : AdminControllerBase
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var monthStart = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var openStatuses = new[] { TicketStatus.New, TicketStatus.Triage, TicketStatus.InProgress, TicketStatus.Waiting };

        // GroupBy の結果は匿名型で受けてからメモリ上で詰め替える(record 直接生成は SQL に変換できない)
        var statusRaw = await db.Tickets
            .GroupBy(t => t.Status)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var visRaw = await db.Articles
            .GroupBy(a => a.Visibility)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var vm = new DashboardViewModel
        {
            OpenTickets = await db.Tickets.CountAsync(t => openStatuses.Contains(t.Status), ct),
            NewTickets = await db.Tickets.CountAsync(t => t.Status == TicketStatus.New, ct),
            TicketsThisMonth = await db.Tickets.CountAsync(t => t.CreatedAt >= monthStart, ct),
            ArticleCount = await db.Articles.CountAsync(ct),
            DraftCount = await db.Articles.CountAsync(a => a.Status == ContentStatus.Draft, ct),
            MemberCount = await db.Users.CountAsync(ct),

            StatusBreakdown = [.. statusRaw.OrderBy(x => x.Key).Select(x => (x.Key, x.Count))],
            ArticleVisibility = [.. visRaw.OrderBy(x => x.Key).Select(x => (x.Key, x.Count))],

            RecentTickets = await db.Tickets.AsNoTracking()
                .OrderByDescending(t => t.CreatedAt).Take(6).ToListAsync(ct),
            RecentArticles = await db.Articles.AsNoTracking()
                .Include(a => a.Category)
                .OrderByDescending(a => a.UpdatedAt).Take(6).ToListAsync(ct),
            RecentAudit = await db.AuditLogs.AsNoTracking()
                .OrderByDescending(a => a.CreatedAt).Take(8).ToListAsync(ct),
        };

        ViewData["Title"] = "ダッシュボード";
        return View(vm);
    }
}
