namespace ItHub.Web.Models;

/// <summary>公開範囲。数値が大きいほど閲覧できる人が狭くなる。</summary>
public enum Visibility
{
    /// <summary>公開 — 誰でも閲覧可。一覧・検索・サイトマップに掲載。</summary>
    Public = 0,
    /// <summary>リンク限定 — URL(トークン)を知る人のみ。一覧・検索には出さない。</summary>
    Unlisted = 1,
    /// <summary>登録者限定 — ログイン済みメンバーのみ。</summary>
    Members = 2,
    /// <summary>非公開 — 管理者のみ。</summary>
    Private = 3,
}

/// <summary>コンテンツの公開状態。</summary>
public enum ContentStatus
{
    Draft = 0,
    Published = 1,
    Archived = 2,
}

/// <summary>依頼チケットの進行状態。</summary>
public enum TicketStatus
{
    /// <summary>受付</summary>
    New = 0,
    /// <summary>内容確認中</summary>
    Triage = 1,
    /// <summary>対応中</summary>
    InProgress = 2,
    /// <summary>返信待ち</summary>
    Waiting = 3,
    /// <summary>完了</summary>
    Resolved = 4,
    /// <summary>クローズ</summary>
    Closed = 5,
    /// <summary>お断り</summary>
    Rejected = 6,
}

public enum TicketPriority
{
    Low = 0,
    Normal = 1,
    High = 2,
    Urgent = 3,
}

/// <summary>依頼種別。</summary>
public enum RequestType
{
    Consulting = 0,
    Estimate = 1,
    Development = 2,
    Research = 3,
    Training = 4,
    Other = 9,
}
