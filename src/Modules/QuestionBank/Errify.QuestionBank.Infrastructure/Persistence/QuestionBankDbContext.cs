using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Errify.QuestionBank.Infrastructure.Persistence;

public sealed class QuestionBankDbContext : DbContext
{
    public const string Schema = "question_bank";

    public QuestionBankDbContext(DbContextOptions<QuestionBankDbContext> options)
        : base(options)
    {
    }

    public DbSet<Question> Questions => Set<Question>();

    public DbSet<SampleSeedImport> SampleSeedImports => Set<SampleSeedImport>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Question>(builder =>
        {
            builder.ToTable("questions");
            builder.HasKey(static q => q.Id);

            builder.Property(static q => q.Id)
                .HasColumnName("id")
                .ValueGeneratedNever();

            builder.Property(static q => q.Content)
                .HasColumnName("content")
                .HasMaxLength(2000)
                .IsRequired();

            builder.Property(static q => q.SignalTag)
                .HasColumnName("signal_tag")
                .HasMaxLength(100);

            builder.Property(static q => q.ContentLevel)
                .HasColumnName("content_level")
                .HasConversion<int>()
                .IsRequired();

            builder.Property(static q => q.ExplanationVi)
                .HasColumnName("explanation_vi")
                .HasMaxLength(4000)
                .IsRequired();

            builder.Property(static q => q.Source)
                .HasColumnName("source")
                .HasConversion<int>()
                .IsRequired();

            builder.Property(static q => q.ExternalKey)
                .HasColumnName("external_key")
                .HasMaxLength(256);

            builder.Property(static q => q.ApprovalStatus)
                .HasColumnName("approval_status")
                .HasConversion<int>()
                .HasDefaultValue(QuestionApprovalStatus.Approved)
                .IsRequired();

            builder.Property(static q => q.ContributedByUserId)
                .HasColumnName("contributed_by_user_id");

            builder.Property(static q => q.ContributedByName)
                .HasColumnName("contributed_by_name")
                .HasMaxLength(150);

            builder.Property(static q => q.ReviewedByUserId)
                .HasColumnName("reviewed_by_user_id");

            builder.Property(static q => q.ReviewedAtUtc)
                .HasColumnName("reviewed_at_utc");

            builder.Property(static q => q.RejectionReason)
                .HasColumnName("rejection_reason")
                .HasMaxLength(500);

            builder.Property(static q => q.CreatedAtUtc)
                .HasColumnName("created_at_utc")
                .IsRequired();

            builder.Property(static q => q.UpdatedAtUtc)
                .HasColumnName("updated_at_utc")
                .IsRequired();

            builder.HasIndex(static q => q.ExternalKey)
                .IsUnique()
                .HasFilter("external_key IS NOT NULL");

            builder.HasIndex(static q => q.ApprovalStatus);
            builder.HasIndex(static q => q.ContributedByUserId);
            builder.HasIndex(static q => q.SignalTag)
                .HasDatabaseName("ix_questions_signal_tag");

            builder.Ignore(static q => q.DomainEvents);

            builder.OwnsMany(static q => q.AnswerOptions, options =>
            {
                options.ToTable("answer_options");
                options.WithOwner().HasForeignKey("question_id");
                options.HasKey(static o => o.Id);

                options.Property(static o => o.Id)
                    .HasColumnName("id")
                    .ValueGeneratedNever();

                options.Property(static o => o.Text)
                    .HasColumnName("text")
                    .HasMaxLength(500)
                    .IsRequired();

                options.Property(static o => o.IsCorrect)
                    .HasColumnName("is_correct")
                    .IsRequired();

                options.Property(static o => o.DisplayOrder)
                    .HasColumnName("display_order")
                    .IsRequired();
            });

            builder.Navigation(static q => q.AnswerOptions)
                .UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.OwnsMany(static q => q.ErrorPatternCodes, patterns =>
            {
                patterns.ToTable("question_error_patterns");
                patterns.WithOwner().HasForeignKey("question_id");

                patterns.Property<int>("id")
                    .HasColumnName("id")
                    .ValueGeneratedOnAdd();

                patterns.HasKey("id");

                patterns.Property(static p => p.Value)
                    .HasColumnName("error_pattern_code")
                    .HasMaxLength(128)
                    .IsRequired();

                patterns.HasIndex("question_id", nameof(ErrorPatternCode.Value))
                    .IsUnique();
            });

            builder.Navigation(static q => q.ErrorPatternCodes)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<SampleSeedImport>(builder =>
        {
            builder.ToTable("sample_seed_imports");
            builder.HasKey(static s => s.Id);

            builder.Property(static s => s.Id)
                .HasColumnName("id")
                .ValueGeneratedNever();

            builder.Property(static s => s.SeedKey)
                .HasColumnName("seed_key")
                .HasMaxLength(128)
                .IsRequired();

            builder.Property(static s => s.ImportedByUserId)
                .HasColumnName("imported_by_user_id")
                .IsRequired();

            builder.Property(static s => s.ImportedByEmail)
                .HasColumnName("imported_by_email")
                .HasMaxLength(256)
                .IsRequired();

            builder.Property(static s => s.ImportedAtUtc)
                .HasColumnName("imported_at_utc")
                .IsRequired();

            builder.Property(static s => s.QuestionCount)
                .HasColumnName("question_count")
                .IsRequired();

            builder.HasIndex(static s => s.SeedKey)
                .IsUnique();

            builder.Ignore(static s => s.DomainEvents);
        });
    }
}
