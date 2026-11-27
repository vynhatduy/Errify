using Errify.AIIntegration.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.AIIntegration.Infrastructure.Persistence;

public sealed class AiIntegrationDbContext : DbContext
{
    public const string Schema = "ai_integration";

    public AiIntegrationDbContext(DbContextOptions<AiIntegrationDbContext> options)
        : base(options)
    {
    }

    public DbSet<AiProviderConfiguration> AiProviderConfigurations => Set<AiProviderConfiguration>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<AiProviderConfiguration>(builder =>
        {
            builder.ToTable("ai_provider_configurations");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.UseRealAi).HasColumnName("use_real_ai").IsRequired();
            builder.Property(static x => x.Provider).HasColumnName("provider").HasMaxLength(64).IsRequired();
            builder.Property(static x => x.BaseUrl).HasColumnName("base_url").HasMaxLength(512).IsRequired();
            builder.Property(static x => x.EncryptedApiKey).HasColumnName("encrypted_api_key").HasMaxLength(2048);
            builder.Property(static x => x.ApiKeyHint).HasColumnName("api_key_hint").HasMaxLength(32);
            builder.Property(static x => x.ChatModel).HasColumnName("chat_model").HasMaxLength(128).IsRequired();
            builder.Property(static x => x.TtsModel).HasColumnName("tts_model").HasMaxLength(128).IsRequired();
            builder.Property(static x => x.SttModel).HasColumnName("stt_model").HasMaxLength(128).IsRequired();
            builder.Property(static x => x.DefaultVoice).HasColumnName("default_voice").HasMaxLength(64).IsRequired();
            builder.Property(static x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
            builder.Property(static x => x.UpdatedByUserId).HasColumnName("updated_by_user_id");
            builder.Property<uint>("xmin").IsRowVersion();

            builder.Ignore(static x => x.DomainEvents);
        });
    }
}
