using Errify.Notifications.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.Notifications.Infrastructure.Persistence;

public sealed class NotificationDbContext : DbContext
{
    public const string Schema = "notifications";

    public NotificationDbContext(DbContextOptions<NotificationDbContext> options)
        : base(options)
    {
    }

    public DbSet<NotificationRecord> NotificationRecords => Set<NotificationRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<NotificationRecord>(builder =>
        {
            builder.ToTable("notification_records");
            builder.HasKey(static n => n.Id);

            builder.Property(static n => n.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static n => n.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static n => n.Title).HasColumnName("title").HasMaxLength(NotificationRecord.MaxTitleLength).IsRequired();
            builder.Property(static n => n.Message).HasColumnName("message").HasMaxLength(NotificationRecord.MaxMessageLength).IsRequired();
            builder.Property(static n => n.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(32).IsRequired();
            builder.Property(static n => n.IsRead).HasColumnName("is_read").IsRequired();
            builder.Property(static n => n.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(static n => n.ReadAtUtc).HasColumnName("read_at_utc");
            builder.Property<uint>("xmin").IsRowVersion();

            builder.Ignore(static n => n.DomainEvents);

            builder.HasIndex(static n => new { n.UserId, n.CreatedAtUtc })
                .HasDatabaseName("ix_notification_records_user_id_created_at_utc");
        });
    }
}
