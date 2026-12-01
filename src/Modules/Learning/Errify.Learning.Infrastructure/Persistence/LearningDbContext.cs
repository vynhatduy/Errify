using Errify.Learning.Domain.Entities;
using Errify.SharedKernel.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Errify.Learning.Infrastructure.Persistence;

public sealed class LearningDbContext : DbContext
{
    public const string Schema = "learning";

    public LearningDbContext(DbContextOptions<LearningDbContext> options)
        : base(options)
    {
    }

    public DbSet<LearningSession> LearningSessions => Set<LearningSession>();

    public DbSet<SessionQuestion> SessionQuestions => Set<SessionQuestion>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<LearningSession>(builder =>
        {
            builder.ToTable("learning_sessions");
            builder.HasKey(static s => s.Id);

            builder.Property(static s => s.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static s => s.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static s => s.Status).HasColumnName("status").HasConversion<int>().IsRequired();
            builder.Property(static s => s.Mode).HasColumnName("mode").HasConversion<int>().HasDefaultValue(Domain.Enums.LearningSessionMode.Standard).IsRequired();
            builder.Property(static s => s.SourceCardId).HasColumnName("source_card_id");
            builder.Property(static s => s.FilterErrorPatternCode).HasColumnName("filter_error_pattern_code").HasMaxLength(100);
            builder.Property(static s => s.Score).HasColumnName("score").IsRequired();
            builder.Property(static s => s.StartedAtUtc).HasColumnName("started_at_utc").IsRequired();
            builder.Property(static s => s.CompletedAtUtc).HasColumnName("completed_at_utc");
            builder.Property<uint>("xmin").IsRowVersion();

            builder.Ignore(static s => s.DomainEvents);

            builder.HasIndex(static s => s.UserId)
                .HasDatabaseName("ix_learning_sessions_user_id");

            builder.HasMany(static s => s.Questions)
                .WithOne()
                .HasForeignKey(static q => q.SessionId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(static s => s.Questions)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<SessionQuestion>(builder =>
        {
            builder.ToTable("session_questions");
            builder.HasKey(static q => q.Id);

            builder.Property(static q => q.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static q => q.SessionId).HasColumnName("session_id").IsRequired();
            builder.Property(static q => q.QuestionId).HasColumnName("question_id").IsRequired();
            builder.Property(static q => q.OrderIndex).HasColumnName("order_index").IsRequired();
            builder.Property(static q => q.Status).HasColumnName("status").HasConversion<int>().IsRequired();
            builder.Property(static q => q.SubmittedAnswerOptionId).HasColumnName("submitted_answer_option_id");
            builder.Property(static q => q.AnsweredAtUtc).HasColumnName("answered_at_utc");

            builder.HasIndex(static q => new { q.SessionId, q.QuestionId })
                .IsUnique()
                .HasDatabaseName("ux_session_questions_session_question");

            builder.HasIndex(static q => new { q.SessionId, q.OrderIndex })
                .IsUnique()
                .HasDatabaseName("ux_session_questions_session_order");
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
    }
}
