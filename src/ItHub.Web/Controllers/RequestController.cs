using ItHub.Web.Data;
using ItHub.Web.Models;
using ItHub.Web.Services;
using ItHub.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Controllers;

/// <summary>お仕事依頼チケットの発行。未ログインでも使える。</summary>
public class RequestController(
    AppDbContext db,
    TicketService tickets,
    AttachmentStore attachments,
    SiteSettingsService settings,
    ILogger<RequestController> logger) : PublicControllerBase
{
    public async Task<IActionResult> Index(RequestType? type, CancellationToken ct)
    {
        var vm = new RequestFormViewModel { RequestType = type ?? RequestType.Consulting };
        await FillAsync(vm, ct);
        ViewData["Title"] = "お仕事のご依頼";
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("ticket-submit")]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<IActionResult> Index(RequestFormViewModel vm, CancellationToken ct)
    {
        // 画面には出していない入力欄。埋まっていれば自動投稿とみなして静かに受け流す。
        if (!string.IsNullOrWhiteSpace(vm.Website))
        {
            logger.LogWarning("自動投稿とみなして破棄しました ({Ip})", HttpContext.Connection.RemoteIpAddress);
            return RedirectToAction(nameof(Complete));
        }

        if (vm.Attachment is { Length: > 0 }
            && !AttachmentStore.IsAllowed(vm.Attachment.FileName, vm.Attachment.Length))
        {
            ModelState.AddModelError(nameof(vm.Attachment),
                $"添付できるのは {string.Join(" / ", AttachmentStore.AllowedExtensions)} で、"
                + $"{AttachmentStore.MaxBytes / 1024 / 1024}MB 以内のファイルです。");
        }

        if (!ModelState.IsValid)
        {
            await FillAsync(vm, ct);
            ViewData["Title"] = "お仕事のご依頼";
            return View(vm);
        }

        var ticket = new Ticket
        {
            Title = vm.Title.Trim(),
            Body = vm.Body.Trim(),
            RequestType = vm.RequestType,
            RequesterName = vm.RequesterName.Trim(),
            RequesterEmail = vm.RequesterEmail.Trim(),
            RequesterCompany = vm.RequesterCompany?.Trim(),
            RequesterPhone = vm.RequesterPhone?.Trim(),
            BudgetNote = vm.BudgetNote?.Trim(),
            DesiredDate = vm.DesiredDate,
            OwnerUserId = Viewer.UserId,
        };

        var issued = await tickets.IssueAsync(ticket, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        if (vm.Attachment is { Length: > 0 })
        {
            await using var stream = vm.Attachment.OpenReadStream();
            var stored = await attachments.SaveAsync(stream, vm.Attachment.FileName, ct);
            db.TicketAttachments.Add(new TicketAttachment
            {
                TicketId = issued.Ticket.Id,
                FileName = Path.GetFileName(vm.Attachment.FileName),
                StoredName = stored,
                ContentType = vm.Attachment.ContentType,
                Size = vm.Attachment.Length,
            });
            await db.SaveChangesAsync(ct);
        }

        // 再送信で二重発行しないよう、完了画面へはリダイレクトで渡す
        TempData["TicketNo"] = issued.Ticket.TicketNo;
        TempData["AccessKey"] = issued.AccessKey;
        TempData["RequesterEmail"] = issued.Ticket.RequesterEmail;
        return RedirectToAction(nameof(Complete));
    }

    public async Task<IActionResult> Complete(CancellationToken ct)
    {
        if (TempData["TicketNo"] is not string ticketNo)
            return RedirectToAction(nameof(Index));

        ViewData["Title"] = "ご依頼を受け付けました";
        ViewData["NoIndex"] = true;
        return View(new RequestCompleteViewModel
        {
            TicketNo = ticketNo,
            AccessKey = TempData["AccessKey"] as string ?? string.Empty,
            RequesterEmail = TempData["RequesterEmail"] as string ?? string.Empty,
            ResponseNote = await settings.GetAsync(SiteSettingsService.ResponseNote, "", ct),
        });
    }

    private async Task FillAsync(RequestFormViewModel vm, CancellationToken ct)
    {
        vm.Offerings = await db.ServiceOfferings.AsNoTracking()
            .Where(o => o.IsActive).OrderBy(o => o.SortOrder).ToListAsync(ct);
        vm.ResponseNote = await settings.GetAsync(SiteSettingsService.ResponseNote, "", ct);
    }
}
