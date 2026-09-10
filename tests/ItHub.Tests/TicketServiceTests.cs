using ItHub.Web.Models;
using ItHub.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Tests;

/// <summary>チケットの発行・採番・状態遷移。</summary>
public class TicketServiceTests
{
    [Fact]
    public async Task 受付番号は月ごとに1から連番になる()
    {
        using var t = new TestDb();
        var service = t.NewTicketService();
        var september = new DateTime(2026, 9, 10, 0, 0, 0, DateTimeKind.Utc);

        Assert.Equal("REQ-202609-0001", await service.NextTicketNoAsync(september));
        Assert.Equal("REQ-202609-0002", await service.NextTicketNoAsync(september));
        Assert.Equal("REQ-202610-0001", await service.NextTicketNoAsync(september.AddMonths(1)));
        Assert.Equal("REQ-202609-0003", await service.NextTicketNoAsync(september));
    }

    [Fact]
    public async Task 連続して発行しても受付番号は重複しない()
    {
        using var t = new TestDb();
        var service = t.NewTicketService();

        var numbers = new List<string>();
        for (var i = 0; i < 15; i++)
            numbers.Add((await service.IssueAsync(t.NewTicket($"依頼{i}"), null)).Ticket.TicketNo);

        Assert.Equal(numbers.Count, numbers.Distinct().Count());
    }

    [Fact]
    public async Task 発行直後のチケットは必ず非公開で受付状態になる()
    {
        using var t = new TestDb();
        var ticket = t.NewTicket();
        ticket.Visibility = Visibility.Public;   // 入力側で指定されても無視されること

        var result = await t.NewTicketService().IssueAsync(ticket, "10.0.0.1");

        Assert.Equal(Visibility.Private, result.Ticket.Visibility);
        Assert.Equal(TicketStatus.New, result.Ticket.Status);
        Assert.Equal("10.0.0.1", result.Ticket.SourceIp);
    }

    [Fact]
    public async Task 照会キーは平文で保存されない()
    {
        using var t = new TestDb();
        var result = await t.NewTicketService().IssueAsync(t.NewTicket(), null);

        Assert.NotEqual(result.AccessKey, result.Ticket.AccessKeyHash);
        Assert.Equal(64, result.Ticket.AccessKeyHash.Length);   // SHA-256 の16進表現
        Assert.DoesNotContain(TokenGenerator.Normalize(result.AccessKey), result.Ticket.AccessKeyHash);
    }

    [Fact]
    public async Task 発行時に受付履歴が1件残る()
    {
        using var t = new TestDb();
        var result = await t.NewTicketService().IssueAsync(t.NewTicket(), null);

        var events = await t.Db.TicketEvents.Where(e => e.TicketId == result.Ticket.Id).ToListAsync();
        Assert.Single(events);
        Assert.Equal("created", events[0].EventType);
    }

    [Fact]
    public async Task 正しい受付番号と照会キーで照会できる()
    {
        using var t = new TestDb();
        var service = t.NewTicketService();
        var result = await service.IssueAsync(t.NewTicket(), null);

        var found = await service.FindForRequesterAsync(result.Ticket.TicketNo, result.AccessKey);

        Assert.NotNull(found);
        Assert.Equal(result.Ticket.Id, found.Id);
    }

    [Theory]
    [InlineData(true, false)]    // 小文字
    [InlineData(false, true)]    // ハイフンなし
    [InlineData(true, true)]     // 両方
    public async Task 照会キーは大文字小文字とハイフンの違いを吸収する(bool lower, bool stripHyphen)
    {
        using var t = new TestDb();
        var service = t.NewTicketService();
        var result = await service.IssueAsync(t.NewTicket(), null);

        var key = result.AccessKey;
        if (lower) key = key.ToLowerInvariant();
        if (stripHyphen) key = key.Replace("-", "");

        Assert.NotNull(await service.FindForRequesterAsync(result.Ticket.TicketNo, key));
    }

    [Fact]
    public async Task 照会キーが違えば取り出せない()
    {
        using var t = new TestDb();
        var service = t.NewTicketService();
        var result = await service.IssueAsync(t.NewTicket(), null);

        Assert.Null(await service.FindForRequesterAsync(result.Ticket.TicketNo, "WRON-GKEY-0000-0000"));
        Assert.Null(await service.FindForRequesterAsync(result.Ticket.TicketNo, ""));
        Assert.Null(await service.FindForRequesterAsync("REQ-999999-9999", result.AccessKey));
    }

    [Fact]
    public async Task 照会キーを再発行すると以前のキーは使えなくなる()
    {
        using var t = new TestDb();
        var service = t.NewTicketService();
        var result = await service.IssueAsync(t.NewTicket(), null);
        var oldKey = result.AccessKey;

        var newKey = await service.ReissueAccessKeyAsync(result.Ticket, "管理者");

        Assert.Null(await service.FindForRequesterAsync(result.Ticket.TicketNo, oldKey));
        Assert.NotNull(await service.FindForRequesterAsync(result.Ticket.TicketNo, newKey));
    }

    [Theory]
    [InlineData(TicketStatus.New, TicketStatus.Triage, true)]
    [InlineData(TicketStatus.New, TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.New, TicketStatus.Resolved, false)]
    [InlineData(TicketStatus.New, TicketStatus.Closed, false)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Resolved, true)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Closed, true)]
    [InlineData(TicketStatus.Closed, TicketStatus.Resolved, false)]
    [InlineData(TicketStatus.New, TicketStatus.New, false)]
    public void 状態遷移は決められた組み合わせだけ許可される(TicketStatus from, TicketStatus to, bool expected)
    {
        Assert.Equal(expected, TicketService.CanTransition(from, to));
    }

    [Fact]
    public async Task 許可された遷移は履歴を残して反映される()
    {
        using var t = new TestDb();
        var service = t.NewTicketService();
        var result = await service.IssueAsync(t.NewTicket(), null);

        var ok = await service.ChangeStatusAsync(result.Ticket, TicketStatus.Triage, "管理者", "内容を確認します");

        Assert.True(ok);
        Assert.Equal(TicketStatus.Triage, result.Ticket.Status);
        Assert.Contains(await t.Db.TicketEvents.ToListAsync(),
            e => e.EventType == "status" && e.Description.Contains("内容確認中"));
        Assert.Contains(await t.Db.AuditLogs.ToListAsync(), a => a.Action == "ticket.status");
    }

    [Fact]
    public async Task 許可されない遷移は状態を変えない()
    {
        using var t = new TestDb();
        var service = t.NewTicketService();
        var result = await service.IssueAsync(t.NewTicket(), null);

        var ok = await service.ChangeStatusAsync(result.Ticket, TicketStatus.Closed, "管理者");

        Assert.False(ok);
        Assert.Equal(TicketStatus.New, result.Ticket.Status);
    }

    [Fact]
    public async Task 完了にすると完了日時が入り再開すると外れる()
    {
        using var t = new TestDb();
        var service = t.NewTicketService();
        var result = await service.IssueAsync(t.NewTicket(), null);

        await service.ChangeStatusAsync(result.Ticket, TicketStatus.InProgress, "管理者");
        await service.ChangeStatusAsync(result.Ticket, TicketStatus.Resolved, "管理者");
        Assert.NotNull(result.Ticket.ClosedAt);

        await service.ChangeStatusAsync(result.Ticket, TicketStatus.InProgress, "管理者");
        Assert.Null(result.Ticket.ClosedAt);
    }

    [Fact]
    public async Task 公開用の要約がなければ公開に上げられない()
    {
        using var t = new TestDb();
        var service = t.NewTicketService();
        var result = await service.IssueAsync(t.NewTicket(), null);

        var (ok, error) = await service.ChangeVisibilityAsync(result.Ticket, Visibility.Public, "  ", "管理者");

        Assert.False(ok);
        Assert.NotNull(error);
        Assert.Equal(Visibility.Private, result.Ticket.Visibility);
    }

    [Fact]
    public async Task 公開用の要約があれば公開に切り替わり監査に残る()
    {
        using var t = new TestDb();
        var service = t.NewTicketService();
        var result = await service.IssueAsync(t.NewTicket(), null);

        var (ok, _) = await service.ChangeVisibilityAsync(
            result.Ticket, Visibility.Public, "匿名化した要約です。", "管理者");

        Assert.True(ok);
        Assert.Equal(Visibility.Public, result.Ticket.Visibility);
        Assert.Equal("匿名化した要約です。", result.Ticket.PublicSummary);
        Assert.Contains(await t.Db.AuditLogs.ToListAsync(),
            a => a.Action == "ticket.visibility" && a.Detail!.Contains("Private -> Public"));
    }

    [Fact]
    public async Task 公開範囲の変更履歴は依頼者には見せない()
    {
        using var t = new TestDb();
        var service = t.NewTicketService();
        var result = await service.IssueAsync(t.NewTicket(), null);

        await service.ChangeVisibilityAsync(result.Ticket, Visibility.Public, "要約", "管理者");

        var visibilityEvent = await t.Db.TicketEvents.FirstAsync(e => e.EventType == "visibility");
        Assert.False(visibilityEvent.IsVisibleToRequester);
    }

    [Fact]
    public async Task 依頼者の照会では社内メモを除外できる()
    {
        using var t = new TestDb();
        var service = t.NewTicketService();
        var result = await service.IssueAsync(t.NewTicket(), null);

        t.Db.TicketComments.AddRange(
            new TicketComment { TicketId = result.Ticket.Id, AuthorName = "管理者", IsStaff = true,
                IsInternal = false, Body = "返信です。" },
            new TicketComment { TicketId = result.Ticket.Id, AuthorName = "管理者", IsStaff = true,
                IsInternal = true, Body = "社内メモです。" });
        await t.Db.SaveChangesAsync();

        var found = await service.FindForRequesterAsync(result.Ticket.TicketNo, result.AccessKey);
        var visible = found!.Comments.Where(c => !c.IsInternal).ToList();

        Assert.Single(visible);
        Assert.Equal("返信です。", visible[0].Body);
    }
}
