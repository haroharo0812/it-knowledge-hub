using ItHub.Web.Areas.Admin.ViewModels;
using ItHub.Web.Data;
using ItHub.Web.Models;
using ItHub.Web.Services;
using ItHub.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Areas.Admin.Controllers;

/// <summary>依頼チケットの管理。個人情報を扱うため、すべて Admin ロール限定。</summary>
public class TicketsController(AppDbContext db, TicketService tickets, AttachmentStore store)
    : AdminControllerBase
{
    private const int PageSize = 20;

    public async Task<IActionResult> Index(TicketStatus? status, RequestType? type, Visibility? visibility,
        string? q, bool openOnly = false, int page = 1, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        var openStatuses = new[] { TicketStatus.New, TicketStatus.Triage, TicketStatus.InProgress, TicketStatus.Waiting };

        var query = db.Tickets.AsNoTracking().Include(t => t.Assignee).AsQueryable();

        if (status is not null) query = query.Where(t => t.Status == status);
        if (type is not null) query = query.Where(t => t.RequestType == type);
        if (visibility is not null) query = query.Where(t => t.Visibility == visibility);
        if (openOnly) query = query.Where(t => openStatuses.Contains(t.Status));
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(t => t.TicketNo.Contains(term)
                                     || t.Title.Contains(term)
                                     || t.RequesterName.Contains(term)
                                     || t.RequesterEmail.Contains(term)
                                     || (t.RequesterCompany != null && t.RequesterCompany.Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(t => t.Status == TicketStatus.New)
            .ThenByDescending(t => t.CreatedAt)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync(ct);

        ViewData["Title"] = "依頼チケット";
        return View(new TicketListViewModel
        {
            Result = new PagedResult<Ticket> { Items = items, Page = page, PageSize = PageSize, TotalCount = total },
            Status = status, Type = type, Visibility = visibility, Query = q, OpenOnly = openOnly,
            TotalOpen = await db.Tickets.CountAsync(t => openStatuses.Contains(t.Status), ct),
        });
    }

    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var ticket = await LoadAsync(id, ct);
        if (ticket is null) return NotFound();

        ViewData["Title"] = ticket.TicketNo;
        return View(await BuildAsync(ticket, TempData["IssuedAccessKey"] as string, ct));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(int id, TicketStatus to, string? note, CancellationToken ct)
    {
        var ticket = await LoadAsync(id, ct);
        if (ticket is null) return NotFound();

        if (await tickets.ChangeStatusAsync(ticket, to, ActorName, note, ct))
            Flash($"状態を「{DisplayNames.Of(to)}」に変更しました。");
        else
            Flash($"「{DisplayNames.Of(ticket.Status)}」から「{DisplayNames.Of(to)}」へは変更できません。", "error");

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeVisibility(int id, Visibility to, string? publicSummary,
        CancellationToken ct)
    {
        var ticket = await LoadAsync(id, ct);
        if (ticket is null) return NotFound();

        var (ok, error) = await tickets.ChangeVisibilityAsync(ticket, to, publicSummary, ActorName, ct);
        Flash(ok ? $"公開範囲を「{DisplayNames.Of(to)}」に変更しました。" : error!, ok ? "success" : "error");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Comment(int id, string body, bool isInternal, CancellationToken ct)
    {
        var ticket = await LoadAsync(id, ct);
        if (ticket is null) return NotFound();

        if (string.IsNullOrWhiteSpace(body))
        {
            Flash("本文が空のため送信しませんでした。", "error");
            return RedirectToAction(nameof(Details), new { id });
        }

        db.TicketComments.Add(new TicketComment
        {
            TicketId = ticket.Id,
            AuthorName = ActorName,
            IsStaff = true,
            IsInternal = isInternal,
            Body = body.Trim(),
        });
        db.TicketEvents.Add(new TicketEvent
        {
            TicketId = ticket.Id,
            EventType = "comment",
            Description = isInternal ? "社内メモを追加しました。" : "担当者から返信しました。",
            ActorName = ActorName,
            IsVisibleToRequester = !isInternal,
        });
        await db.SaveChangesAsync(ct);

        Flash(isInternal ? "社内メモを保存しました(依頼者には表示されません)。" : "返信を投稿しました。");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(int id, string? assigneeId, TicketPriority priority,
        CancellationToken ct)
    {
        var ticket = await LoadAsync(id, ct);
        if (ticket is null) return NotFound();

        ticket.AssigneeId = string.IsNullOrEmpty(assigneeId) ? null : assigneeId;
        ticket.Priority = priority;
        await db.SaveChangesAsync(ct);

        Flash("担当者と優先度を更新しました。");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReissueKey(int id, CancellationToken ct)
    {
        var ticket = await LoadAsync(id, ct);
        if (ticket is null) return NotFound();

        var key = await tickets.ReissueAccessKeyAsync(ticket, ActorName, ct);
        TempData["IssuedAccessKey"] = key;
        Flash("照会キーを再発行しました。以前のキーは使えません。依頼者へお伝えください。", "warn");
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Download(int id, CancellationToken ct)
    {
        var file = await db.TicketAttachments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
        if (file is null || !store.Exists(file.StoredName)) return NotFound();
        return PhysicalFile(store.PathOf(file.StoredName), file.ContentType, file.FileName);
    }

    private Task<Ticket?> LoadAsync(int id, CancellationToken ct) =>
        db.Tickets
            .Include(t => t.Comments)
            .Include(t => t.Events)
            .Include(t => t.Attachments)
            .Include(t => t.Assignee)
            .FirstOrDefaultAsync(t => t.Id == id, ct);

    private async Task<TicketDetailViewModel> BuildAsync(Ticket ticket, string? issuedKey, CancellationToken ct)
    {
        var adminIds = await db.UserRoles
            .Where(ur => db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Admin))
            .Select(ur => ur.UserId).ToListAsync(ct);

        return new TicketDetailViewModel
        {
            Ticket = ticket,
            Assignees = await db.Users.Where(u => adminIds.Contains(u.Id))
                .OrderBy(u => u.DisplayName).ToListAsync(ct),
            NextStatuses = TicketService.AllowedTransitions.TryGetValue(ticket.Status, out var next) ? next : [],
            IssuedAccessKey = issuedKey,
        };
    }
}
