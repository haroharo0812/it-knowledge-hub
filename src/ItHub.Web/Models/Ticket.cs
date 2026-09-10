using System.ComponentModel.DataAnnotations;

namespace ItHub.Web.Models;

/// <summary>お仕事依頼チケット。ゲスト(未ログイン)からの発行を前提とする。</summary>
public class Ticket
{
    public int Id { get; set; }

    /// <summary>受付番号。REQ-YYYYMM-0001 形式で月ごとに採番する。</summary>
    [Required, MaxLength(20)]
    public string TicketNo { get; set; } = string.Empty;

    [Required, MaxLength(160)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Body { get; set; } = string.Empty;

    public RequestType RequestType { get; set; } = RequestType.Consulting;
    public TicketStatus Status { get; set; } = TicketStatus.New;
    public TicketPriority Priority { get; set; } = TicketPriority.Normal;

    // --- 依頼者情報(個人情報。既定では管理者のみ閲覧可) ---
    [Required, MaxLength(80)]
    public string RequesterName { get; set; } = string.Empty;
    [Required, MaxLength(200)]
    public string RequesterEmail { get; set; } = string.Empty;
    [MaxLength(120)]
    public string? RequesterCompany { get; set; }
    [MaxLength(40)]
    public string? RequesterPhone { get; set; }

    /// <summary>希望予算の表示文字列(例: 30万円程度)。</summary>
    [MaxLength(60)]
    public string? BudgetNote { get; set; }
    /// <summary>希望納期。</summary>
    public DateTime? DesiredDate { get; set; }

    /// <summary>照会キーのSHA-256ハッシュ。平文は発行時に一度だけ依頼者へ表示する。</summary>
    [Required, MaxLength(64)]
    public string AccessKeyHash { get; set; } = string.Empty;

    /// <summary>ログイン中に発行された場合の紐づけ先ユーザー。</summary>
    public string? OwnerUserId { get; set; }
    public AppUser? OwnerUser { get; set; }

    /// <summary>担当者(管理者)。</summary>
    public string? AssigneeId { get; set; }
    public AppUser? Assignee { get; set; }

    /// <summary>公開範囲。既定は非公開。管理者が実績として公開に切り替えられる。</summary>
    public Visibility Visibility { get; set; } = Visibility.Private;

    /// <summary>公開時に外部へ見せる要約。個人情報を含めないための別項目。</summary>
    [MaxLength(600)]
    public string? PublicSummary { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAt { get; set; }

    /// <summary>発行元IP(不正投稿の追跡用。個人情報として非公開扱い)。</summary>
    [MaxLength(64)]
    public string? SourceIp { get; set; }

    public List<TicketComment> Comments { get; set; } = [];
    public List<TicketEvent> Events { get; set; } = [];
    public List<TicketAttachment> Attachments { get; set; } = [];

    public bool IsOpen => Status is not (TicketStatus.Resolved or TicketStatus.Closed or TicketStatus.Rejected);
}

/// <summary>チケットのやり取り。IsInternal=true は依頼者に見せない社内メモ。</summary>
public class TicketComment
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;

    [Required, MaxLength(80)]
    public string AuthorName { get; set; } = string.Empty;
    /// <summary>管理者の投稿か(依頼者側の投稿と区別する)。</summary>
    public bool IsStaff { get; set; }
    /// <summary>社内メモ。依頼者の照会画面には出さない。</summary>
    public bool IsInternal { get; set; }

    [Required]
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>状態変更などの履歴。</summary>
public class TicketEvent
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;

    [Required, MaxLength(40)]
    public string EventType { get; set; } = string.Empty;
    [MaxLength(400)]
    public string Description { get; set; } = string.Empty;
    [MaxLength(80)]
    public string? ActorName { get; set; }
    /// <summary>依頼者にも見せる履歴か。</summary>
    public bool IsVisibleToRequester { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>チケット添付ファイル。実体はApp_Data配下に置き、直リンクさせない。</summary>
public class TicketAttachment
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;

    [Required, MaxLength(200)]
    public string FileName { get; set; } = string.Empty;
    /// <summary>ディスク上の保存名(GUID)。</summary>
    [Required, MaxLength(80)]
    public string StoredName { get; set; } = string.Empty;
    [MaxLength(120)]
    public string ContentType { get; set; } = "application/octet-stream";
    public long Size { get; set; }
    public bool IsInternal { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>受付番号の月次採番カウンタ。</summary>
public class TicketSequence
{
    /// <summary>yyyyMM。</summary>
    [MaxLength(6)]
    public string YearMonth { get; set; } = string.Empty;
    public int LastNumber { get; set; }
}

/// <summary>公開範囲の変更など、後から説明責任が生じる操作の記録。</summary>
public class AuditLog
{
    public long Id { get; set; }
    [MaxLength(80)]
    public string? ActorName { get; set; }
    [Required, MaxLength(40)]
    public string Action { get; set; } = string.Empty;
    [Required, MaxLength(40)]
    public string EntityType { get; set; } = string.Empty;
    [MaxLength(40)]
    public string? EntityId { get; set; }
    [MaxLength(600)]
    public string? Detail { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
