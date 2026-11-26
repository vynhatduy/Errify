using Errify.SharedKernel.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Errify.Api.Infrastructure.Outbox;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");

        builder.HasKey(static x => x.Id);

        builder.Property(static x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(static x => x.Type)
            .HasColumnName("type")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(static x => x.Content)
            .HasColumnName("content")
            .IsRequired();

        builder.Property(static x => x.OccurredOnUtc)
            .HasColumnName("occurred_on_utc")
            .IsRequired();

        builder.Property(static x => x.ProcessedOnUtc)
            .HasColumnName("processed_on_utc");

        builder.Property(static x => x.Error)
            .HasColumnName("error")
            .HasMaxLength(4000);

        builder.Property(static x => x.RetryCount)
            .HasColumnName("retry_count")
            .HasDefaultValue(0)
            .IsRequired();

        builder.HasIndex(static x => new { x.OccurredOnUtc, x.RetryCount })
            .HasDatabaseName("ix_outbox_messages_unprocessed")
            .HasFilter("processed_on_utc IS NULL");
    }
}
