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
            builder.Property<uint>("xmin").IsRowVersion();

            builder.Ignore(static c => c.DomainEvents);

            builder.HasIndex(static c => c.Code)
                .IsUnique()
                .HasDatabaseName("ux_card_definitions_code");
        });

        modelBuilder.Entity<UserCard>(builder =>
        {
            builder.ToTable("user_cards");
            builder.HasKey(static c => c.Id);

            builder.Property(static c => c.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static c => c.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static c => c.CardDefinitionId).HasColumnName("card_definition_id").IsRequired();
            builder.Property(static c => c.RecipientNumber).HasColumnName("recipient_number").IsRequired();
            builder.Property(static c => c.AwardedAtUtc).HasColumnName("awarded_at_utc").IsRequired();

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
