using System.Security.Claims;
using ItHub.Web.Models;

namespace ItHub.Web.Services;

/// <summary>閲覧者の権限。公開範囲の判定はすべてこの型を通す。</summary>
public sealed record ViewerContext(bool IsAuthenticated, bool IsAdmin, string? UserId, string? DisplayName)
{
    public static readonly ViewerContext Anonymous = new(false, false, null, null);

    /// <summary>登録者限定コンテンツを見られるか。</summary>
    public bool IsMember => IsAuthenticated;

    public static ViewerContext From(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true) return Anonymous;
        return new ViewerContext(
            true,
            user.IsInRole(Roles.Admin),
            user.FindFirstValue(ClaimTypes.NameIdentifier),
            user.FindFirstValue(ClaimTypes.Name));
    }

    /// <summary>この閲覧者に許される最も広い公開範囲(この値以下のコンテンツが閲覧可)。</summary>
    public Visibility MaxVisibility => IsAdmin ? Visibility.Private
        : IsMember ? Visibility.Members
        : Visibility.Public;
}
