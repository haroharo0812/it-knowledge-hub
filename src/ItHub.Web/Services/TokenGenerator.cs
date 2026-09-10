using System.Security.Cryptography;
using System.Text;

namespace ItHub.Web.Services;

/// <summary>共有トークンと照会キーの生成・照合。</summary>
public static class TokenGenerator
{
    // 紛らわしい文字(0/O/1/I/L)を除いた英数字。電話や紙で伝えても取り違えにくい。
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    /// <summary>URLに埋める共有トークン(既定32文字)。</summary>
    public static string NewShareToken(int length = 32) => Random(length);

    /// <summary>依頼者に渡す照会キー。4文字ずつハイフンで区切って読み上げやすくする。</summary>
    public static string NewAccessKey()
    {
        var raw = Random(16);
        return string.Join('-', Enumerable.Range(0, 4).Select(i => raw.Substring(i * 4, 4)));
    }

    public static string Random(int length)
    {
        var chars = new char[length];
        Span<byte> buf = stackalloc byte[length];
        RandomNumberGenerator.Fill(buf);
        for (var i = 0; i < length; i++) chars[i] = Alphabet[buf[i] % Alphabet.Length];
        return new string(chars);
    }

    /// <summary>照会キーは平文で持たずハッシュだけ保存する。</summary>
    public static string Hash(string value)
    {
        var normalized = Normalize(value);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexStringLower(bytes);
    }

    /// <summary>入力揺れ(小文字・空白・ハイフン)を吸収する。</summary>
    public static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    public static bool Verify(string presentedKey, string storedHash) =>
        !string.IsNullOrWhiteSpace(presentedKey)
        && !string.IsNullOrWhiteSpace(storedHash)
        && VisibilityPolicy.FixedTimeEquals(storedHash, Hash(presentedKey));
}
