using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Errify.Api.Infrastructure.Outbox.Migrations;

[DbContext(typeof(OutboxDbContext))]
public sealed class OutboxDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "8.0.11");

        modelBuilder.Entity("Errify.SharedKernel.Outbox.OutboxMessage", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<string>("Content").IsRequired().HasColumnType("text").HasColumnName("content");
            b.Property<string>("Error").HasMaxLength(4000).HasColumnType("character varying(4000)").HasColumnName("error");
            b.Property<DateTimeOffset>("OccurredOnUtc").HasColumnType("timestamp with time zone").HasColumnName("occurred_on_utc");
            b.Property<DateTimeOffset?>("ProcessedOnUtc").HasColumnType("timestamp with time zone").HasColumnName("processed_on_utc");
            b.Property<int>("RetryCount").ValueGeneratedOnAdd().HasColumnType("integer").HasDefaultValue(0).HasColumnName("retry_count");
            b.Property<string>("Type").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)").HasColumnName("type");
            b.HasKey("Id");
            b.HasIndex("OccurredOnUtc", "RetryCount").HasDatabaseName("ix_outbox_messages_unprocessed").HasFilter("processed_on_utc IS NULL");
            b.ToTable("outbox_messages", "public");
        });

        modelBuilder.Entity("Errify.SharedKernel.Outbox.InboxMessage", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<string>("Content").IsRequired().HasColumnType("text").HasColumnName("content");
            b.Property<string>("Error").HasMaxLength(4000).HasColumnType("character varying(4000)").HasColumnName("error");
            b.Property<string>("HandlerName").IsRequired().HasMaxLength(300).HasColumnType("character varying(300)").HasColumnName("handler_name");
            b.Property<Guid>("MessageId").HasColumnType("uuid").HasColumnName("message_id");
            b.Property<DateTimeOffset>("OccurredOnUtc").HasColumnType("timestamp with time zone").HasColumnName("occurred_on_utc");
            b.Property<DateTimeOffset?>("ProcessedOnUtc").HasColumnType("timestamp with time zone").HasColumnName("processed_on_utc");
            b.Property<string>("Type").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)").HasColumnName("type");
            b.HasKey("Id");
            b.HasIndex("MessageId", "HandlerName").IsUnique().HasDatabaseName("ux_inbox_messages_message_id_handler_name");
            b.ToTable("inbox_messages", "public");
        });
    }
}
