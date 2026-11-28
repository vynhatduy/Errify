using Errify.UserProfile.Domain.Entities;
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

    public DbSet<DonationSettings> DonationSettings => Set<DonationSettings>();

    public DbSet<DonationRecord> DonationRecords => Set<DonationRecord>();

    public DbSet<UserFeedback> UserFeedbacks => Set<UserFeedback>();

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

        modelBuilder.Entity<DonationSettings>(builder =>
        {
            builder.ToTable("donation_settings");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.IsEnabled).HasColumnName("is_enabled").IsRequired();
            builder.Property(static x => x.BankName).HasColumnName("bank_name").HasMaxLength(128).IsRequired();
            builder.Property(static x => x.AccountNumber).HasColumnName("account_number").HasMaxLength(64).IsRequired();
            builder.Property(static x => x.AccountHolder).HasColumnName("account_holder").HasMaxLength(128).IsRequired();
            builder.Property(static x => x.QrImageUrl).HasColumnName("qr_image_url").HasColumnType("text").IsRequired();
            builder.Property(static x => x.Message).HasColumnName("message").HasMaxLength(500).IsRequired();
            builder.Property(static x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
            builder.Property(static x => x.UpdatedByUserId).HasColumnName("updated_by_user_id");
            builder.Property<uint>("xmin").IsRowVersion();

            builder.Ignore(static x => x.DomainEvents);
        });

        modelBuilder.Entity<DonationRecord>(builder =>
        {
            builder.ToTable("donation_records");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.DonorName).HasColumnName("donor_name").HasMaxLength(150).IsRequired();
            builder.Property(static x => x.NormalizedDonorKey).HasColumnName("normalized_donor_key").HasMaxLength(150).IsRequired();
            builder.Property(static x => x.TotalAmountVnd).HasColumnName("total_amount_vnd").IsRequired();
            builder.Property(static x => x.DonationCount).HasColumnName("donation_count").IsRequired();
            builder.Property(static x => x.LastNote).HasColumnName("last_note").HasMaxLength(500);
            builder.Property(static x => x.LastDonatedAtUtc).HasColumnName("last_donated_at_utc").IsRequired();
            builder.Property(static x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(static x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
            builder.Property(static x => x.UpdatedByUserId).HasColumnName("updated_by_user_id");

            builder.HasIndex(static x => x.NormalizedDonorKey).IsUnique();
            builder.HasIndex(static x => x.TotalAmountVnd);
            builder.Ignore(static x => x.DomainEvents);
        });

        modelBuilder.Entity<UserFeedback>(builder =>
        {
            builder.ToTable("user_feedbacks");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static x => x.UserDisplayName).HasColumnName("user_display_name").HasMaxLength(150).IsRequired();
            builder.Property(static x => x.UserEmail).HasColumnName("user_email").HasMaxLength(256).IsRequired();
            builder.Property(static x => x.Category).HasColumnName("category").HasConversion<int>().IsRequired();
            builder.Property(static x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
            builder.Property(static x => x.Content).HasColumnName("content").HasMaxLength(4000).IsRequired();
            builder.Property(static x => x.Status).HasColumnName("status").HasConversion<int>().IsRequired();
            builder.Property(static x => x.AdminReply).HasColumnName("admin_reply").HasMaxLength(2000);
            builder.Property(static x => x.HandledByAdminId).HasColumnName("handled_by_admin_id");
            builder.Property(static x => x.HandledAtUtc).HasColumnName("handled_at_utc");
            builder.Property(static x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(static x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();

            builder.HasIndex(static x => x.UserId);
            builder.HasIndex(static x => x.Status);
            builder.HasIndex(static x => x.CreatedAtUtc);
            builder.Ignore(static x => x.DomainEvents);
        });
    }
}
