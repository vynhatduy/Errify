using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Errify.ErrorAnalysis.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ErrorAnalysisDbContext))]
public sealed class ErrorAnalysisDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDefaultSchema("error_analysis")
            .HasAnnotation("ProductVersion", "8.0.11");

        modelBuilder.Entity("Errify.ErrorAnalysis.Domain.Entities.UserErrorRecord", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("created_at_utc");
            b.Property<string>("ErrorPatternCode").IsRequired().HasMaxLength(128).HasColumnType("character varying(128)").HasColumnName("error_pattern_code");
            b.Property<int>("FailedCount").HasColumnType("integer").HasColumnName("failed_count");
            b.Property<DateTimeOffset>("LastFailedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("last_failed_at_utc");
            b.Property<Guid>("UserId").HasColumnType("uuid").HasColumnName("user_id");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid");

            b.HasKey("Id");
            b.HasIndex("UserId", "FailedCount").HasDatabaseName("ix_user_error_records_user_failed_count");
            b.HasIndex("UserId", "ErrorPatternCode").IsUnique().HasDatabaseName("ux_user_error_records_user_pattern");
            b.ToTable("user_error_records", "error_analysis");
        });
    }
}
