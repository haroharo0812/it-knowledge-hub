using ItHub.Web.Data;
using ItHub.Web.Models;

namespace ItHub.Web.Services;

/// <summary>公開範囲の切り替えなど、後から説明が必要になる操作を記録する。</summary>
public class AuditService(AppDbContext db)
{
    public async Task WriteAsync(string? actorName, string action, string entityType,
        string? entityId, string? detail, CancellationToken ct = default)
    {
        db.AuditLogs.Add(new AuditLog
        {
            ActorName = actorName,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Detail = detail,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(ct);
    }
}
