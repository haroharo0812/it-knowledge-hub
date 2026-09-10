namespace ItHub.Web.Services;

/// <summary>
/// 表示用の書式。日時は UTC で保存し、表示のときだけローカル時刻へ直す。
/// </summary>
public static class Fmt
{
    public static string Date(DateTime utc) => ToLocal(utc).ToString("yyyy/MM/dd");

    public static string DateTime(DateTime utc) => ToLocal(utc).ToString("yyyy/MM/dd HH:mm");

    public static string Date(DateTime? utc) => utc is null ? "—" : Date(utc.Value);

    public static string DateTime(DateTime? utc) => utc is null ? "—" : DateTime(utc.Value);

    /// <summary>「3日前」のような相対表記。一覧の見出し脇に使う。</summary>
    public static string Relative(DateTime utc)
    {
        var span = System.DateTime.UtcNow - System.DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        if (span.TotalMinutes < 1) return "たった今";
        if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes}分前";
        if (span.TotalHours < 24) return $"{(int)span.TotalHours}時間前";
        if (span.TotalDays < 31) return $"{(int)span.TotalDays}日前";
        if (span.TotalDays < 365) return $"{(int)(span.TotalDays / 30)}か月前";
        return $"{(int)(span.TotalDays / 365)}年前";
    }

    public static string Bytes(long size) => size switch
    {
        < 1024 => $"{size} B",
        < 1024 * 1024 => $"{size / 1024.0:0.#} KB",
        _ => $"{size / 1024.0 / 1024.0:0.#} MB",
    };

    private static System.DateTime ToLocal(System.DateTime utc) =>
        System.DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
}
