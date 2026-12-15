using Errify.Analytics.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.Analytics.Infrastructure.Persistence;

public sealed class AnalyticsDbContext : DbContext
{
    public const string Schema = "analytics";

    public AnalyticsDbContext(DbContextOptions<AnalyticsDbContext> options)
        : base(options)
    {
    }

    public DbSet<VisitorDaily> VisitorDaily => Set<VisitorDaily>();

    public DbSet<AccessTraceLog> AccessTraceLogs => Set<AccessTraceLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<VisitorDaily>(builder =>
        {
            builder.ToTable("visitor_daily");
            builder.HasKey(static x => new { x.Day, x.VisitorId });

            builder.Property(static x => x.Day).HasColumnName("day").IsRequired();
            builder.Property(static x => x.VisitorId).HasColumnName("visitor_id").IsRequired();
            builder.Property(static x => x.PageViews).HasColumnName("page_views").IsRequired();
            builder.Property(static x => x.IsAuthenticated).HasColumnName("is_authenticated").IsRequired();
            builder.Property(static x => x.FirstSeenUtc).HasColumnName("first_seen_utc").IsRequired();
            builder.Property(static x => x.LastSeenUtc).HasColumnName("last_seen_utc").IsRequired();
        });

        modelBuilder.Entity<AccessTraceLog>(builder =>
        {
            builder.ToTable("access_trace_logs");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.VisitorId).HasColumnName("visitor_id").IsRequired();
            builder.Property(static x => x.UserId).HasColumnName("user_id");
            builder.Property(static x => x.UserEmail).HasColumnName("user_email").HasMaxLength(AccessTraceLog.MaxEmailLength);
            builder.Property(static x => x.IsAuthenticated).HasColumnName("is_authenticated").IsRequired();
            builder.Property(static x => x.IpAddress).HasColumnName("ip_address").HasMaxLength(64);
            builder.Property(static x => x.UserAgent).HasColumnName("user_agent").HasMaxLength(512);
            builder.Property(static x => x.Browser).HasColumnName("browser").HasMaxLength(64).IsRequired();
            builder.Property(static x => x.OperatingSystem).HasColumnName("operating_system").HasMaxLength(64).IsRequired();
            builder.Property(static x => x.DeviceType).HasColumnName("device_type").HasMaxLength(32).IsRequired();
            builder.Property(static x => x.Path).HasColumnName("path").HasMaxLength(AccessTraceLog.MaxPathLength).IsRequired();
            builder.Property(static x => x.OccurredAtUtc).HasColumnName("occurred_at_utc").IsRequired();

            builder.HasIndex(static x => x.OccurredAtUtc)
                .HasDatabaseName("ix_analytics_access_trace_logs_occurred_at");
            builder.HasIndex(static x => x.IpAddress)
                .HasDatabaseName("ix_analytics_access_trace_logs_ip");
            builder.HasIndex(static x => x.UserId)
                .HasDatabaseName("ix_analytics_access_trace_logs_user_id");
        });
    }
}
