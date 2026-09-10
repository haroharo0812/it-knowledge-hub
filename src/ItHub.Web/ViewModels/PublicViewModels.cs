using System.ComponentModel.DataAnnotations;
using ItHub.Web.Models;
using ItHub.Web.Services;

namespace ItHub.Web.ViewModels;

/// <summary>ページ送りの共通形。</summary>
public class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 12;
    public int TotalCount { get; init; }
    public int TotalPages => TotalCount == 0 ? 1 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrev => Page > 1;
    public bool HasNext => Page < TotalPages;
}

public class HomeViewModel
{
    public string HeroTitle { get; set; } = string.Empty;
    public string HeroLead { get; set; } = string.Empty;
    public string ResponseNote { get; set; } = string.Empty;
    public List<ServiceOffering> Offerings { get; set; } = [];
    public List<Article> LatestArticles { get; set; } = [];
    public List<WorkItem> Works { get; set; } = [];
    public List<Ticket> PublicTickets { get; set; } = [];
    public int PublishedArticleCount { get; set; }
    public int HandledTicketCount { get; set; }
    public int CategoryCount { get; set; }
}

public class AboutViewModel
{
    public string OwnerName { get; set; } = string.Empty;
    public string OwnerRole { get; set; } = string.Empty;
    public string OwnerBio { get; set; } = string.Empty;
    public string ContactEmail { get; set; } = string.Empty;
    public string ResponseNote { get; set; } = string.Empty;
    public List<IGrouping<string, Skill>> SkillGroups { get; set; } = [];
    public List<ServiceOffering> Offerings { get; set; } = [];
}

public class WorksViewModel
{
    public List<WorkItem> Works { get; set; } = [];
    public List<Ticket> PublicTickets { get; set; } = [];
    /// <summary>ログインすればさらに見られる件数(未ログイン時の案内用)。</summary>
    public int HiddenForGuestCount { get; set; }
}

public class KnowledgeListViewModel
{
    public PagedResult<Article> Result { get; set; } = new();
    public List<Category> Categories { get; set; } = [];
    public List<Tag> Tags { get; set; } = [];
    public string? Query { get; set; }
    public string? CategorySlug { get; set; }
    public string? TagSlug { get; set; }
    public string Sort { get; set; } = "new";
}

public class ArticleDetailViewModel
{
    public Article Article { get; set; } = null!;
    public List<TocItem> Toc { get; set; } = [];
    public Microsoft.AspNetCore.Html.HtmlString BodyHtml { get; set; } = Microsoft.AspNetCore.Html.HtmlString.Empty;
    public List<Article> Related { get; set; } = [];
    /// <summary>リンク限定記事を共有URLで開いているか(注意書きの出し分けに使う)。</summary>
    public bool ViaShareLink { get; set; }
}

/// <summary>依頼フォームの入力。</summary>
public class RequestFormViewModel
{
    [Required(ErrorMessage = "件名を入力してください。")]
    [StringLength(160, ErrorMessage = "件名は160文字以内で入力してください。")]
    [Display(Name = "件名")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "ご相談内容を入力してください。")]
    [StringLength(8000, MinimumLength = 10, ErrorMessage = "ご相談内容は10文字以上8000文字以内で入力してください。")]
    [Display(Name = "ご相談内容")]
    public string Body { get; set; } = string.Empty;

    [Display(Name = "ご依頼の種別")]
    public RequestType RequestType { get; set; } = RequestType.Consulting;

    [Required(ErrorMessage = "お名前を入力してください。")]
    [StringLength(80)]
    [Display(Name = "お名前")]
    public string RequesterName { get; set; } = string.Empty;

    [Required(ErrorMessage = "メールアドレスを入力してください。")]
    [EmailAddress(ErrorMessage = "メールアドレスの形式が正しくありません。")]
    [StringLength(200)]
    [Display(Name = "メールアドレス")]
    public string RequesterEmail { get; set; } = string.Empty;

    [StringLength(120)]
    [Display(Name = "会社名・組織名")]
    public string? RequesterCompany { get; set; }

    [StringLength(40)]
    [Display(Name = "電話番号")]
    public string? RequesterPhone { get; set; }

    [StringLength(60)]
    [Display(Name = "ご予算の目安")]
    public string? BudgetNote { get; set; }

    [Display(Name = "ご希望の期日")]
    [DataType(DataType.Date)]
    public DateTime? DesiredDate { get; set; }

    [Display(Name = "添付ファイル")]
    public IFormFile? Attachment { get; set; }

    [Range(typeof(bool), "true", "true", ErrorMessage = "個人情報の取り扱いへの同意が必要です。")]
    [Display(Name = "同意")]
    public bool AgreePrivacy { get; set; }

    /// <summary>入力欄に見せない仕掛け。自動投稿がここを埋めたら弾く。</summary>
    public string? Website { get; set; }

    public List<ServiceOffering> Offerings { get; set; } = [];
    public string ResponseNote { get; set; } = string.Empty;
}

public class RequestCompleteViewModel
{
    public string TicketNo { get; set; } = string.Empty;
    public string AccessKey { get; set; } = string.Empty;
    public string RequesterEmail { get; set; } = string.Empty;
    public string ResponseNote { get; set; } = string.Empty;
}

public class TrackLookupViewModel
{
    [Required(ErrorMessage = "受付番号を入力してください。")]
    [Display(Name = "受付番号")]
    public string TicketNo { get; set; } = string.Empty;

    [Required(ErrorMessage = "照会キーを入力してください。")]
    [Display(Name = "照会キー")]
    public string AccessKey { get; set; } = string.Empty;
}

public class TrackDetailViewModel
{
    public Ticket Ticket { get; set; } = null!;
    /// <summary>依頼者に見せてよいコメントだけ。</summary>
    public List<TicketComment> Comments { get; set; } = [];
    public List<TicketEvent> Events { get; set; } = [];
    public string AccessKey { get; set; } = string.Empty;

    [StringLength(4000, ErrorMessage = "追記は4000文字以内で入力してください。")]
    [Display(Name = "追記")]
    public string? NewComment { get; set; }
}

public class LoginViewModel
{
    [Required(ErrorMessage = "メールアドレスを入力してください。")]
    [EmailAddress(ErrorMessage = "メールアドレスの形式が正しくありません。")]
    [Display(Name = "メールアドレス")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "パスワードを入力してください。")]
    [DataType(DataType.Password)]
    [Display(Name = "パスワード")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "ログイン状態を保持する")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "メールアドレスを入力してください。")]
    [EmailAddress(ErrorMessage = "メールアドレスの形式が正しくありません。")]
    [Display(Name = "メールアドレス")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "表示名を入力してください。")]
    [StringLength(60)]
    [Display(Name = "表示名")]
    public string DisplayName { get; set; } = string.Empty;

    [StringLength(120)]
    [Display(Name = "会社名・組織名")]
    public string? Company { get; set; }

    [Required(ErrorMessage = "パスワードを入力してください。")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "パスワードは8文字以上で入力してください。")]
    [DataType(DataType.Password)]
    [Display(Name = "パスワード")]
    public string Password { get; set; } = string.Empty;

    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "パスワードが一致しません。")]
    [Display(Name = "パスワード(確認)")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
