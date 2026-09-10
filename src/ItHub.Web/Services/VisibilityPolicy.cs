using ItHub.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Services;

/// <summary>
/// 公開範囲の唯一の判定場所。
/// 「一覧に載せてよいか(ListVisible)」と「直接開いてよいか(CanView)」を分けているのが要点で、
/// リンク限定(Unlisted)は一覧には出さないが共有トークンがあれば開ける。
/// </summary>
public static class VisibilityPolicy
{
    /// <summary>一覧・検索に出してよい記事だけに絞る。</summary>
    public static IQueryable<Article> ListVisibleTo(this IQueryable<Article> q, ViewerContext v)
    {
        if (v.IsAdmin) return q;
        if (v.IsMember)
            return q.Where(a => a.Status == ContentStatus.Published
                && (a.Visibility == Visibility.Public || a.Visibility == Visibility.Members));
        return q.Where(a => a.Status == ContentStatus.Published && a.Visibility == Visibility.Public);
    }

    /// <summary>記事を直接開けるか。shareToken はリンク限定記事のときだけ効く。</summary>
    public static bool CanView(Article a, ViewerContext v, string? shareToken = null)
    {
        if (v.IsAdmin) return true;
        if (a.Status != ContentStatus.Published) return false;

        return a.Visibility switch
        {
            Visibility.Public => true,
            Visibility.Members => v.IsMember,
            Visibility.Unlisted => !string.IsNullOrEmpty(shareToken)
                                   && !string.IsNullOrEmpty(a.ShareToken)
                                   && FixedTimeEquals(a.ShareToken, shareToken),
            Visibility.Private => false,
            _ => false,
        };
    }

    /// <summary>実績を一覧に出してよいものだけに絞る。</summary>
    public static IQueryable<WorkItem> ListVisibleTo(this IQueryable<WorkItem> q, ViewerContext v)
    {
        if (v.IsAdmin) return q;
        if (v.IsMember)
            return q.Where(w => w.Visibility == Visibility.Public || w.Visibility == Visibility.Members);
        return q.Where(w => w.Visibility == Visibility.Public);
    }

    /// <summary>公開実績としてチケットを一覧に出してよいものだけに絞る。</summary>
    public static IQueryable<Ticket> ListVisibleTo(this IQueryable<Ticket> q, ViewerContext v)
    {
        if (v.IsAdmin) return q;
        if (v.IsMember)
            return q.Where(t => t.Visibility == Visibility.Public || t.Visibility == Visibility.Members);
        return q.Where(t => t.Visibility == Visibility.Public);
    }

    /// <summary>タイミング差から値を推測されないための比較。</summary>
    public static bool FixedTimeEquals(string a, string b)
    {
        var x = System.Text.Encoding.UTF8.GetBytes(a);
        var y = System.Text.Encoding.UTF8.GetBytes(b);
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(x, y);
    }
}
