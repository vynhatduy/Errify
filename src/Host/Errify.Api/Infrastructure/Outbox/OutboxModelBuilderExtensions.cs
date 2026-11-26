using Microsoft.EntityFrameworkCore;

namespace Errify.Api.Infrastructure.Outbox;

public static class OutboxModelBuilderExtensions
{
    public static ModelBuilder ApplyOutboxInboxConfiguration(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        modelBuilder.ApplyConfiguration(new InboxMessageConfiguration());

        return modelBuilder;
    }
}
