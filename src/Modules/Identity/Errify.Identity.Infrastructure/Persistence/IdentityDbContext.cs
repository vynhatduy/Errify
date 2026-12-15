using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Errify.Identity.Infrastructure.Persistence;

public sealed class IdentityDbContext : DbContext
{
    public const string Schema = "identity";

    public IdentityDbContext(DbContextOptions<IdentityDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public DbSet<EmailVerificationToken> EmailVerificationTokens => Set<EmailVerificationToken>();

    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

    public DbSet<IdentityAuthSettings> AuthSettings => Set<IdentityAuthSettings>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<User>(builder =>
        {
            builder.ToTable("identity_users");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.Email).HasColumnName("email").HasMaxLength(320).IsRequired();
            builder.Property(static x => x.NormalizedEmail).HasColumnName("normalized_email").HasMaxLength(320).IsRequired();
            builder.Property(static x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(512).IsRequired();
            builder.Property(static x => x.Role).HasColumnName("role").HasMaxLength(32).HasDefaultValue(UserRoles.Learner).IsRequired();
            builder.Property(static x => x.DisplayName).HasColumnName("display_name").HasMaxLength(100);
            builder.Property(static x => x.Bio).HasColumnName("bio").HasMaxLength(300);
            builder.Property(static x => x.PhoneNumber).HasColumnName("phone_number").HasMaxLength(32);
            builder.Property(static x => x.IsEmailVerified).HasColumnName("is_email_verified").IsRequired();
            builder.Property(static x => x.FailedLoginAttempts).HasColumnName("failed_login_attempts").IsRequired();
            builder.Property(static x => x.LockoutEndUtc).HasColumnName("lockout_end_utc");
            builder.Property(static x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property<uint>("xmin").IsRowVersion();

            builder.Ignore(static x => x.DomainEvents);

            builder.HasIndex(static x => x.NormalizedEmail)
                .IsUnique()
                .HasDatabaseName("ux_identity_users_normalized_email");
        });

        modelBuilder.Entity<RefreshToken>(builder =>
        {
            builder.ToTable("identity_refresh_tokens");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static x => x.TokenFamilyId).HasColumnName("token_family_id").IsRequired();
            builder.Property(static x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
            builder.Property(static x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(static x => x.ExpiresAtUtc).HasColumnName("expires_at_utc").IsRequired();
            builder.Property(static x => x.RevokedAtUtc).HasColumnName("revoked_at_utc");
            builder.Property(static x => x.ReplacedByTokenId).HasColumnName("replaced_by_token_id");
            builder.Property(static x => x.RevocationReason).HasColumnName("revocation_reason").HasMaxLength(200);
            builder.Property<uint>("xmin").IsRowVersion();

            builder.HasIndex(static x => x.TokenHash)
                .IsUnique()
                .HasDatabaseName("ux_identity_refresh_tokens_token_hash");
            builder.HasIndex(static x => x.TokenFamilyId)
                .HasDatabaseName("ix_identity_refresh_tokens_token_family_id");
            builder.HasIndex(static x => x.UserId)
                .HasDatabaseName("ix_identity_refresh_tokens_user_id");

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(static x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserSession>(builder =>
        {
            builder.ToTable("identity_user_sessions");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static x => x.LoginIpAddress).HasColumnName("login_ip_address").HasMaxLength(64);
            builder.Property(static x => x.LastIpAddress).HasColumnName("last_ip_address").HasMaxLength(64);
            builder.Property(static x => x.UserAgent).HasColumnName("user_agent").HasMaxLength(512);
            builder.Property(static x => x.Browser).HasColumnName("browser").HasMaxLength(64).IsRequired();
            builder.Property(static x => x.OperatingSystem).HasColumnName("operating_system").HasMaxLength(64).IsRequired();
            builder.Property(static x => x.DeviceType).HasColumnName("device_type").HasMaxLength(32).IsRequired();
            builder.Property(static x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(static x => x.LastSeenAtUtc).HasColumnName("last_seen_at_utc").IsRequired();
            builder.Property(static x => x.ExpiresAtUtc).HasColumnName("expires_at_utc").IsRequired();
            builder.Property(static x => x.RevokedAtUtc).HasColumnName("revoked_at_utc");
            builder.Property(static x => x.RevocationReason).HasColumnName("revocation_reason").HasMaxLength(200);
            builder.Property<uint>("xmin").IsRowVersion();

            builder.HasIndex(static x => new { x.UserId, x.LastSeenAtUtc })
                .HasDatabaseName("ix_identity_user_sessions_user_last_seen");
            builder.HasIndex(static x => x.ExpiresAtUtc)
                .HasDatabaseName("ix_identity_user_sessions_expires_at");

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(static x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PasswordResetToken>(builder =>
        {
            builder.ToTable("identity_password_reset_tokens");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
            builder.Property(static x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(static x => x.ExpiresAtUtc).HasColumnName("expires_at_utc").IsRequired();
            builder.Property(static x => x.UsedAtUtc).HasColumnName("used_at_utc");
            builder.Property<uint>("xmin").IsRowVersion();

            builder.HasIndex(static x => x.TokenHash)
                .IsUnique()
                .HasDatabaseName("ux_identity_password_reset_tokens_token_hash");
            builder.HasIndex(static x => x.UserId)
                .HasDatabaseName("ix_identity_password_reset_tokens_user_id");

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(static x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EmailVerificationToken>(builder =>
        {
            builder.ToTable("identity_email_verification_tokens");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
            builder.Property(static x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(static x => x.ExpiresAtUtc).HasColumnName("expires_at_utc").IsRequired();
            builder.Property(static x => x.UsedAtUtc).HasColumnName("used_at_utc");
            builder.Property<uint>("xmin").IsRowVersion();

            builder.HasIndex(static x => new { x.UserId, x.TokenHash })
                .IsUnique()
                .HasDatabaseName("ux_identity_email_verification_tokens_user_token");

            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(static x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OutboxMessage>(builder =>
        {
            builder.ToTable("outbox_messages", "public", static t => t.ExcludeFromMigrations());
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.Type).HasColumnName("type").HasMaxLength(500).IsRequired();
            builder.Property(static x => x.Content).HasColumnName("content").IsRequired();
            builder.Property(static x => x.OccurredOnUtc).HasColumnName("occurred_on_utc").IsRequired();
            builder.Property(static x => x.ProcessedOnUtc).HasColumnName("processed_on_utc");
            builder.Property(static x => x.Error).HasColumnName("error").HasMaxLength(4000);
            builder.Property(static x => x.RetryCount).HasColumnName("retry_count").HasDefaultValue(0).IsRequired();
        });

        modelBuilder.Entity<IdentityAuthSettings>(builder =>
        {
            builder.ToTable("identity_auth_settings");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.RequireEmailVerification).HasColumnName("require_email_verification").IsRequired();
            builder.Property(static x => x.SmtpHost).HasColumnName("smtp_host").HasMaxLength(255).IsRequired();
            builder.Property(static x => x.SmtpPort).HasColumnName("smtp_port").IsRequired();
            builder.Property(static x => x.SmtpUseSsl).HasColumnName("smtp_use_ssl").IsRequired();
            builder.Property(static x => x.SmtpUsername).HasColumnName("smtp_username").HasMaxLength(255).IsRequired();
            builder.Property(static x => x.SmtpPasswordEncrypted).HasColumnName("smtp_password_encrypted").HasMaxLength(2048);
            builder.Property(static x => x.SmtpFromEmail).HasColumnName("smtp_from_email").HasMaxLength(320).IsRequired();
            builder.Property(static x => x.SmtpFromName).HasColumnName("smtp_from_name").HasMaxLength(120).IsRequired();
            builder.Property(static x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
            builder.Property(static x => x.UpdatedByUserId).HasColumnName("updated_by_user_id");
            builder.Property<uint>("xmin").IsRowVersion();
        });
    }
}
