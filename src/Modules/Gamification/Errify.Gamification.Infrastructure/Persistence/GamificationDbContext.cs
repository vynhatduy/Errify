using Errify.Gamification.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.Gamification.Infrastructure.Persistence;

public sealed class GamificationDbContext : DbContext
{
    public const string Schema = "gamification";

    public GamificationDbContext(DbContextOptions<GamificationDbContext> options)
        : base(options)
    {
    }

    public DbSet<GamificationProfile> GamificationProfiles => Set<GamificationProfile>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<GamificationProfile>(builder =>
        {
            builder.ToTable("gamification_profiles");
            builder.HasKey(static p => p.Id);

            builder.Property(static p => p.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static p => p.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static p => p.TotalXp).HasColumnName("total_xp").IsRequired();
            builder.Property(static p => p.CurrentStreak).HasColumnName("current_streak").IsRequired();
            builder.Property(static p => p.HighestStreak).HasColumnName("highest_streak").IsRequired();
            builder.Property(static p => p.LastActiveDateUtc).HasColumnName("last_active_date_utc");
            builder.Property(static p => p.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(static p => p.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
            builder.Property<uint>("xmin").IsRowVersion();

            builder.Ignore(static p => p.DomainEvents);

            builder.HasIndex(static p => p.UserId)
                .IsUnique()
                .HasDatabaseName("ux_gamification_profiles_user_id");
        });
    }
}
