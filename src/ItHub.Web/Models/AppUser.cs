using Microsoft.AspNetCore.Identity;

namespace ItHub.Web.Models;

/// <summary>サイト利用者。管理者(Admin)と登録メンバー(Member)を兼ねる。</summary>
public class AppUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
    public string? Company { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
    public bool IsActive { get; set; } = true;
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string Member = "Member";
    public static readonly string[] All = [Admin, Member];
}
