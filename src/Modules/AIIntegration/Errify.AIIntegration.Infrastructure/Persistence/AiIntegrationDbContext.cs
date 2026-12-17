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

    public DbSet<AiUsagePolicy> AiUsagePolicies => Set<AiUsagePolicy>();

    public DbSet<AiUserLimitOverride> AiUserLimitOverrides => Set<AiUserLimitOverride>();

    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();

    public DbSet<TutorConversation> TutorConversations => Set<TutorConversation>();

    public DbSet<TutorMessage> TutorMessages => Set<TutorMessage>();

    public DbSet<UserStudyCard> UserStudyCards => Set<UserStudyCard>();

    public DbSet<UserTutorReminderPreference> UserTutorReminderPreferences => Set<UserTutorReminderPreference>();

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

        modelBuilder.Entity<AiUsagePolicy>(builder =>
        {
            builder.ToTable("ai_usage_policies");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.ChatInputPricePerMillionUsd).HasColumnName("chat_input_price_per_million_usd").HasPrecision(18, 6).IsRequired();
            builder.Property(static x => x.ChatOutputPricePerMillionUsd).HasColumnName("chat_output_price_per_million_usd").HasPrecision(18, 6).IsRequired();
            builder.Property(static x => x.TtsPricePerMillionCharsUsd).HasColumnName("tts_price_per_million_chars_usd").HasPrecision(18, 6).IsRequired();
            builder.Property(static x => x.SttPricePerMinuteUsd).HasColumnName("stt_price_per_minute_usd").HasPrecision(18, 6).IsRequired();
            builder.Property(static x => x.MonthlyBudgetUsd).HasColumnName("monthly_budget_usd").HasPrecision(18, 6).IsRequired();
            builder.Property(static x => x.BudgetEnforcement).HasColumnName("budget_enforcement").IsRequired();
            builder.Property(static x => x.AdminsExempt).HasColumnName("admins_exempt").IsRequired();
            builder.Property(static x => x.TutorMaxCalls).HasColumnName("tutor_max_calls").IsRequired();
            builder.Property(static x => x.TutorWindowMinutes).HasColumnName("tutor_window_minutes").IsRequired();
            builder.Property(static x => x.TtsMaxCalls).HasColumnName("tts_max_calls").IsRequired();
            builder.Property(static x => x.TtsWindowMinutes).HasColumnName("tts_window_minutes").IsRequired();
            builder.Property(static x => x.SttMaxCalls).HasColumnName("stt_max_calls").IsRequired();
            builder.Property(static x => x.SttWindowMinutes).HasColumnName("stt_window_minutes").IsRequired();
            builder.Property(static x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
            builder.Property(static x => x.UpdatedByUserId).HasColumnName("updated_by_user_id");
            builder.Property<uint>("xmin").IsRowVersion();

            builder.Ignore(static x => x.DomainEvents);
        });

        modelBuilder.Entity<AiUserLimitOverride>(builder =>
        {
            builder.ToTable("ai_user_limit_overrides");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static x => x.Feature).HasColumnName("feature").IsRequired();
            builder.Property(static x => x.MaxCalls).HasColumnName("max_calls").IsRequired();
            builder.Property(static x => x.WindowMinutes).HasColumnName("window_minutes").IsRequired();
            builder.Property(static x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();

            builder.HasIndex(static x => new { x.UserId, x.Feature }).IsUnique();
        });

        modelBuilder.Entity<AiUsageLog>(builder =>
        {
            builder.ToTable("ai_usage_logs");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.UserId).HasColumnName("user_id");
            builder.Property(static x => x.Feature).HasColumnName("feature").IsRequired();
            builder.Property(static x => x.Model).HasColumnName("model").HasMaxLength(128).IsRequired();
            builder.Property(static x => x.InputTokens).HasColumnName("input_tokens").IsRequired();
            builder.Property(static x => x.OutputTokens).HasColumnName("output_tokens").IsRequired();
            builder.Property(static x => x.Units).HasColumnName("units").HasPrecision(18, 4).IsRequired();
            builder.Property(static x => x.CostUsd).HasColumnName("cost_usd").HasPrecision(18, 8).IsRequired();
            builder.Property(static x => x.IsRealAi).HasColumnName("is_real_ai").IsRequired();
            builder.Property(static x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();

            builder.HasIndex(static x => new { x.UserId, x.Feature, x.CreatedAtUtc });
            builder.HasIndex(static x => x.CreatedAtUtc);
        });

        modelBuilder.Entity<TutorConversation>(builder =>
        {
            builder.ToTable("tutor_conversations");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
            builder.Property(static x => x.Mode).HasColumnName("mode").HasMaxLength(32).IsRequired();
            builder.Property(static x => x.SessionId).HasColumnName("session_id");
            builder.Property(static x => x.QuestionId).HasColumnName("question_id");
            builder.Property(static x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(static x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
            builder.Ignore(static x => x.DomainEvents);

            builder.HasIndex(static x => new { x.UserId, x.UpdatedAtUtc });

            builder.HasMany(static x => x.Messages)
                .WithOne()
                .HasForeignKey(static m => m.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(static x => x.Messages)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<TutorMessage>(builder =>
        {
            builder.ToTable("tutor_messages");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.ConversationId).HasColumnName("conversation_id").IsRequired();
            builder.Property(static x => x.Role).HasColumnName("role").HasMaxLength(24).IsRequired();
            builder.Property(static x => x.Content).HasColumnName("content").IsRequired();
            builder.Property(static x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();

            builder.HasIndex(static x => new { x.ConversationId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<UserStudyCard>(builder =>
        {
            builder.ToTable("user_study_cards");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static x => x.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
            builder.Property(static x => x.FrontContent).HasColumnName("front_content").HasMaxLength(1000).IsRequired();
            builder.Property(static x => x.BackExplanation).HasColumnName("back_explanation").HasMaxLength(4000).IsRequired();
            builder.Property(static x => x.ExampleSentence).HasColumnName("example_sentence").HasMaxLength(1000);
            builder.Property(static x => x.ErrorPatternCode).HasColumnName("error_pattern_code").HasMaxLength(128);
            builder.Property(static x => x.SourceConversationId).HasColumnName("source_conversation_id");
            builder.Property(static x => x.IntervalDays).HasColumnName("interval_days").IsRequired();
            builder.Property(static x => x.RepetitionCount).HasColumnName("repetition_count").IsRequired();
            builder.Property(static x => x.NextReviewAtUtc).HasColumnName("next_review_at_utc").IsRequired();
            builder.Property(static x => x.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property(static x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
            builder.Ignore(static x => x.DomainEvents);

            builder.HasIndex(static x => new { x.UserId, x.NextReviewAtUtc });
        });

        modelBuilder.Entity<UserTutorReminderPreference>(builder =>
        {
            builder.ToTable("user_tutor_reminder_preferences");
            builder.HasKey(static x => x.Id);

            builder.Property(static x => x.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static x => x.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static x => x.Enabled).HasColumnName("enabled").IsRequired();
            builder.Property(static x => x.ReminderTimeLocal).HasColumnName("reminder_time_local").HasMaxLength(8).IsRequired();
            builder.Property(static x => x.TimeZoneId).HasColumnName("time_zone_id").HasMaxLength(64).IsRequired();
            builder.Property(static x => x.LastCompletedPlanDate).HasColumnName("last_completed_plan_date");
            builder.Property(static x => x.CompletedPlanDays).HasColumnName("completed_plan_days").IsRequired();
            builder.Property(static x => x.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();

            builder.HasIndex(static x => x.UserId).IsUnique();
        });
    }
}
