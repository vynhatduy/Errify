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
    }
}
