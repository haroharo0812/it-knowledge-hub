namespace ItHub.Web.Models;

/// <summary>列挙体の日本語表示名。ビューと管理画面で共用する。</summary>
public static class DisplayNames
{
    public static string Of(Visibility v) => v switch
    {
        Visibility.Public => "公開",
        Visibility.Unlisted => "リンク限定",
        Visibility.Members => "登録者限定",
        Visibility.Private => "非公開",
        _ => v.ToString(),
    };

    public static string DescriptionOf(Visibility v) => v switch
    {
        Visibility.Public => "誰でも閲覧できます。一覧と検索に表示されます。",
        Visibility.Unlisted => "共有URLを知っている人だけが閲覧できます。一覧と検索には出ません。",
        Visibility.Members => "ログイン済みのメンバーだけが閲覧できます。",
        Visibility.Private => "管理者だけが閲覧できます。",
        _ => string.Empty,
    };

    public static string Of(ContentStatus s) => s switch
    {
        ContentStatus.Draft => "下書き",
        ContentStatus.Published => "公開中",
        ContentStatus.Archived => "アーカイブ",
        _ => s.ToString(),
    };

    public static string Of(TicketStatus s) => s switch
    {
        TicketStatus.New => "受付",
        TicketStatus.Triage => "内容確認中",
        TicketStatus.InProgress => "対応中",
        TicketStatus.Waiting => "返信待ち",
        TicketStatus.Resolved => "完了",
        TicketStatus.Closed => "クローズ",
        TicketStatus.Rejected => "お断り",
        _ => s.ToString(),
    };

    public static string Of(TicketPriority p) => p switch
    {
        TicketPriority.Low => "低",
        TicketPriority.Normal => "中",
        TicketPriority.High => "高",
        TicketPriority.Urgent => "緊急",
        _ => p.ToString(),
    };

    public static string Of(RequestType t) => t switch
    {
        RequestType.Consulting => "相談・壁打ち",
        RequestType.Estimate => "見積依頼",
        RequestType.Development => "開発・構築",
        RequestType.Research => "調査・レポート作成",
        RequestType.Training => "研修・勉強会",
        RequestType.Other => "その他",
        _ => t.ToString(),
    };

    /// <summary>状態バッジのCSSクラス名。</summary>
    public static string BadgeOf(TicketStatus s) => s switch
    {
        TicketStatus.New => "badge-new",
        TicketStatus.Triage => "badge-triage",
        TicketStatus.InProgress => "badge-progress",
        TicketStatus.Waiting => "badge-waiting",
        TicketStatus.Resolved => "badge-resolved",
        TicketStatus.Closed => "badge-closed",
        TicketStatus.Rejected => "badge-rejected",
        _ => "badge-closed",
    };

    public static string BadgeOf(Visibility v) => v switch
    {
        Visibility.Public => "vis-public",
        Visibility.Unlisted => "vis-unlisted",
        Visibility.Members => "vis-members",
        Visibility.Private => "vis-private",
        _ => "vis-private",
    };
}
