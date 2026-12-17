using Errify.AdaptiveLearning.Domain.Entities;
using Errify.SharedKernel.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Errify.AdaptiveLearning.Infrastructure.Persistence;

public sealed class AdaptiveLearningDbContext : DbContext
{
    public const string Schema = "adaptive_learning";

    public AdaptiveLearningDbContext(DbContextOptions<AdaptiveLearningDbContext> options)
        : base(options)
    {
    }

    public DbSet<DailyReviewQueue> DailyReviewQueues => Set<DailyReviewQueue>();

    public DbSet<ReviewItem> ReviewItems => Set<ReviewItem>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<DailyReviewQueue>(builder =>
        {
            builder.ToTable("daily_review_queues");
            builder.HasKey(static q => q.Id);

            builder.Property(static q => q.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static q => q.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static q => q.Date).HasColumnName("review_date").IsRequired();
            builder.Property(static q => q.ContentLevel).HasColumnName("content_level").HasMaxLength(16);
            builder.Property(static q => q.Status).HasColumnName("status").HasConversion<int>().IsRequired();
            builder.Property(static q => q.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property<uint>("xmin").IsRowVersion();

            builder.Ignore(static q => q.DomainEvents);

            builder.HasIndex(static q => new { q.UserId, q.Date })
                .IsUnique()
                .HasDatabaseName("ux_daily_review_queues_user_date");

            builder.HasMany(static q => q.Items)
                .WithOne()
                .HasForeignKey(static i => i.QueueId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(static q => q.Items)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<ReviewItem>(builder =>
        {
            builder.ToTable("review_items");
            builder.HasKey(static i => i.Id);

            builder.Property(static i => i.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static i => i.QueueId).HasColumnName("queue_id").IsRequired();
            builder.Property(static i => i.ErrorPatternCode).HasColumnName("error_pattern_code").HasMaxLength(128).IsRequired();
            builder.Property(static i => i.QuestionId).HasColumnName("question_id").IsRequired();
            builder.Property(static i => i.OrderIndex).HasColumnName("order_index").IsRequired();
            builder.Property(static i => i.SubmittedOptionId).HasColumnName("submitted_option_id");
            builder.Property(static i => i.IsCorrect).HasColumnName("is_correct");
            builder.Property(static i => i.AnsweredAtUtc).HasColumnName("answered_at_utc");

            builder.HasIndex(static i => new { i.QueueId, i.QuestionId })
                .IsUnique()
                .HasDatabaseName("ux_review_items_queue_question");

            builder.HasIndex(static i => new { i.QueueId, i.OrderIndex })
                .IsUnique()
                .HasDatabaseName("ux_review_items_queue_order");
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
