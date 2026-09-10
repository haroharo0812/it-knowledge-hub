using System.ComponentModel.DataAnnotations;
using ItHub.Web.Models;
using ItHub.Web.ViewModels;

namespace ItHub.Web.Areas.Admin.ViewModels;

public class DashboardViewModel
{
    public int OpenTickets { get; set; }
    public int NewTickets { get; set; }
    public int TicketsThisMonth { get; set; }
    public int ArticleCount { get; set; }
    public int DraftCount { get; set; }
    public int MemberCount { get; set; }
    public List<(TicketStatus Status, int Count)> StatusBreakdown { get; set; } = [];
    public List<(Visibility Visibility, int Count)> ArticleVisibility { get; set; } = [];
    public List<Ticket> RecentTickets { get; set; } = [];
    public List<Article> RecentArticles { get; set; } = [];
    public List<AuditLog> RecentAudit { get; set; } = [];
}

public class TicketListViewModel
{
    public PagedResult<Ticket> Result { get; set; } = new();
    public TicketStatus? Status { get; set; }
    public RequestType? Type { get; set; }
    public Visibility? Visibility { get; set; }
    public string? Query { get; set; }
    public bool OpenOnly { get; set; }
    public int TotalOpen { get; set; }
}

public class TicketDetailViewModel
{
    public Ticket Ticket { get; set; } = null!;
    public List<AppUser> Assignees { get; set; } = [];
    public TicketStatus[] NextStatuses { get; set; } = [];
    /// <summary>直前の操作で再発行された照会キー(その場限りの表示)。</summary>
    public string? IssuedAccessKey { get; set; }
}

/// <summary>記事の作成・編集フォーム。</summary>
public class ArticleEditViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "タイトルを入力してください。")]
    [StringLength(160)]
    [Display(Name = "タイトル")]
    public string Title { get; set; } = string.Empty;

    [StringLength(160)]
    [RegularExpression("^[a-z0-9-]*$", ErrorMessage = "スラッグは半角英小文字・数字・ハイフンのみ使用できます。")]
    [Display(Name = "スラッグ (URL)")]
    public string? Slug { get; set; }

    [StringLength(400)]
    [Display(Name = "要約")]
    public string? Summary { get; set; }

    [Required(ErrorMessage = "本文を入力してください。")]
    [Display(Name = "本文 (Markdown)")]
    public string Body { get; set; } = string.Empty;

    [Display(Name = "カテゴリ")]
    public int? CategoryId { get; set; }

    [Display(Name = "公開範囲")]
    public Visibility Visibility { get; set; } = Visibility.Private;

    [Display(Name = "公開状態")]
    public ContentStatus Status { get; set; } = ContentStatus.Draft;

    [Display(Name = "先頭に固定する")]
    public bool IsPinned { get; set; }

    [Display(Name = "タグ")]
    public List<int> TagIds { get; set; } = [];

    public List<Category> Categories { get; set; } = [];
    public List<Tag> Tags { get; set; } = [];
    public string? ShareToken { get; set; }
    public int ViewCount { get; set; }
    public DateTime? PublishedAt { get; set; }
    public bool IsNew => Id == 0;
}

public class ArticleListViewModel
{
    public PagedResult<Article> Result { get; set; } = new();
    public List<Category> Categories { get; set; } = [];
    public string? Query { get; set; }
    public Visibility? Visibility { get; set; }
    public ContentStatus? Status { get; set; }
    public int? CategoryId { get; set; }
}

public class TaxonomyViewModel
{
    public List<Category> Categories { get; set; } = [];
    public List<Tag> Tags { get; set; } = [];
    public Dictionary<int, int> CategoryUsage { get; set; } = [];
    public Dictionary<int, int> TagUsage { get; set; } = [];
    public Category EditingCategory { get; set; } = new();
    public Tag EditingTag { get; set; } = new();
}

public class MemberListViewModel
{
    public List<MemberRow> Members { get; set; } = [];
}

public record MemberRow(AppUser User, IList<string> Roles, int TicketCount);

public class SettingsViewModel
{
    public List<SiteSetting> Settings { get; set; } = [];
}
