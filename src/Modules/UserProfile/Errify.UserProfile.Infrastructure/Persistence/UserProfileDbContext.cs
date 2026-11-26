using Microsoft.EntityFrameworkCore;
using UserProfileEntity = Errify.UserProfile.Domain.Entities.UserProfile;

namespace Errify.UserProfile.Infrastructure.Persistence;

public sealed class UserProfileDbContext : DbContext
{
    public const string Schema = "user_profile";

    public UserProfileDbContext(DbContextOptions<UserProfileDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserProfileEntity> UserProfiles => Set<UserProfileEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<UserProfileEntity>(builder =>
        {
            builder.ToTable("user_profiles");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(static x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();

            builder.Ignore(static x => x.DomainEvents);

            builder.OwnsOne(static x => x.Settings, settings =>
            {
                settings.Property(static s => s.UiLanguage).HasColumnName("ui_language").HasMaxLength(16).IsRequired();
                settings.Property(static s => s.ExplanationLanguage).HasColumnName("explanation_language").HasMaxLength(16).IsRequired();
                settings.Property(static s => s.ToneMode).HasColumnName("tone_mode").HasConversion<int>().IsRequired();
                settings.Property(static s => s.DifficultyPreset).HasColumnName("difficulty_preset").HasConversion<int>().IsRequired();
                settings.Property(static s => s.TimeZone).HasColumnName("time_zone").HasMaxLength(100).IsRequired();
            });

            builder.OwnsOne(static x => x.PrivacySettings, privacy =>
            {
                privacy.Property(static p => p.ProfilePublic).HasColumnName("profile_public").IsRequired();
                privacy.Property(static p => p.ShowFavoriteMistakes).HasColumnName("show_favorite_mistakes").IsRequired();
                privacy.Property(static p => p.ShowTitles).HasColumnName("show_titles").IsRequired();
                privacy.Property(static p => p.LeaderboardOptIn).HasColumnName("leaderboard_opt_in").IsRequired();
            });
        });
    }
}
