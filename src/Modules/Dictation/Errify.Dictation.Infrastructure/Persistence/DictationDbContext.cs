using Errify.Dictation.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.Dictation.Infrastructure.Persistence;

public sealed class DictationDbContext : DbContext
{
    public const string Schema = "dictation";

    public DictationDbContext(DbContextOptions<DictationDbContext> options)
        : base(options)
    {
    }

    public DbSet<DictationPack> Packs => Set<DictationPack>();

    public DbSet<DictationItem> Items => Set<DictationItem>();

    public DbSet<DictationAttempt> Attempts => Set<DictationAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<DictationPack>(builder =>
        {
            builder.ToTable("dictation_packs");
            builder.HasKey(static p => p.Id);

            builder.Property(static p => p.Id)
                .HasColumnName("id")
                .ValueGeneratedNever();

            builder.Property(static p => p.Title)
                .HasColumnName("title")
                .HasMaxLength(200)
                .IsRequired();

            builder.Property(static p => p.Description)
                .HasColumnName("description")
                .HasMaxLength(1000);

            builder.Property(static p => p.ContentLevel)
                .HasColumnName("content_level")
                .HasMaxLength(16)
                .IsRequired();

            builder.Property(static p => p.IsPublished)
                .HasColumnName("is_published")
                .IsRequired();

            builder.Property(static p => p.CreatedByUserId)
                .HasColumnName("created_by_user_id")
                .IsRequired();

            builder.Property(static p => p.CreatedAtUtc)
                .HasColumnName("created_at_utc")
                .IsRequired();

            builder.Property(static p => p.UpdatedAtUtc)
                .HasColumnName("updated_at_utc")
                .IsRequired();

            builder.HasMany(static p => p.Items)
                .WithOne()
                .HasForeignKey(static i => i.PackId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(static p => p.Items)
                .UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.HasIndex(static p => new { p.IsPublished, p.CreatedAtUtc })
                .HasDatabaseName("ix_dictation_packs_published_created");

            builder.Ignore(static p => p.DomainEvents);
        });

        modelBuilder.Entity<DictationItem>(builder =>
        {
            builder.ToTable("dictation_items");
            builder.HasKey(static i => i.Id);

            builder.Property(static i => i.Id)
                .HasColumnName("id")
                .ValueGeneratedNever();

            builder.Property(static i => i.PackId)
                .HasColumnName("pack_id")
                .IsRequired();

            builder.Property(static i => i.OrderIndex)
                .HasColumnName("order_index")
                .IsRequired();

            builder.Property(static i => i.Title)
                .HasColumnName("title")
                .HasMaxLength(200)
                .IsRequired();

            builder.Property(static i => i.Transcript)
                .HasColumnName("transcript")
                .HasMaxLength(4000)
                .IsRequired();

            builder.Property(static i => i.AudioFileName)
                .HasColumnName("audio_file_name")
                .HasMaxLength(260)
                .IsRequired();

            builder.Property(static i => i.AudioStorageKey)
                .HasColumnName("audio_storage_key")
                .HasMaxLength(512)
                .IsRequired();

            builder.Property(static i => i.ContentType)
                .HasColumnName("content_type")
                .HasMaxLength(100)
                .IsRequired();

            builder.Property(static i => i.AudioSizeBytes)
                .HasColumnName("audio_size_bytes")
                .IsRequired();

            builder.HasIndex(static i => new { i.PackId, i.OrderIndex })
                .HasDatabaseName("ix_dictation_items_pack_order");
        });

        modelBuilder.Entity<DictationAttempt>(builder =>
        {
            builder.ToTable("dictation_attempts");
            builder.HasKey(static a => a.Id);

            builder.Property(static a => a.Id)
                .HasColumnName("id")
                .ValueGeneratedNever();

            builder.Property(static a => a.UserId)
                .HasColumnName("user_id")
                .IsRequired();

            builder.Property(static a => a.DictationItemId)
                .HasColumnName("dictation_item_id")
                .IsRequired();

            builder.Property(static a => a.SubmittedText)
                .HasColumnName("submitted_text")
                .HasMaxLength(4000)
                .IsRequired();

            builder.Property(static a => a.AccuracyPercent)
                .HasColumnName("accuracy_percent")
                .IsRequired();

            builder.Property(static a => a.MatchedWords)
                .HasColumnName("matched_words")
                .IsRequired();

            builder.Property(static a => a.TotalExpectedWords)
                .HasColumnName("total_expected_words")
                .IsRequired();

            builder.Property(static a => a.CreatedAtUtc)
                .HasColumnName("created_at_utc")
                .IsRequired();

            builder.HasOne<DictationItem>()
                .WithMany()
                .HasForeignKey(static a => a.DictationItemId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(static a => new { a.UserId, a.DictationItemId })
                .HasDatabaseName("ix_dictation_attempts_user_item");
        });
    }
}
