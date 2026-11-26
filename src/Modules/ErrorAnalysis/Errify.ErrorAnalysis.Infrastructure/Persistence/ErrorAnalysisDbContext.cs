using Errify.ErrorAnalysis.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Errify.ErrorAnalysis.Infrastructure.Persistence;

public sealed class ErrorAnalysisDbContext : DbContext
{
    public const string Schema = "error_analysis";

    public ErrorAnalysisDbContext(DbContextOptions<ErrorAnalysisDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserErrorRecord> UserErrorRecords => Set<UserErrorRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<UserErrorRecord>(builder =>
        {
            builder.ToTable("user_error_records");
            builder.HasKey(static r => r.Id);

            builder.Property(static r => r.Id).HasColumnName("id").ValueGeneratedNever();
            builder.Property(static r => r.UserId).HasColumnName("user_id").IsRequired();
            builder.Property(static r => r.ErrorPatternCode).HasColumnName("error_pattern_code").HasMaxLength(128).IsRequired();
            builder.Property(static r => r.FailedCount).HasColumnName("failed_count").IsRequired();
            builder.Property(static r => r.LastFailedAtUtc).HasColumnName("last_failed_at_utc").IsRequired();
            builder.Property(static r => r.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
            builder.Property<uint>("xmin").IsRowVersion();

            builder.Ignore(static r => r.DomainEvents);

            builder.HasIndex(static r => new { r.UserId, r.ErrorPatternCode })
                .IsUnique()
                .HasDatabaseName("ux_user_error_records_user_pattern");

            builder.HasIndex(static r => new { r.UserId, r.FailedCount })
                .HasDatabaseName("ix_user_error_records_user_failed_count");
        });
    }
}
