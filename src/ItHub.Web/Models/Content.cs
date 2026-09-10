using System.ComponentModel.DataAnnotations;

namespace ItHub.Web.Models;

/// <summary>ナレッジ記事のカテゴリ。</summary>
public class Category
{
    public int Id { get; set; }
    [Required, MaxLength(60)]
    public string Name { get; set; } = string.Empty;
    [Required, MaxLength(60)]
    public string Slug { get; set; } = string.Empty;
    [MaxLength(300)]
    public string? Description { get; set; }
    /// <summary>アクセントカラー(#RRGGBB)。一覧の色分けに使う。</summary>
    [MaxLength(7)]
    public string ColorHex { get; set; } = "#5B8DEF";
    public int SortOrder { get; set; }

    public List<Article> Articles { get; set; } = [];
}

public class Tag
{
    public int Id { get; set; }
    [Required, MaxLength(40)]
    public string Name { get; set; } = string.Empty;
    [Required, MaxLength(40)]
    public string Slug { get; set; } = string.Empty;

    public List<ArticleTag> ArticleTags { get; set; } = [];
}

public class ArticleTag
{
    public int ArticleId { get; set; }
    public Article Article { get; set; } = null!;
    public int TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}

/// <summary>情報共有の本体。公開範囲(Visibility)と公開状態(Status)を独立して持つ。</summary>
public class Article
{
    public int Id { get; set; }

    [Required, MaxLength(160)]
    public string Title { get; set; } = string.Empty;

    /// <summary>URLに使う識別子。公開記事の恒久URLとなるため一意。</summary>
    [Required, MaxLength(160)]
    public string Slug { get; set; } = string.Empty;

    [MaxLength(400)]
    public string? Summary { get; set; }

    /// <summary>Markdown原文。表示時にHTMLへ変換する。</summary>
    public string Body { get; set; } = string.Empty;

    public Visibility Visibility { get; set; } = Visibility.Private;
    public ContentStatus Status { get; set; } = ContentStatus.Draft;

    /// <summary>リンク限定公開のときに使う共有トークン。再発行で失効させられる。</summary>
    [MaxLength(64)]
    public string ShareToken { get; set; } = string.Empty;

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    public string? AuthorId { get; set; }
    public AppUser? Author { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PublishedAt { get; set; }

    public int ViewCount { get; set; }
    public bool IsPinned { get; set; }

    public List<ArticleTag> ArticleTags { get; set; } = [];

    /// <summary>一覧・検索に載せてよい記事か(公開かつ公開中)。</summary>
    public bool IsListable => Status == ContentStatus.Published && Visibility == Visibility.Public;
}

/// <summary>お仕事依頼メニュー(トップページに並べる提供サービス)。</summary>
public class ServiceOffering
{
    public int Id { get; set; }
    [Required, MaxLength(80)]
    public string Title { get; set; } = string.Empty;
    [MaxLength(600)]
    public string Description { get; set; } = string.Empty;
    /// <summary>目安価格の表示文字列(例: 5万円〜 / 応相談)。</summary>
    [MaxLength(60)]
    public string? PriceNote { get; set; }
    /// <summary>目安期間の表示文字列(例: 2〜4週間)。</summary>
    [MaxLength(60)]
    public string? LeadTimeNote { get; set; }
    /// <summary>カード左上に出す絵文字またはアイコン文字。</summary>
    [MaxLength(8)]
    public string Icon { get; set; } = "◆";
    public RequestType DefaultRequestType { get; set; } = RequestType.Consulting;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>実績。守秘のため公開範囲を個別に設定する。</summary>
public class WorkItem
{
    public int Id { get; set; }
    [Required, MaxLength(160)]
    public string Title { get; set; } = string.Empty;
    /// <summary>顧客名。伏せる場合は「製造業A社」のように匿名化して入れる。</summary>
    [MaxLength(120)]
    public string? ClientLabel { get; set; }
    [MaxLength(60)]
    public string? Period { get; set; }
    [MaxLength(800)]
    public string Summary { get; set; } = string.Empty;
    /// <summary>使用技術。カンマ区切りで保持する。</summary>
    [MaxLength(300)]
    public string? Technologies { get; set; }
    public Visibility Visibility { get; set; } = Visibility.Private;
    public int SortOrder { get; set; }

    public string[] TechnologyList =>
        string.IsNullOrWhiteSpace(Technologies)
            ? []
            : Technologies.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

/// <summary>スキル(プロフィールページのレーダー的な一覧)。</summary>
public class Skill
{
    public int Id { get; set; }
    [Required, MaxLength(40)]
    public string Category { get; set; } = string.Empty;
    [Required, MaxLength(60)]
    public string Name { get; set; } = string.Empty;
    /// <summary>習熟度 1〜5。</summary>
    public int Level { get; set; } = 3;
    [MaxLength(200)]
    public string? Note { get; set; }
    public int SortOrder { get; set; }
}

/// <summary>サイト表示文言などの設定値(キー/バリュー)。</summary>
public class SiteSetting
{
    [MaxLength(60)]
    public string Key { get; set; } = string.Empty;
    [MaxLength(2000)]
    public string Value { get; set; } = string.Empty;
    [MaxLength(200)]
    public string? Description { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
