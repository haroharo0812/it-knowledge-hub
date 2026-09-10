using ItHub.Web.Data;
using ItHub.Web.Models;
using ItHub.Web.Services;
using ItHub.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ItHub.Web.Controllers;

/// <summary>
/// 依頼者向けの進捗照会。受付番号と照会キーの両方が合ったときだけ内容を見せる。
/// ログイン不要で使えるため、毎回キーを検証してから描画する。
/// </summary>
public class TrackController(AppDbContext db, TicketService tickets) : PublicControllerBase
{
    public IActionResult Index(string? no)
    {
        ViewData["Title"] = "依頼状況の照会";
        ViewData["NoIndex"] = true;
        return View(new TrackLookupViewModel { TicketNo = no ?? string.Empty });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("track-lookup")]
    public async Task<IActionResult> Index(TrackLookupViewModel vm, CancellationToken ct)
    {
        ViewData["Title"] = "依頼状況の照会";
        ViewData["NoIndex"] = true;

        if (!ModelState.IsValid) return View(vm);

        var ticket = await tickets.FindForRequesterAsync(vm.TicketNo, vm.AccessKey, ct);
        if (ticket is null)
        {
            // どちらが違うかは伝えない(受付番号の総当たりを避けるため)
            ModelState.AddModelError(string.Empty, "受付番号または照会キーが一致しませんでした。入力内容をご確認ください。");
            return View(vm);
        }

        return View("Detail", Build(ticket, vm.AccessKey));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("track-lookup")]
    public async Task<IActionResult> Comment(string ticketNo, string accessKey, string? newComment,
        CancellationToken ct)
    {
        ViewData["Title"] = "依頼状況の照会";
        ViewData["NoIndex"] = true;

        var ticket = await tickets.FindForRequesterAsync(ticketNo, accessKey, ct);
        if (ticket is null)
        {
            ModelState.AddModelError(string.Empty, "受付番号または照会キーが一致しませんでした。");
            return View("Index", new TrackLookupViewModel { TicketNo = ticketNo });
        }

        if (string.IsNullOrWhiteSpace(newComment))
        {
            ModelState.AddModelError(nameof(TrackDetailViewModel.NewComment), "追記の内容を入力してください。");
            return View("Detail", Build(ticket, accessKey));
        }

        var comment = new TicketComment
        {
            TicketId = ticket.Id,
            AuthorName = ticket.RequesterName,
            IsStaff = false,
            IsInternal = false,
            Body = newComment.Trim(),
        };
        db.TicketComments.Add(comment);
        db.TicketEvents.Add(new TicketEvent
        {
            TicketId = ticket.Id,
            EventType = "comment",
            Description = "依頼者から追記がありました。",
            ActorName = ticket.RequesterName,
            IsVisibleToRequester = true,
        });
        await db.SaveChangesAsync(ct);

        ticket.Comments.Add(comment);
        Flash("追記を送信しました。");
        return View("Detail", Build(ticket, accessKey));
    }

    private TrackDetailViewModel Build(Ticket ticket, string accessKey) => new()
    {
        Ticket = ticket,
        AccessKey = accessKey,
        // 社内メモ(IsInternal)は依頼者に見せない
        Comments = [.. ticket.Comments.Where(c => !c.IsInternal).OrderBy(c => c.CreatedAt)],
        Events = [.. ticket.Events.Where(e => e.IsVisibleToRequester).OrderByDescending(e => e.CreatedAt)],
    };

    /// <summary>依頼者による添付ファイルの取得。キーを毎回検証する。</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Download(string ticketNo, string accessKey, int attachmentId,
        [FromServices] AttachmentStore store, CancellationToken ct)
    {
        var ticket = await tickets.FindForRequesterAsync(ticketNo, accessKey, ct);
        if (ticket is null) return NotFound();

        var file = ticket.Attachments.FirstOrDefault(a => a.Id == attachmentId && !a.IsInternal);
        if (file is null || !store.Exists(file.StoredName)) return NotFound();

        return PhysicalFile(store.PathOf(file.StoredName), file.ContentType, file.FileName);
    }
}
