using ItHub.Web.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<ArticleTag> ArticleTags => Set<ArticleTag>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();
    public DbSet<TicketEvent> TicketEvents => Set<TicketEvent>();
    public DbSet<TicketAttachment> TicketAttachments => Set<TicketAttachment>();
    public DbSet<TicketSequence> TicketSequences => Set<TicketSequence>();
    public DbSet<ServiceOffering> ServiceOfferings => Set<ServiceOffering>();
    public DbSet<WorkItem> WorkItems => Set<WorkItem>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<SiteSetting> SiteSettings => Set<SiteSetting>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<Article>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => x.ShareToken);
            e.HasIndex(x => new { x.Status, x.Visibility, x.PublishedAt });
            e.HasOne(x => x.Category).WithMany(c => c.Articles)
                .HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Author).WithMany()
                .HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Category>(e => e.HasIndex(x => x.Slug).IsUnique());
        b.Entity<Tag>(e => e.HasIndex(x => x.Slug).IsUnique());

        b.Entity<ArticleTag>(e =>
        {
            e.HasKey(x => new { x.ArticleId, x.TagId });
            e.HasOne(x => x.Article).WithMany(a => a.ArticleTags)
                .HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Tag).WithMany(t => t.ArticleTags)
                .HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Ticket>(e =>
        {
            e.HasIndex(x => x.TicketNo).IsUnique();
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.HasIndex(x => x.RequesterEmail);
            // 同じ表(AspNetUsers)への外部キーが2本あるため、両方を SET NULL にすると
            // SQL Server が「複数のカスケード パス」として拒否する。利用者は削除せず
            // 無効化して運用するため、どちらも NO ACTION にしておく。
            e.HasOne(x => x.Assignee).WithMany()
                .HasForeignKey(x => x.AssigneeId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.OwnerUser).WithMany()
                .HasForeignKey(x => x.OwnerUserId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<TicketComment>(e =>
        {
            e.HasIndex(x => new { x.TicketId, x.CreatedAt });
            e.HasOne(x => x.Ticket).WithMany(t => t.Comments)
                .HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<TicketEvent>(e =>
        {
            e.HasIndex(x => new { x.TicketId, x.CreatedAt });
            e.HasOne(x => x.Ticket).WithMany(t => t.Events)
                .HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<TicketAttachment>(e =>
            e.HasOne(x => x.Ticket).WithMany(t => t.Attachments)
                .HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade));

        b.Entity<TicketSequence>(e => e.HasKey(x => x.YearMonth));
        b.Entity<SiteSetting>(e => e.HasKey(x => x.Key));
        b.Entity<AuditLog>(e => e.HasIndex(x => x.CreatedAt));

        // 一覧・検索の並び替えに使う既定ソート順を安定させるためのインデックス
        b.Entity<ServiceOffering>(e => e.HasIndex(x => x.SortOrder));
        b.Entity<WorkItem>(e => e.HasIndex(x => new { x.Visibility, x.SortOrder }));
        b.Entity<Skill>(e => e.HasIndex(x => x.SortOrder));
    }

    public override int SaveChanges()
    {
        Touch();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        Touch();
        return base.SaveChangesAsync(cancellationToken);
    }

    /// <summary>更新日時を自動で打つ。手で設定した値は上書きしない前提の単純実装。</summary>
    private void Touch()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;
            switch (entry.Entity)
            {
                case Article a: a.UpdatedAt = now; break;
                case Ticket t: t.UpdatedAt = now; break;
                case SiteSetting s: s.UpdatedAt = now; break;
            }
        }
    }
}
