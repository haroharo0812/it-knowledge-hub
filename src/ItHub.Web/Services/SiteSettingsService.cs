using ItHub.Web.Data;
using ItHub.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Services;

/// <summary>サイトの表示文言。管理画面から書き換えられるようDBに置く。</summary>
public class SiteSettingsService(AppDbContext db)
{
    public const string SiteName = "Site.Name";
    public const string Tagline = "Site.Tagline";
    public const string HeroTitle = "Hero.Title";
    public const string HeroLead = "Hero.Lead";
    public const string OwnerName = "Owner.Name";
    public const string OwnerRole = "Owner.Role";
    public const string OwnerBio = "Owner.Bio";
    public const string ContactEmail = "Contact.Email";
    public const string ResponseNote = "Contact.ResponseNote";
    public const string FooterNote = "Site.FooterNote";

    private Dictionary<string, string>? _cache;

    public async Task<Dictionary<string, string>> AllAsync(CancellationToken ct = default) =>
        _cache ??= await db.SiteSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);

    public async Task<string> GetAsync(string key, string fallback = "", CancellationToken ct = default)
    {
        var all = await AllAsync(ct);
        return all.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v : fallback;
    }

    public async Task SetAsync(string key, string value, CancellationToken ct = default)
    {
        var row = await db.SiteSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (row is null) db.SiteSettings.Add(new SiteSetting { Key = key, Value = value });
        else row.Value = value;
        await db.SaveChangesAsync(ct);
        _cache = null;
    }
}
