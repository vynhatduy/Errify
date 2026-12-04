using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Errify.Learning.Infrastructure.Persistence.Migrations;

[DbContext(typeof(LearningDbContext))]
public sealed class LearningDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDefaultSchema("learning")
            .HasAnnotation("ProductVersion", "8.0.11");

        modelBuilder.Entity("Errify.Learning.Domain.Entities.LearningSession", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset?>("CompletedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("completed_at_utc");
            b.Property<int>("Score").HasColumnType("integer").HasColumnName("score");
            b.Property<DateTimeOffset>("StartedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("started_at_utc");
            b.Property<int>("Status").HasColumnType("integer").HasColumnName("status");
            b.Property<Guid>("UserId").HasColumnType("uuid").HasColumnName("user_id");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid");

            b.HasKey("Id");
            b.HasIndex("UserId").HasDatabaseName("ix_learning_sessions_user_id");
            b.ToTable("learning_sessions", "learning");
        });

        modelBuilder.Entity("Errify.Learning.Domain.Entities.SessionQuestion", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset?>("AnsweredAtUtc").HasColumnType("timestamp with time zone").HasColumnName("answered_at_utc");
            b.Property<int>("OrderIndex").HasColumnType("integer").HasColumnName("order_index");
            b.Property<Guid>("QuestionId").HasColumnType("uuid").HasColumnName("question_id");
            b.Property<Guid>("SessionId").HasColumnType("uuid").HasColumnName("session_id");
            b.Property<int>("Status").HasColumnType("integer").HasColumnName("status");
            b.Property<Guid?>("SubmittedAnswerOptionId").HasColumnType("uuid").HasColumnName("submitted_answer_option_id");

            b.HasKey("Id");
            b.HasIndex("SessionId", "OrderIndex").IsUnique().HasDatabaseName("ux_session_questions_session_order");
            b.HasIndex("SessionId", "QuestionId").IsUnique().HasDatabaseName("ux_session_questions_session_question");
            b.ToTable("session_questions", "learning");
        });

        modelBuilder.Entity("Errify.SharedKernel.Outbox.OutboxMessage", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<string>("Content").IsRequired().HasColumnType("text").HasColumnName("content");
            b.Property<string>("Error").HasMaxLength(4000).HasColumnType("character varying(4000)").HasColumnName("error");
            b.Property<DateTimeOffset>("OccurredOnUtc").HasColumnType("timestamp with time zone").HasColumnName("occurred_on_utc");
            b.Property<DateTimeOffset?>("ProcessedOnUtc").HasColumnType("timestamp with time zone").HasColumnName("processed_on_utc");
            b.Property<int>("RetryCount").ValueGeneratedOnAdd().HasColumnType("integer").HasDefaultValue(0).HasColumnName("retry_count");
            b.Property<string>("Type").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)").HasColumnName("type");

            b.HasKey("Id");
            b.ToTable("outbox_messages", "public", t => t.ExcludeFromMigrations());
        });

        modelBuilder.Entity("Errify.Learning.Domain.Entities.SessionQuestion", b =>
        {
            b.HasOne("Errify.Learning.Domain.Entities.LearningSession", null)
                .WithMany("Questions")
                .HasForeignKey("SessionId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity("Errify.Learning.Domain.Entities.LearningSession", b =>
        {
            b.Navigation("Questions");
        });

        modelBuilder.Entity("Errify.Learning.Domain.Entities.ReflexSession", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset?>("CompletedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("completed_at_utc");
            b.Property<DateTimeOffset>("StartedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("started_at_utc");
            b.Property<int>("Status").HasColumnType("integer").HasColumnName("status");
            b.Property<Guid>("UserId").HasColumnType("uuid").HasColumnName("user_id");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid").HasColumnName("xmin");
            b.HasKey("Id");
            b.HasIndex("UserId").HasDatabaseName("ix_reflex_sessions_user_id");
            b.ToTable("reflex_sessions", "learning");
        });

        modelBuilder.Entity("Errify.Learning.Domain.Entities.ReflexSessionItem", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<int>("AttemptCount").HasColumnType("integer").HasColumnName("attempt_count");
            b.Property<string>("BaseVerb").IsRequired().ValueGeneratedOnAdd().HasMaxLength(100).HasColumnType("character varying(100)").HasDefaultValue("").HasColumnName("base_verb");
            b.Property<int>("ClusterIndex").HasColumnType("integer").HasColumnName("cluster_index");
            b.Property<bool?>("FirstAttemptCorrect").HasColumnType("boolean").HasColumnName("first_attempt_correct");
            b.Property<bool>("FirstAttemptFailureRecorded").HasColumnType("boolean").HasColumnName("first_attempt_failure_recorded");
            b.Property<bool>("IsPassed").HasColumnType("boolean").HasColumnName("is_passed");
            b.Property<bool>("IsReviewItem").ValueGeneratedOnAdd().HasColumnType("boolean").HasDefaultValue(false).HasColumnName("is_review_item");
            b.Property<int>("OrderIndex").HasColumnType("integer").HasColumnName("order_index");
            b.Property<DateTimeOffset?>("PassedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("passed_at_utc");
            b.Property<string>("Phase").IsRequired().ValueGeneratedOnAdd().HasMaxLength(50).HasColumnType("character varying(50)").HasDefaultValue("BlockedPast").HasColumnName("phase");
            b.Property<string>("PromptSentence").HasMaxLength(500).HasColumnType("character varying(500)").HasColumnName("prompt_sentence");
            b.Property<Guid>("QuestionId").HasColumnType("uuid").HasColumnName("question_id");
            b.Property<string>("RecordedCorrectAnswer").HasMaxLength(200).HasColumnType("character varying(200)").HasColumnName("recorded_correct_answer");
            b.Property<string>("RecordedRuleVi").HasMaxLength(1000).HasColumnType("character varying(1000)").HasColumnName("recorded_rule_vi");
            b.Property<int?>("ResponseTimeMs").HasColumnType("integer").HasColumnName("response_time_ms");
            b.Property<Guid>("SessionId").HasColumnType("uuid").HasColumnName("session_id");
            b.Property<string>("SignalTag").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)").HasColumnName("signal_tag");
            b.HasKey("Id");
            b.HasIndex("SessionId", "OrderIndex").IsUnique().HasDatabaseName("ux_reflex_session_items_session_order");
            b.HasIndex("SessionId", "QuestionId", "IsReviewItem").IsUnique().HasDatabaseName("ux_reflex_session_items_session_question_review");
            b.ToTable("reflex_session_items", "learning");
        });

        modelBuilder.Entity("Errify.Learning.Domain.Entities.ReflexSessionItem", b =>
        {
            b.HasOne("Errify.Learning.Domain.Entities.ReflexSession", null)
                .WithMany("Items")
                .HasForeignKey("SessionId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity("Errify.Learning.Domain.Entities.ReflexSession", b =>
        {
            b.Navigation("Items");
        });
    }
}
