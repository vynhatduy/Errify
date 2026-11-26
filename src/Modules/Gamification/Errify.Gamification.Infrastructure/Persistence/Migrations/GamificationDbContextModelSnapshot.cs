using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Errify.Gamification.Infrastructure.Persistence.Migrations;

[DbContext(typeof(GamificationDbContext))]
public sealed class GamificationDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDefaultSchema("gamification")
            .HasAnnotation("ProductVersion", "8.0.11");

        modelBuilder.Entity("Errify.Gamification.Domain.Entities.GamificationProfile", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("created_at_utc");
            b.Property<int>("CurrentStreak").HasColumnType("integer").HasColumnName("current_streak");
            b.Property<int>("HighestStreak").HasColumnType("integer").HasColumnName("highest_streak");
            b.Property<DateTimeOffset?>("LastActiveDateUtc").HasColumnType("timestamp with time zone").HasColumnName("last_active_date_utc");
            b.Property<int>("TotalXp").HasColumnType("integer").HasColumnName("total_xp");
            b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("updated_at_utc");
            b.Property<Guid>("UserId").HasColumnType("uuid").HasColumnName("user_id");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid");

            b.HasKey("Id");
            b.HasIndex("UserId").IsUnique().HasDatabaseName("ux_gamification_profiles_user_id");
            b.ToTable("gamification_profiles", "gamification");
        });
    }
}
