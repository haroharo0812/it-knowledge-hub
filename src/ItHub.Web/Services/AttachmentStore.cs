namespace ItHub.Web.Services;

/// <summary>
/// 添付ファイルの保存先。wwwroot の外(App_Data)に置き、必ずコントローラーの権限判定を通してから配信する。
/// </summary>
public class AttachmentStore
{
    private readonly string _root;

    public AttachmentStore(IWebHostEnvironment env, IConfiguration config)
    {
        _root = config["Storage:AttachmentPath"] is { Length: > 0 } p
            ? Path.GetFullPath(p, env.ContentRootPath)
            : Path.Combine(env.ContentRootPath, "App_Data", "attachments");
        Directory.CreateDirectory(_root);
    }

    public static readonly string[] AllowedExtensions =
        [".pdf", ".png", ".jpg", ".jpeg", ".gif", ".webp", ".txt", ".md", ".csv",
         ".xlsx", ".xls", ".docx", ".doc", ".pptx", ".ppt", ".zip", ".log", ".json"];

    public const long MaxBytes = 20L * 1024 * 1024;

    public static bool IsAllowed(string fileName, long size) =>
        size > 0 && size <= MaxBytes
        && AllowedExtensions.Contains(Path.GetExtension(fileName).ToLowerInvariant());

    public async Task<string> SaveAsync(Stream stream, string originalName, CancellationToken ct = default)
    {
        var stored = $"{Guid.NewGuid():N}{Path.GetExtension(originalName).ToLowerInvariant()}";
        var path = Path.Combine(_root, stored);
        await using var fs = File.Create(path);
        await stream.CopyToAsync(fs, ct);
        return stored;
    }

    public string PathOf(string storedName)
    {
        // 保存名は GUID + 拡張子のみを許し、パス操作の混入を防ぐ
        var safe = Path.GetFileName(storedName);
        return Path.Combine(_root, safe);
    }

    public bool Exists(string storedName) => File.Exists(PathOf(storedName));

    public void Delete(string storedName)
    {
        var path = PathOf(storedName);
        if (File.Exists(path)) File.Delete(path);
    }
}
