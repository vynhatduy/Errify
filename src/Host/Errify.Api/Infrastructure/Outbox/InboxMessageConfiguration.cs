using Errify.SharedKernel.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Errify.Api.Infrastructure.Outbox;

public sealed class InboxMessageConfiguration : IEntityTypeConfiguration<InboxMessage>
{
    public void Configure(EntityTypeBuilder<InboxMessage> builder)
    {
        builder.ToTable("inbox_messages");

        builder.HasKey(static x => x.Id);

        builder.Property(static x => x.Id)
            .HasColumnName("id")
            .ValueGeneratedNever();

        builder.Property(static x => x.MessageId)
            .HasColumnName("message_id")
            .IsRequired();

        builder.Property(static x => x.HandlerName)
            .HasColumnName("handler_name")
            .HasMaxLength(300)
            .IsRequired();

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

        builder.HasIndex(static x => new { x.MessageId, x.HandlerName })
            .IsUnique()
            .HasDatabaseName("ux_inbox_messages_message_id_handler_name");
    }
}
