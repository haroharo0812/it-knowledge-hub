using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ItHub.Web.Services;

/// <summary>URL用のスラッグを作る。日本語だけの見出しでも空にならないよう保険を入れる。</summary>
public static partial class Slugger
{
    public static string ToSlug(string? input, int maxLength = 80)
    {
        if (string.IsNullOrWhiteSpace(input)) return Fallback();

        var normalized = input.Normalize(NormalizationForm.FormKD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsAsciiLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            else if (c is ' ' or '-' or '_' or '/' or '.') sb.Append('-');
            else if (c > 127) sb.Append('-');   // 日本語などは区切りに寄せる
        }

        var slug = MultiDash().Replace(sb.ToString(), "-").Trim('-');
        if (slug.Length > maxLength) slug = slug[..maxLength].Trim('-');
        return string.IsNullOrEmpty(slug) ? Fallback() : slug;
    }

    /// <summary>ASCIIが残らなかったときの代替(重複しにくい短い識別子)。</summary>
    private static string Fallback() => "p-" + TokenGenerator.Random(8).ToLowerInvariant();

    [GeneratedRegex("-{2,}")]
    private static partial Regex MultiDash();
}
