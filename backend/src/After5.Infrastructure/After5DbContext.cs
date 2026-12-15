using After5.Domain;
using Microsoft.EntityFrameworkCore;
namespace After5.Infrastructure;

public class After5DbContext(DbContextOptions<After5DbContext> options) : DbContext(options)
{
    public DbSet<NativeGoogleChallenge> NativeGoogleChallenges => Set<NativeGoogleChallenge>();
    public DbSet<ReviewCredential> ReviewCredentials => Set<ReviewCredential>();
    public DbSet<PlatformSetting> Settings => Set<PlatformSetting>();
    public DbSet<User> Users => Set<User>(); public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>(); public DbSet<Child> Children => Set<Child>();
    public DbSet<TutorProfile> Tutors => Set<TutorProfile>(); public DbSet<TutorDocument> Documents => Set<TutorDocument>(); public DbSet<LessonRequest> Requests => Set<LessonRequest>();
    public DbSet<Message> Messages => Set<Message>(); public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>(); public DbSet<OutboxEvent> Outbox => Set<OutboxEvent>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<NativeGoogleChallenge>().HasIndex(c => c.ExpiresAt);
        b.Entity<NativeGoogleChallenge>().Property(c => c.Nonce).HasMaxLength(64);
        b.Entity<NativeGoogleChallenge>().Property(c => c.CodeChallenge).HasMaxLength(64);
        b.Entity<ReviewCredential>().HasKey(c => c.UserId);
        b.Entity<ReviewCredential>().HasIndex(c => c.Username).IsUnique();
        b.Entity<ReviewCredential>().Property(c => c.Username).HasMaxLength(100);
        b.Entity<ReviewCredential>().Property(c => c.PasswordHash).HasMaxLength(256);
        b.Entity<ReviewCredential>().HasOne<User>().WithOne().HasForeignKey<ReviewCredential>(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<PlatformSetting>().HasKey(s => s.Key); b.Entity<PlatformSetting>().Property(s => s.Version).IsConcurrencyToken(); b.Entity<User>().Property(u => u.AuthVersion).IsConcurrencyToken();
        b.Entity<User>().HasIndex(u => u.GoogleSubject).IsUnique(); b.Entity<User>().Property(u => u.GoogleSubject).HasMaxLength(255); b.Entity<User>().Property(u => u.Email).HasMaxLength(320); b.Entity<User>().HasIndex(u => u.Phone).IsUnique(); b.Entity<User>().Property(u => u.Phone).HasMaxLength(16); b.Entity<User>().Property(u => u.Name).HasMaxLength(100);
        b.Entity<TutorProfile>().HasIndex(t => t.UserId).IsUnique(); b.Entity<TutorProfile>().HasIndex(t => new { t.City, t.Status, t.Locality }); b.Entity<TutorProfile>().HasOne<User>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Child>().HasOne<User>().WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<TutorDocument>().HasIndex(d => d.BlobName).IsUnique(); b.Entity<TutorDocument>().HasOne<TutorProfile>().WithMany().HasForeignKey(d => d.TutorId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<LessonRequest>().HasIndex(r => new { r.ParentId, r.TutorId, r.ChildId, r.Slot }).IsUnique(); b.Entity<LessonRequest>().Property(r => r.Status).IsConcurrencyToken();
        b.Entity<LessonRequest>().HasOne<Child>().WithMany().HasForeignKey(r => r.ChildId).OnDelete(DeleteBehavior.Restrict); b.Entity<LessonRequest>().HasOne<TutorProfile>().WithMany().HasForeignKey(r => r.TutorId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Message>().HasIndex(m => new { m.RequestId, m.CreatedAt }); b.Entity<Message>().HasOne<LessonRequest>().WithMany().HasForeignKey(m => m.RequestId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<OtpChallenge>().HasIndex(c => new { c.Phone, c.CreatedAt }); b.Entity<OutboxEvent>().HasIndex(e => e.PublishedAt);
        foreach (var entity in b.Model.GetEntityTypes()) foreach (var property in entity.GetProperties().Where(p => p.ClrType == typeof(DateTimeOffset))) property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.DateTimeOffsetToBinaryConverter());
    }
}
