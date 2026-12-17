using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Errify.AdaptiveLearning.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AdaptiveLearningDbContext))]
public sealed class AdaptiveLearningDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDefaultSchema("adaptive_learning")
            .HasAnnotation("ProductVersion", "8.0.11");

        modelBuilder.Entity("Errify.AdaptiveLearning.Domain.Entities.DailyReviewQueue", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<string>("ContentLevel").HasMaxLength(16).HasColumnType("character varying(16)").HasColumnName("content_level");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("created_at_utc");
            b.Property<DateOnly>("Date").HasColumnType("date").HasColumnName("review_date");
            b.Property<int>("Status").HasColumnType("integer").HasColumnName("status");
            b.Property<Guid>("UserId").HasColumnType("uuid").HasColumnName("user_id");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid");

            b.HasKey("Id");
            b.HasIndex("UserId", "Date").IsUnique().HasDatabaseName("ux_daily_review_queues_user_date");
            b.ToTable("daily_review_queues", "adaptive_learning");
        });

        modelBuilder.Entity("Errify.AdaptiveLearning.Domain.Entities.ReviewItem", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset?>("AnsweredAtUtc").HasColumnType("timestamp with time zone").HasColumnName("answered_at_utc");
            b.Property<string>("ErrorPatternCode").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("error_pattern_code");
            b.Property<bool?>("IsCorrect").HasColumnType("boolean").HasColumnName("is_correct");
            b.Property<int>("OrderIndex").HasColumnType("integer").HasColumnName("order_index");
            b.Property<Guid>("QuestionId").HasColumnType("uuid").HasColumnName("question_id");
            b.Property<Guid>("QueueId").HasColumnType("uuid").HasColumnName("queue_id");
            b.Property<Guid?>("SubmittedOptionId").HasColumnType("uuid").HasColumnName("submitted_option_id");

            b.HasKey("Id");
            b.HasIndex("QueueId", "OrderIndex").IsUnique().HasDatabaseName("ux_review_items_queue_order");
            b.HasIndex("QueueId", "QuestionId").IsUnique().HasDatabaseName("ux_review_items_queue_question");
            b.ToTable("review_items", "adaptive_learning");
        });

        modelBuilder.Entity("Errify.AdaptiveLearning.Domain.Entities.ReviewItem", b =>
        {
            b.HasOne("Errify.AdaptiveLearning.Domain.Entities.DailyReviewQueue", null)
                .WithMany("Items")
                .HasForeignKey("QueueId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity("Errify.AdaptiveLearning.Domain.Entities.DailyReviewQueue", b =>
        {
            b.Navigation("Items");
        });
    }
}
