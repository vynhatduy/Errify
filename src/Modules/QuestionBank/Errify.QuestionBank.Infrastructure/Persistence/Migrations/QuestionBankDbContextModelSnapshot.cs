using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace Errify.QuestionBank.Infrastructure.Persistence.Migrations;

[DbContext(typeof(QuestionBankDbContext))]
public sealed class QuestionBankDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDefaultSchema("question_bank")
            .HasAnnotation("ProductVersion", "8.0.11");

        modelBuilder.Entity("Errify.QuestionBank.Domain.Entities.Question", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<int>("ApprovalStatus").ValueGeneratedOnAdd().HasColumnType("integer").HasDefaultValue(2).HasColumnName("approval_status");
            b.Property<string>("Content").IsRequired().HasMaxLength(2000).HasColumnType("character varying(2000)").HasColumnName("content");
            b.Property<int>("ContentLevel").HasColumnType("integer").HasColumnName("content_level");
            b.Property<string>("ContributedByName").HasMaxLength(150).HasColumnType("character varying(150)").HasColumnName("contributed_by_name");
            b.Property<Guid?>("ContributedByUserId").HasColumnType("uuid").HasColumnName("contributed_by_user_id");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("created_at_utc");
            b.Property<string>("ExplanationVi").IsRequired().HasMaxLength(4000).HasColumnType("character varying(4000)").HasColumnName("explanation_vi");
            b.Property<string>("ExternalKey").HasMaxLength(256).HasColumnType("character varying(256)").HasColumnName("external_key");
            b.Property<string>("RejectionReason").HasMaxLength(500).HasColumnType("character varying(500)").HasColumnName("rejection_reason");
            b.Property<DateTimeOffset?>("ReviewedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("reviewed_at_utc");
            b.Property<Guid?>("ReviewedByUserId").HasColumnType("uuid").HasColumnName("reviewed_by_user_id");
            b.Property<string>("SignalTag").HasMaxLength(100).HasColumnType("character varying(100)").HasColumnName("signal_tag");
            b.Property<int>("Source").HasColumnType("integer").HasColumnName("source");
            b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("updated_at_utc");

            b.HasKey("Id");
            b.HasIndex("ApprovalStatus");
            b.HasIndex("ContributedByUserId");
            b.HasIndex("ExternalKey").IsUnique().HasFilter("external_key IS NOT NULL");
            b.HasIndex("SignalTag").HasDatabaseName("ix_questions_signal_tag");
            b.ToTable("questions", "question_bank");

            b.OwnsMany("Errify.QuestionBank.Domain.Entities.AnswerOption", "AnswerOptions", b1 =>
            {
                b1.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
                b1.Property<int>("DisplayOrder").HasColumnType("integer").HasColumnName("display_order");
                b1.Property<bool>("IsCorrect").HasColumnType("boolean").HasColumnName("is_correct");
                b1.Property<string>("Text").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)").HasColumnName("text");
                b1.Property<Guid>("question_id").HasColumnType("uuid");

                b1.HasKey("Id");
                b1.HasIndex("question_id");
                b1.ToTable("answer_options", "question_bank");
                b1.WithOwner().HasForeignKey("question_id");
            });

            b.OwnsMany("Errify.QuestionBank.Domain.ValueObjects.ErrorPatternCode", "ErrorPatternCodes", b1 =>
            {
                b1.Property<int>("id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("integer")
                    .HasColumnName("id")
                    .HasAnnotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);

                b1.Property<string>("Value")
                    .IsRequired()
                    .HasMaxLength(128)
                    .HasColumnType("character varying(128)")
                    .HasColumnName("error_pattern_code");

                b1.Property<Guid>("question_id").HasColumnType("uuid");

                b1.HasKey("id");
                b1.HasIndex("question_id", "Value").IsUnique();
                b1.ToTable("question_error_patterns", "question_bank");
                b1.WithOwner().HasForeignKey("question_id");
            });

            b.Navigation("AnswerOptions");
            b.Navigation("ErrorPatternCodes");
        });

        modelBuilder.Entity("Errify.QuestionBank.Domain.Entities.SampleSeedImport", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset>("ImportedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("imported_at_utc");
            b.Property<string>("ImportedByEmail").IsRequired().HasMaxLength(256).HasColumnType("character varying(256)").HasColumnName("imported_by_email");
            b.Property<Guid>("ImportedByUserId").HasColumnType("uuid").HasColumnName("imported_by_user_id");
            b.Property<int>("QuestionCount").HasColumnType("integer").HasColumnName("question_count");
            b.Property<string>("SeedKey").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("seed_key");

            b.HasKey("Id");
            b.HasIndex("SeedKey").IsUnique();
            b.ToTable("sample_seed_imports", "question_bank");
        });

        modelBuilder.Entity("Errify.QuestionBank.Domain.Entities.ReflexQuestion", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<string>("BaseVerb").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)").HasColumnName("base_verb");
            b.Property<string>("CorrectAnswer").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)").HasColumnName("correct_answer");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("created_at_utc");
            b.Property<string>("ExternalKey").HasMaxLength(256).HasColumnType("character varying(256)").HasColumnName("external_key");
            b.Property<bool>("IsIrregular").HasColumnType("boolean").HasColumnName("is_irregular");
            b.Property<string>("RuleVi").IsRequired().HasMaxLength(1000).HasColumnType("character varying(1000)").HasColumnName("rule_vi");
            b.Property<string>("SentenceTemplate").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)").HasColumnName("sentence_template");
            b.Property<string>("SignalTag").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)").HasColumnName("signal_tag");
            b.Property<int>("TenseGroup").HasColumnType("integer").HasColumnName("tense_group");
            b.Property<DateTimeOffset>("UpdatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("updated_at_utc");

            b.HasKey("Id");
            b.HasIndex("ExternalKey").IsUnique().HasDatabaseName("ux_reflex_questions_external_key").HasFilter("external_key IS NOT NULL");
            b.HasIndex("SignalTag").HasDatabaseName("ix_reflex_questions_signal_tag");
            b.HasIndex("TenseGroup").HasDatabaseName("ix_reflex_questions_tense_group");
            b.ToTable("reflex_questions", "question_bank");
        });
    }
}
