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

        modelBuilder.Entity("Errify.Gamification.Domain.Entities.CardDefinition", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<int>("Category").HasColumnType("integer").HasColumnName("category");
            b.Property<string>("Code").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)").HasColumnName("code");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("created_at_utc");
            b.Property<string>("Description").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)").HasColumnName("description");
            b.Property<string>("IconKey").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)").HasColumnName("icon_key");
            b.Property<long>("IssuedCount").HasColumnType("bigint").HasColumnName("issued_count");
            b.Property<int>("Rarity").HasColumnType("integer").HasColumnName("rarity");
            b.Property<string>("Title").IsRequired().HasMaxLength(120).HasColumnType("character varying(120)").HasColumnName("title");
            b.Property<string>("UnlockHint").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)").HasColumnName("unlock_hint");
            b.Property<int>("UnlockRuleType").HasColumnType("integer").HasColumnName("unlock_rule_type");
            b.Property<int>("UnlockThreshold").HasColumnType("integer").HasColumnName("unlock_threshold");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid");

            b.HasKey("Id");
            b.HasIndex("Code").IsUnique().HasDatabaseName("ux_card_definitions_code");
            b.ToTable("card_definitions", "gamification");
        });

        modelBuilder.Entity("Errify.Gamification.Domain.Entities.UserCard", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset>("AwardedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("awarded_at_utc");
            b.Property<Guid>("CardDefinitionId").HasColumnType("uuid").HasColumnName("card_definition_id");
            b.Property<DateTimeOffset>("LastAwardedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("last_awarded_at_utc");
            b.Property<bool?>("LastRemembered").HasColumnType("boolean").HasColumnName("last_remembered");
            b.Property<DateTimeOffset?>("LastReviewedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("last_reviewed_at_utc");
            b.Property<DateTimeOffset?>("NextReviewAtUtc").HasColumnType("timestamp with time zone").HasColumnName("next_review_at_utc");
            b.Property<int>("Quantity").ValueGeneratedOnAdd().HasColumnType("integer").HasDefaultValue(1).HasColumnName("quantity");
            b.Property<long>("RecipientNumber").HasColumnType("bigint").HasColumnName("recipient_number");
            b.Property<int>("ReviewCount").ValueGeneratedOnAdd().HasColumnType("integer").HasDefaultValue(0).HasColumnName("review_count");
            b.Property<int>("ReviewIntervalDays").ValueGeneratedOnAdd().HasColumnType("integer").HasDefaultValue(0).HasColumnName("review_interval_days");
            b.Property<Guid>("UserId").HasColumnType("uuid").HasColumnName("user_id");

            b.HasKey("Id");
            b.HasIndex("UserId").HasDatabaseName("ix_user_cards_user_id");
            b.HasIndex("CardDefinitionId", "RecipientNumber").IsUnique().HasDatabaseName("ux_user_cards_card_recipient");
            b.HasIndex("UserId", "CardDefinitionId").IsUnique().HasDatabaseName("ux_user_cards_user_card");
            b.ToTable("user_cards", "gamification");
        });
    }
}
