using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Errify.AIIntegration.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AiIntegrationDbContext))]
public sealed class AiIntegrationDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDefaultSchema("ai_integration")
            .HasAnnotation("ProductVersion", "8.0.11");

        modelBuilder.Entity("Errify.AIIntegration.Domain.Entities.AiProviderConfiguration", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<string>("ApiKeyHint").HasMaxLength(32).HasColumnType("character varying(32)").HasColumnName("api_key_hint");
            b.Property<string>("BaseUrl").IsRequired().HasMaxLength(512).HasColumnType("character varying(512)").HasColumnName("base_url");
            b.Property<string>("ChatModel").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("chat_model");
            b.Property<string>("DefaultVoice").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)").HasColumnName("default_voice");
            b.Property<string>("EncryptedApiKey").HasMaxLength(2048).HasColumnType("character varying(2048)").HasColumnName("encrypted_api_key");
            b.Property<string>("Provider").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)").HasColumnName("provider");
            b.Property<string>("SttModel").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("stt_model");
            b.Property<string>("TtsModel").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("tts_model");
            b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("updated_at_utc");
            b.Property<Guid?>("UpdatedByUserId").HasColumnType("uuid").HasColumnName("updated_by_user_id");
            b.Property<bool>("UseRealAi").HasColumnType("boolean").HasColumnName("use_real_ai");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid").HasColumnName("xmin");
            b.HasKey("Id");
            b.ToTable("ai_provider_configurations", "ai_integration");
        });
    }
}
