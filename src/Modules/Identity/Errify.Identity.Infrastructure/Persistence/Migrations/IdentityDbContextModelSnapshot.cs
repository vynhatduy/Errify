using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Errify.Identity.Infrastructure.Persistence.Migrations;

[DbContext(typeof(IdentityDbContext))]
public sealed class IdentityDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDefaultSchema("identity")
            .HasAnnotation("ProductVersion", "8.0.11");

        modelBuilder.Entity("Errify.Identity.Domain.Entities.User", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<string>("Bio").HasMaxLength(300).HasColumnType("character varying(300)").HasColumnName("bio");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("created_at_utc");
            b.Property<string>("DisplayName").HasMaxLength(100).HasColumnType("character varying(100)").HasColumnName("display_name");
            b.Property<string>("Email").IsRequired().HasMaxLength(320).HasColumnType("character varying(320)").HasColumnName("email");
            b.Property<int>("FailedLoginAttempts").HasColumnType("integer").HasColumnName("failed_login_attempts");
            b.Property<bool>("IsEmailVerified").HasColumnType("boolean").HasColumnName("is_email_verified");
            b.Property<DateTimeOffset?>("LockoutEndUtc").HasColumnType("timestamp with time zone").HasColumnName("lockout_end_utc");
            b.Property<string>("NormalizedEmail").IsRequired().HasMaxLength(320).HasColumnType("character varying(320)").HasColumnName("normalized_email");
            b.Property<string>("PasswordHash").IsRequired().HasMaxLength(512).HasColumnType("character varying(512)").HasColumnName("password_hash");
            b.Property<string>("PhoneNumber").HasMaxLength(32).HasColumnType("character varying(32)").HasColumnName("phone_number");
            b.Property<string>("Role").IsRequired().ValueGeneratedOnAdd().HasMaxLength(32).HasDefaultValue("Learner").HasColumnType("character varying(32)").HasColumnName("role");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid").HasColumnName("xmin");
            b.HasKey("Id");
            b.HasIndex("NormalizedEmail").IsUnique().HasDatabaseName("ux_identity_users_normalized_email");
            b.ToTable("identity_users", "identity");
        });

        modelBuilder.Entity("Errify.Identity.Domain.Entities.EmailVerificationToken", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("created_at_utc");
            b.Property<DateTimeOffset>("ExpiresAtUtc").HasColumnType("timestamp with time zone").HasColumnName("expires_at_utc");
            b.Property<string>("TokenHash").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("token_hash");
            b.Property<DateTimeOffset?>("UsedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("used_at_utc");
            b.Property<Guid>("UserId").HasColumnType("uuid").HasColumnName("user_id");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid").HasColumnName("xmin");
            b.HasKey("Id");
            b.HasIndex("UserId", "TokenHash").IsUnique().HasDatabaseName("ux_identity_email_verification_tokens_user_token");
            b.ToTable("identity_email_verification_tokens", "identity");
        });

        modelBuilder.Entity("Errify.Identity.Domain.Entities.RefreshToken", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("created_at_utc");
            b.Property<DateTimeOffset>("ExpiresAtUtc").HasColumnType("timestamp with time zone").HasColumnName("expires_at_utc");
            b.Property<Guid?>("ReplacedByTokenId").HasColumnType("uuid").HasColumnName("replaced_by_token_id");
            b.Property<string>("RevocationReason").HasMaxLength(200).HasColumnType("character varying(200)").HasColumnName("revocation_reason");
            b.Property<DateTimeOffset?>("RevokedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("revoked_at_utc");
            b.Property<Guid>("TokenFamilyId").HasColumnType("uuid").HasColumnName("token_family_id");
            b.Property<string>("TokenHash").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("token_hash");
            b.Property<Guid>("UserId").HasColumnType("uuid").HasColumnName("user_id");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid").HasColumnName("xmin");
            b.HasKey("Id");
            b.HasIndex("TokenFamilyId").HasDatabaseName("ix_identity_refresh_tokens_token_family_id");
            b.HasIndex("TokenHash").IsUnique().HasDatabaseName("ux_identity_refresh_tokens_token_hash");
            b.HasIndex("UserId").HasDatabaseName("ix_identity_refresh_tokens_user_id");
            b.ToTable("identity_refresh_tokens", "identity");
        });

        modelBuilder.Entity("Errify.Identity.Domain.Entities.IdentityAuthSettings", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<bool>("RequireEmailVerification").HasColumnType("boolean").HasColumnName("require_email_verification");
            b.Property<string>("SmtpFromEmail").IsRequired().HasMaxLength(320).HasColumnType("character varying(320)").HasColumnName("smtp_from_email");
            b.Property<string>("SmtpFromName").IsRequired().HasMaxLength(120).HasColumnType("character varying(120)").HasColumnName("smtp_from_name");
            b.Property<string>("SmtpHost").IsRequired().HasMaxLength(255).HasColumnType("character varying(255)").HasColumnName("smtp_host");
            b.Property<string>("SmtpPasswordEncrypted").HasMaxLength(2048).HasColumnType("character varying(2048)").HasColumnName("smtp_password_encrypted");
            b.Property<int>("SmtpPort").HasColumnType("integer").HasColumnName("smtp_port");
            b.Property<bool>("SmtpUseSsl").HasColumnType("boolean").HasColumnName("smtp_use_ssl");
            b.Property<string>("SmtpUsername").IsRequired().HasMaxLength(255).HasColumnType("character varying(255)").HasColumnName("smtp_username");
            b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("updated_at_utc");
            b.Property<Guid?>("UpdatedByUserId").HasColumnType("uuid").HasColumnName("updated_by_user_id");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid").HasColumnName("xmin");
            b.HasKey("Id");
            b.ToTable("identity_auth_settings", "identity");
        });

        modelBuilder.Entity("Errify.Identity.Domain.Entities.PasswordResetToken", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("created_at_utc");
            b.Property<DateTimeOffset>("ExpiresAtUtc").HasColumnType("timestamp with time zone").HasColumnName("expires_at_utc");
            b.Property<string>("TokenHash").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("token_hash");
            b.Property<DateTimeOffset?>("UsedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("used_at_utc");
            b.Property<Guid>("UserId").HasColumnType("uuid").HasColumnName("user_id");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid").HasColumnName("xmin");
            b.HasKey("Id");
            b.HasIndex("TokenHash").IsUnique().HasDatabaseName("ux_identity_password_reset_tokens_token_hash");
            b.HasIndex("UserId").HasDatabaseName("ix_identity_password_reset_tokens_user_id");
            b.ToTable("identity_password_reset_tokens", "identity");
        });
    }
}
