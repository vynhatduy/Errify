using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Errify.UserProfile.Infrastructure.Persistence.Migrations;

[DbContext(typeof(UserProfileDbContext))]
public sealed class UserProfileDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDefaultSchema("user_profile")
            .HasAnnotation("ProductVersion", "8.0.11");

        modelBuilder.Entity("Errify.UserProfile.Domain.Entities.UserProfile", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("created_at_utc");
            b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("updated_at_utc");
            b.HasKey("Id");
            b.ToTable("user_profiles", "user_profile");

            b.OwnsOne("Errify.UserProfile.Domain.ValueObjects.UserSettings", "Settings", b1 =>
            {
                b1.Property<Guid>("UserProfileId").HasColumnType("uuid").HasColumnName("id");
                b1.Property<int>("DifficultyPreset").HasColumnType("integer").HasColumnName("difficulty_preset");
                b1.Property<string>("ExplanationLanguage").IsRequired().HasMaxLength(16).HasColumnType("character varying(16)").HasColumnName("explanation_language");
                b1.Property<string>("TimeZone").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)").HasColumnName("time_zone");
                b1.Property<int>("ToneMode").HasColumnType("integer").HasColumnName("tone_mode");
                b1.Property<string>("UiLanguage").IsRequired().HasMaxLength(16).HasColumnType("character varying(16)").HasColumnName("ui_language");
                b1.HasKey("UserProfileId");
                b1.ToTable("user_profiles", "user_profile");
                b1.WithOwner().HasForeignKey("UserProfileId");
            });

            b.OwnsOne("Errify.UserProfile.Domain.ValueObjects.UserPrivacySettings", "PrivacySettings", b1 =>
            {
                b1.Property<Guid>("UserProfileId").HasColumnType("uuid").HasColumnName("id");
                b1.Property<bool>("LeaderboardOptIn").HasColumnType("boolean").HasColumnName("leaderboard_opt_in");
                b1.Property<bool>("ProfilePublic").HasColumnType("boolean").HasColumnName("profile_public");
                b1.Property<bool>("ShowFavoriteMistakes").HasColumnType("boolean").HasColumnName("show_favorite_mistakes");
                b1.Property<bool>("ShowTitles").HasColumnType("boolean").HasColumnName("show_titles");
                b1.HasKey("UserProfileId");
                b1.ToTable("user_profiles", "user_profile");
                b1.WithOwner().HasForeignKey("UserProfileId");
            });

            b.Navigation("PrivacySettings").IsRequired();
            b.Navigation("Settings").IsRequired();
        });

        modelBuilder.Entity("Errify.UserProfile.Domain.Entities.DonationSettings", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<string>("AccountHolder").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("account_holder");
            b.Property<string>("AccountNumber").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)").HasColumnName("account_number");
            b.Property<string>("BankName").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("bank_name");
            b.Property<bool>("IsEnabled").HasColumnType("boolean").HasColumnName("is_enabled");
            b.Property<string>("Message").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)").HasColumnName("message");
            b.Property<string>("QrImageUrl").IsRequired().HasColumnType("text").HasColumnName("qr_image_url");
            b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("updated_at_utc");
            b.Property<Guid?>("UpdatedByUserId").HasColumnType("uuid").HasColumnName("updated_by_user_id");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid").HasColumnName("xmin");
            b.HasKey("Id");
            b.ToTable("donation_settings", "user_profile");
        });
    }
}
