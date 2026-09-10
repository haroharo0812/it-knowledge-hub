using System.Data;
using ItHub.Web.Data;
using ItHub.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Services;

/// <summary>チケット発行の結果。照会キーの平文はここでしか返さない。</summary>
public sealed record TicketIssueResult(Ticket Ticket, string AccessKey);

/// <summary>チケットの発行・採番・状態遷移。</summary>
public class TicketService(AppDbContext db, AuditService audit, ILogger<TicketService> logger)
{
    /// <summary>状態ごとに次へ進める先。管理画面のプルダウンと検証の両方でこれを使う。</summary>
    public static readonly IReadOnlyDictionary<TicketStatus, TicketStatus[]> AllowedTransitions =
        new Dictionary<TicketStatus, TicketStatus[]>
        {
            [TicketStatus.New] = [TicketStatus.Triage, TicketStatus.InProgress, TicketStatus.Rejected],
            [TicketStatus.Triage] = [TicketStatus.InProgress, TicketStatus.Waiting, TicketStatus.Rejected],
            [TicketStatus.InProgress] = [TicketStatus.Waiting, TicketStatus.Resolved, TicketStatus.Rejected],
            [TicketStatus.Waiting] = [TicketStatus.InProgress, TicketStatus.Resolved, TicketStatus.Rejected],
            [TicketStatus.Resolved] = [TicketStatus.Closed, TicketStatus.InProgress],
            [TicketStatus.Closed] = [TicketStatus.InProgress],
            [TicketStatus.Rejected] = [TicketStatus.Triage],
        };

    public static bool CanTransition(TicketStatus from, TicketStatus to) =>
        from != to && AllowedTransitions.TryGetValue(from, out var next) && next.Contains(to);

    /// <summary>受付番号を採番する。REQ-yyyyMM-0001 形式で月ごとに 1 から振り直す。</summary>
    public async Task<string> NextTicketNoAsync(DateTime nowUtc, CancellationToken ct = default)
    {
        var ym = nowUtc.ToString("yyyyMM");

        // 同時発行での重複を避けるため、採番だけを直列化したトランザクションで囲う。
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var seq = await db.TicketSequences.FirstOrDefaultAsync(s => s.YearMonth == ym, ct);
        if (seq is null)
        {
            seq = new TicketSequence { YearMonth = ym, LastNumber = 0 };
            db.TicketSequences.Add(seq);
        }
        seq.LastNumber++;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return $"REQ-{ym}-{seq.LastNumber:D4}";
    }

    /// <summary>依頼フォームからチケットを発行する。</summary>
    public async Task<TicketIssueResult> IssueAsync(Ticket ticket, string? sourceIp, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        ticket.TicketNo = await NextTicketNoAsync(now, ct);
        ticket.CreatedAt = now;
        ticket.UpdatedAt = now;
        ticket.Status = TicketStatus.New;
        ticket.Visibility = Visibility.Private;   // 依頼は必ず非公開から始める
        ticket.SourceIp = sourceIp;

        var accessKey = TokenGenerator.NewAccessKey();
        ticket.AccessKeyHash = TokenGenerator.Hash(accessKey);

        db.Tickets.Add(ticket);
        db.TicketEvents.Add(new TicketEvent
        {
            Ticket = ticket,
            EventType = "created",
            Description = "依頼を受け付けました。",
            ActorName = ticket.RequesterName,
            IsVisibleToRequester = true,
            CreatedAt = now,
        });
        await db.SaveChangesAsync(ct);

        logger.LogInformation("チケット {TicketNo} を発行しました", ticket.TicketNo);
        return new TicketIssueResult(ticket, accessKey);
    }

    /// <summary>受付番号と照会キーでチケットを取り出す。どちらかが違えば null。</summary>
    public async Task<Ticket?> FindForRequesterAsync(string ticketNo, string accessKey, CancellationToken ct = default)
    {
        var normalizedNo = (ticketNo ?? string.Empty).Trim().ToUpperInvariant();
        var ticket = await db.Tickets
            .Include(t => t.Comments)
            .Include(t => t.Events)
            .Include(t => t.Attachments)
            .FirstOrDefaultAsync(t => t.TicketNo == normalizedNo, ct);

        if (ticket is null) return null;
        return TokenGenerator.Verify(accessKey ?? string.Empty, ticket.AccessKeyHash) ? ticket : null;
    }

    /// <summary>状態を変更し、履歴を残す。遷移できない組み合わせは false。</summary>
    public async Task<bool> ChangeStatusAsync(Ticket ticket, TicketStatus to, string actorName,
        string? note = null, CancellationToken ct = default)
    {
        if (!CanTransition(ticket.Status, to)) return false;

        var from = ticket.Status;
        ticket.Status = to;
        if (to is TicketStatus.Closed or TicketStatus.Rejected or TicketStatus.Resolved)
            ticket.ClosedAt ??= DateTime.UtcNow;
        else
            ticket.ClosedAt = null;

        db.TicketEvents.Add(new TicketEvent
        {
            TicketId = ticket.Id,
            EventType = "status",
            Description = $"状態を「{DisplayNames.Of(from)}」から「{DisplayNames.Of(to)}」へ変更しました。"
                          + (string.IsNullOrWhiteSpace(note) ? "" : $" 補足: {note}"),
            ActorName = actorName,
            IsVisibleToRequester = true,
        });
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(actorName, "ticket.status", nameof(Ticket), ticket.TicketNo,
            $"{from} -> {to}", ct);
        return true;
    }

    /// <summary>チケットの公開範囲を変更する。公開に上げるときは公開用要約を必須にする。</summary>
    public async Task<(bool ok, string? error)> ChangeVisibilityAsync(Ticket ticket, Visibility to,
        string? publicSummary, string actorName, CancellationToken ct = default)
    {
        if (to != Visibility.Private && string.IsNullOrWhiteSpace(publicSummary))
            return (false, "非公開以外にする場合は、個人情報を含まない公開用の要約が必要です。");

        var from = ticket.Visibility;
        ticket.Visibility = to;
        ticket.PublicSummary = to == Visibility.Private ? publicSummary : publicSummary!.Trim();

        db.TicketEvents.Add(new TicketEvent
        {
            TicketId = ticket.Id,
            EventType = "visibility",
            Description = $"公開範囲を「{DisplayNames.Of(from)}」から「{DisplayNames.Of(to)}」へ変更しました。",
            ActorName = actorName,
            IsVisibleToRequester = false,
        });
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(actorName, "ticket.visibility", nameof(Ticket), ticket.TicketNo,
            $"{from} -> {to}", ct);
        return (true, null);
    }

    /// <summary>照会キーを作り直す。依頼者が紛失したときに使う。</summary>
    public async Task<string> ReissueAccessKeyAsync(Ticket ticket, string actorName, CancellationToken ct = default)
    {
        var key = TokenGenerator.NewAccessKey();
        ticket.AccessKeyHash = TokenGenerator.Hash(key);
        db.TicketEvents.Add(new TicketEvent
        {
            TicketId = ticket.Id,
            EventType = "accesskey",
            Description = "照会キーを再発行しました。以前のキーは使えません。",
            ActorName = actorName,
            IsVisibleToRequester = false,
        });
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(actorName, "ticket.reissue", nameof(Ticket), ticket.TicketNo, null, ct);
        return key;
    }
}
