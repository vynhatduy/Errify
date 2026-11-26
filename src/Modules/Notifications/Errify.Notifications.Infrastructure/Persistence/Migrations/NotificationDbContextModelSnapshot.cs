using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Errify.Notifications.Infrastructure.Persistence.Migrations;

[DbContext(typeof(NotificationDbContext))]
public sealed class NotificationDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasDefaultSchema("notifications")
            .HasAnnotation("ProductVersion", "8.0.11");

        modelBuilder.Entity("Errify.Notifications.Domain.Entities.NotificationRecord", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uuid").HasColumnName("id");
            b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone").HasColumnName("created_at_utc");
            b.Property<bool>("IsRead").HasColumnType("boolean").HasColumnName("is_read");
            b.Property<string>("Message").IsRequired().HasMaxLength(1000).HasColumnType("character varying(1000)").HasColumnName("message");
            b.Property<DateTimeOffset?>("ReadAtUtc").HasColumnType("timestamp with time zone").HasColumnName("read_at_utc");
            b.Property<string>("Title").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)").HasColumnName("title");
            b.Property<string>("Type").IsRequired().HasMaxLength(32).HasColumnType("character varying(32)").HasColumnName("type");
            b.Property<Guid>("UserId").HasColumnType("uuid").HasColumnName("user_id");
            b.Property<uint>("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate().HasColumnType("xid");

            b.HasKey("Id");
            b.HasIndex("UserId", "CreatedAtUtc").HasDatabaseName("ix_notification_records_user_id_created_at_utc");
            b.ToTable("notification_records", "notifications");
        });
    }
}
