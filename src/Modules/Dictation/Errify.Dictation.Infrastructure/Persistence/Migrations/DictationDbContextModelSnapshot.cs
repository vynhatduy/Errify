using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Errify.Dictation.Infrastructure.Persistence.Migrations;

[DbContext(typeof(DictationDbContext))]
partial class DictationDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
#pragma warning disable 612, 618
        modelBuilder
            .HasDefaultSchema("dictation")
            .HasAnnotation("ProductVersion", "8.0.11")
            .HasAnnotation("Relational:MaxIdentifierLength", 63);

        NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

        modelBuilder.Entity("Errify.Dictation.Domain.Entities.DictationAttempt", b =>
        {
            b.Property<Guid>("Id")
                .HasColumnType("uuid")
                .HasColumnName("id");

            b.Property<int>("AccuracyPercent")
                .HasColumnType("integer")
                .HasColumnName("accuracy_percent");

            b.Property<DateTimeOffset>("CreatedAtUtc")
                .HasColumnType("timestamp with time zone")
                .HasColumnName("created_at_utc");

            b.Property<Guid>("DictationItemId")
                .HasColumnType("uuid")
                .HasColumnName("dictation_item_id");

            b.Property<int>("MatchedWords")
                .HasColumnType("integer")
                .HasColumnName("matched_words");

            b.Property<string>("SubmittedText")
                .IsRequired()
                .HasMaxLength(4000)
                .HasColumnType("character varying(4000)")
                .HasColumnName("submitted_text");

            b.Property<int>("TotalExpectedWords")
                .HasColumnType("integer")
                .HasColumnName("total_expected_words");

            b.Property<Guid>("UserId")
                .HasColumnType("uuid")
                .HasColumnName("user_id");

            b.HasKey("Id");

            b.HasIndex("UserId", "DictationItemId")
                .HasDatabaseName("ix_dictation_attempts_user_item");

            b.ToTable("dictation_attempts", "dictation");
        });

        modelBuilder.Entity("Errify.Dictation.Domain.Entities.DictationItem", b =>
        {
            b.Property<Guid>("Id")
                .HasColumnType("uuid")
                .HasColumnName("id");

            b.Property<string>("AudioFileName")
                .IsRequired()
                .HasMaxLength(260)
                .HasColumnType("character varying(260)")
                .HasColumnName("audio_file_name");

            b.Property<long>("AudioSizeBytes")
                .HasColumnType("bigint")
                .HasColumnName("audio_size_bytes");

            b.Property<string>("AudioStorageKey")
                .IsRequired()
                .HasMaxLength(512)
                .HasColumnType("character varying(512)")
                .HasColumnName("audio_storage_key");

            b.Property<string>("ContentType")
                .IsRequired()
                .HasMaxLength(100)
                .HasColumnType("character varying(100)")
                .HasColumnName("content_type");

            b.Property<int>("OrderIndex")
                .HasColumnType("integer")
                .HasColumnName("order_index");

            b.Property<Guid>("PackId")
                .HasColumnType("uuid")
                .HasColumnName("pack_id");

            b.Property<string>("Title")
                .IsRequired()
                .HasMaxLength(200)
                .HasColumnType("character varying(200)")
                .HasColumnName("title");

            b.Property<string>("Transcript")
                .IsRequired()
                .HasMaxLength(4000)
                .HasColumnType("character varying(4000)")
                .HasColumnName("transcript");

            b.HasKey("Id");

            b.HasIndex("PackId", "OrderIndex")
                .HasDatabaseName("ix_dictation_items_pack_order");

            b.ToTable("dictation_items", "dictation");
        });

        modelBuilder.Entity("Errify.Dictation.Domain.Entities.DictationPack", b =>
        {
            b.Property<Guid>("Id")
                .HasColumnType("uuid")
                .HasColumnName("id");

            b.Property<string>("ContentLevel")
                .IsRequired()
                .HasMaxLength(16)
                .HasColumnType("character varying(16)")
                .HasColumnName("content_level");

            b.Property<DateTimeOffset>("CreatedAtUtc")
                .HasColumnType("timestamp with time zone")
                .HasColumnName("created_at_utc");

            b.Property<Guid>("CreatedByUserId")
                .HasColumnType("uuid")
                .HasColumnName("created_by_user_id");

            b.Property<string>("Description")
                .HasMaxLength(1000)
                .HasColumnType("character varying(1000)")
                .HasColumnName("description");

            b.Property<bool>("IsPublished")
                .HasColumnType("boolean")
                .HasColumnName("is_published");

            b.Property<string>("Title")
                .IsRequired()
                .HasMaxLength(200)
                .HasColumnType("character varying(200)")
                .HasColumnName("title");

            b.Property<DateTimeOffset>("UpdatedAtUtc")
                .HasColumnType("timestamp with time zone")
                .HasColumnName("updated_at_utc");

            b.HasKey("Id");

            b.HasIndex("IsPublished", "CreatedAtUtc")
                .HasDatabaseName("ix_dictation_packs_published_created");

            b.ToTable("dictation_packs", "dictation");
        });

        modelBuilder.Entity("Errify.Dictation.Domain.Entities.DictationAttempt", b =>
        {
            b.HasOne("Errify.Dictation.Domain.Entities.DictationItem", null)
                .WithMany()
                .HasForeignKey("DictationItemId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity("Errify.Dictation.Domain.Entities.DictationItem", b =>
        {
            b.HasOne("Errify.Dictation.Domain.Entities.DictationPack", null)
                .WithMany("Items")
                .HasForeignKey("PackId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity("Errify.Dictation.Domain.Entities.DictationPack", b =>
        {
            b.Navigation("Items");
        });
#pragma warning restore 612, 618
    }
}
