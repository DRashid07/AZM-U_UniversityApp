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
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CourseMaterial> CourseMaterials => Set<CourseMaterial>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AnnouncementReport> AnnouncementReports => Set<AnnouncementReport>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<GroupChangeRequest> GroupChangeRequests => Set<GroupChangeRequest>();

    // Ana səhifənin admin paneldən dəyişən məzmunu (mətnlər SiteSettings-dədir, «Home:» açarları ilə).
    public DbSet<ServiceCard> ServiceCards => Set<ServiceCard>();
    public DbSet<AboutBlock> AboutBlocks => Set<AboutBlock>();
    public DbSet<Testimonial> Testimonials => Set<Testimonial>();
    public DbSet<FaqItem> FaqItems => Set<FaqItem>();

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

            // Müəllimin öz cədvəli bu indekslə oxunur; hesab silinəndə dərs qalır, sadəcə bağlantı qopur.
            entity.HasIndex(l => l.TeacherId);
            entity.HasOne(l => l.TeacherUser)
                .WithMany()
                .HasForeignKey(l => l.TeacherId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Holiday>(entity =>
        {
            entity.HasIndex(h => h.StartDate);
        });

        modelBuilder.Entity<Announcement>(entity =>
        {
            entity.HasIndex(a => new { a.Source, a.CreatedAt });
            // Kanonik ünvan: slug unikaldır (köhnə sətirlərdə boş ola bilər).
            entity.HasIndex(a => a.Slug).IsUnique();
            entity.HasIndex(a => a.AuthorId);
            entity.HasIndex(a => a.ExpiresAt);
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

        modelBuilder.Entity<Course>(entity =>
        {
            // Bir müəllimin eyni qrupda eyni adlı iki fənni olmur.
            entity.HasIndex(c => new { c.TeacherId, c.GroupId, c.Subject }).IsUnique();
            entity.HasOne(c => c.Teacher)
                .WithMany()
                .HasForeignKey(c => c.TeacherId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(c => c.Group)
                .WithMany()
                .HasForeignKey(c => c.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CourseMaterial>(entity =>
        {
            entity.HasIndex(m => new { m.CourseId, m.CreatedAt });
            entity.HasOne(m => m.Course)
                .WithMany(c => c.Materials)
                .HasForeignKey(m => m.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Assignment>(entity =>
        {
            entity.HasIndex(a => new { a.CourseId, a.DueAt });
            entity.HasOne(a => a.Course)
                .WithMany(c => c.Assignments)
                .HasForeignKey(a => a.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Submission>(entity =>
        {
            // Hər tapşırığa bir tələbədən bir iş: təkrar göndəriş köhnəsini əvəz edir.
            entity.HasIndex(s => new { s.AssignmentId, s.StudentId }).IsUnique();
            entity.HasOne(s => s.Assignment)
                .WithMany(a => a.Submissions)
                .HasForeignKey(s => s.AssignmentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(s => s.Student)
                .WithMany()
                .HasForeignKey(s => s.StudentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            // Admin siyahısı təsdiq gözləyənləri və bloklananları ayrıca süzür.
            entity.HasIndex(u => u.Approval);
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            // Zəng: istifadəçinin ən yeni bildirişləri və oxunmamışların sayı.
            entity.HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt });
            entity.HasOne(n => n.User)
                .WithMany()
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ContactMessage>(entity =>
        {
            entity.HasIndex(m => new { m.Status, m.CreatedAt });
            entity.HasOne(m => m.User)
                .WithMany()
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<AnnouncementReport>(entity =>
        {
            entity.HasIndex(r => new { r.Status, r.CreatedAt });
            entity.HasIndex(r => new { r.ReporterId, r.AnnouncementId }).IsUnique();
            entity.HasOne(r => r.Announcement)
                .WithMany()
                .HasForeignKey(r => r.AnnouncementId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(r => r.Reporter)
                .WithMany()
                .HasForeignKey(r => r.ReporterId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<GroupChangeRequest>(entity =>
        {
            entity.HasIndex(r => new { r.Status, r.CreatedAt });
            entity.HasIndex(r => r.UserId);
            entity.HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(r => r.ToGroup)
                .WithMany()
                .HasForeignKey(r => r.ToGroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            // Panel həmişə tarixə görə azalan sıralayır, filtr isə əməliyyat kodu üzrədir.
            entity.HasIndex(a => a.CreatedAt);
            entity.HasIndex(a => new { a.Action, a.CreatedAt });
        });
    }
}
