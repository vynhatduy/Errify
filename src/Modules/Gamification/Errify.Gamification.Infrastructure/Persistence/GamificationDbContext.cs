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

    public DbSet<CardDefinition> CardDefinitions => Set<CardDefinition>();

    public DbSet<UserCard> UserCards => Set<UserCard>();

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

        modelBuilder.Entity<CardDefinition>(builder =>
        {
            builder.ToTable("card_definitions");
            builder.HasKey(static c => c.Id);

            builder.Property(static c => c.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static c => c.Code).HasColumnName("code").HasMaxLength(64).IsRequired();
            builder.Property(static c => c.Title).HasColumnName("title").HasMaxLength(120).IsRequired();
            builder.Property(static c => c.Description).HasColumnName("description").HasMaxLength(500).IsRequired();
            builder.Property(static c => c.Category).HasColumnName("category").HasConversion<int>().IsRequired();
            builder.Property(static c => c.Rarity).HasColumnName("rarity").HasConversion<int>().IsRequired();
            builder.Property(static c => c.IconKey).HasColumnName("icon_key").HasMaxLength(40).IsRequired();
            builder.Property(static c => c.UnlockRuleType).HasColumnName("unlock_rule_type").HasConversion<int>().IsRequired();
            builder.Property(static c => c.UnlockThreshold).HasColumnName("unlock_threshold").IsRequired();
            builder.Property(static c => c.UnlockHint).HasColumnName("unlock_hint").HasMaxLength(200).IsRequired();
            builder.Property(static c => c.IssuedCount).HasColumnName("issued_count").IsRequired();
            builder.Property(static c => c.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(static c => c.RelatedErrorPatternCode).HasColumnName("related_error_pattern_code").HasMaxLength(100);
            builder.Property(static c => c.KnowledgeSummary).HasColumnName("knowledge_summary").HasMaxLength(1000);
            builder.Property(static c => c.ExampleIncorrect).HasColumnName("example_incorrect").HasMaxLength(300);
            builder.Property(static c => c.ExampleCorrect).HasColumnName("example_correct").HasMaxLength(300);
            builder.Property(static c => c.StudyTipVi).HasColumnName("study_tip_vi").HasMaxLength(400);
            builder.Property<uint>("xmin").IsRowVersion();

            builder.Ignore(static c => c.DomainEvents);

            builder.HasIndex(static c => c.Code)
                .IsUnique()
                .HasDatabaseName("ux_card_definitions_code");

            builder.HasIndex(static c => c.RelatedErrorPatternCode)
                .HasDatabaseName("ix_card_definitions_related_error_pattern_code");
        });

        modelBuilder.Entity<UserCard>(builder =>
        {
            builder.ToTable("user_cards");
            builder.HasKey(static c => c.Id);

            builder.Property(static c => c.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static c => c.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static c => c.CardDefinitionId).HasColumnName("card_definition_id").IsRequired();
            builder.Property(static c => c.RecipientNumber).HasColumnName("recipient_number").IsRequired();
            builder.Property(static c => c.Quantity).HasColumnName("quantity").HasDefaultValue(1).IsRequired();
            builder.Property(static c => c.AwardedAtUtc).HasColumnName("awarded_at_utc").IsRequired();
            builder.Property(static c => c.LastAwardedAtUtc).HasColumnName("last_awarded_at_utc").IsRequired();
            builder.Property(static c => c.NextReviewAtUtc).HasColumnName("next_review_at_utc");
            builder.Property(static c => c.ReviewIntervalDays).HasColumnName("review_interval_days").HasDefaultValue(0).IsRequired();
            builder.Property(static c => c.ReviewCount).HasColumnName("review_count").HasDefaultValue(0).IsRequired();
            builder.Property(static c => c.LastReviewedAtUtc).HasColumnName("last_reviewed_at_utc");
            builder.Property(static c => c.LastRemembered).HasColumnName("last_remembered");

            builder.HasIndex(static c => new { c.UserId, c.CardDefinitionId })
                .IsUnique()
                .HasDatabaseName("ux_user_cards_user_card");

            builder.HasIndex(static c => new { c.CardDefinitionId, c.RecipientNumber })
                .IsUnique()
                .HasDatabaseName("ux_user_cards_card_recipient");

            builder.HasIndex(static c => c.UserId)
                .HasDatabaseName("ix_user_cards_user_id");

            builder.HasOne<CardDefinition>()
                .WithMany()
                .HasForeignKey(static c => c.CardDefinitionId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
