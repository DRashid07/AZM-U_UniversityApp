using Azmiu.Api.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Azmiu.Api.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Faculty> Faculties => Set<Faculty>();
    public DbSet<StudyGroup> Groups => Set<StudyGroup>();
    public DbSet<Lesson> Lessons => Set<Lesson>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<SiteSetting> SiteSettings => Set<SiteSetting>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.HasOne(u => u.Group)
                .WithMany()
                .HasForeignKey(u => u.GroupId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasOne(t => t.User)
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Faculty>(entity =>
        {
            entity.HasIndex(f => f.Name).IsUnique();
        });

        modelBuilder.Entity<StudyGroup>(entity =>
        {
            entity.HasIndex(g => g.Code).IsUnique();
            entity.HasOne(g => g.Faculty)
                .WithMany(f => f.Groups)
                .HasForeignKey(g => g.FacultyId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Lesson>(entity =>
        {
            entity.HasIndex(l => new { l.GroupId, l.DayOfWeek, l.PairNumber });
            entity.HasOne(l => l.Group)
                .WithMany(g => g.Lessons)
                .HasForeignKey(l => l.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Announcement>(entity =>
        {
            entity.HasIndex(a => new { a.Source, a.CreatedAt });
            entity.HasIndex(a => a.AuthorId);
            entity.HasOne(a => a.Author)
                .WithMany()
                .HasForeignKey(a => a.AuthorId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(a => a.Faculty)
                .WithMany()
                .HasForeignKey(a => a.FacultyId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.HasIndex(m => new { m.ProcessedAt, m.Abandoned, m.NextAttemptAt });
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            // Panel həmişə tarixə görə azalan sıralayır, filtr isə əməliyyat kodu üzrədir.
            entity.HasIndex(a => a.CreatedAt);
            entity.HasIndex(a => new { a.Action, a.CreatedAt });
        });
    }
}
