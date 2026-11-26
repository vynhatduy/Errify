using System.Text.Json;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Outbox;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Outbox;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Errify.Tests.Unit.Outbox;

[Trait("Category", "Unit")]
public sealed class OutboxAndInboxTests
{
    [Fact]
    public async Task SaveChanges_WritesOutboxMessageInSameTransaction()
    {
        var saveTime = new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(saveTime);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();
        await using TestOutboxDbContext dbContext = CreateDbContext(connection, timeProvider);
        await dbContext.Database.EnsureCreatedAsync();

        var aggregateId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var aggregate = TestAggregate.Create(aggregateId, "errify-attempt", saveTime);
        Guid expectedEventId = aggregate.DomainEvents.Single().EventId;

        dbContext.TestAggregates.Add(aggregate);
        await dbContext.SaveChangesAsync();

        aggregate.DomainEvents.Should().BeEmpty();

        List<OutboxMessage> outboxMessages = await dbContext.OutboxMessages.AsNoTracking().ToListAsync();
        outboxMessages.Should().ContainSingle();

        OutboxMessage message = outboxMessages[0];
        message.Id.Should().Be(expectedEventId);
        message.OccurredOnUtc.Should().Be(saveTime);
        message.ProcessedOnUtc.Should().BeNull();
        message.Error.Should().BeNull();
        message.Type.Should().Contain(nameof(TestAggregateCreatedEvent));

        TestAggregateCreatedEvent? deserialized = JsonSerializer.Deserialize<TestAggregateCreatedEvent>(message.Content);
        deserialized.Should().NotBeNull();
        deserialized!.AggregateId.Should().Be(aggregateId);
        deserialized.Name.Should().Be("errify-attempt");
        deserialized.EventId.Should().Be(expectedEventId);
        deserialized.OccurredOnUtc.Should().Be(saveTime);
    }

    [Fact]
    public async Task SaveChanges_WithGeneratedEventIdRecord_PreservesEventIdAfterOutboxDeserialization()
    {
        var saveTime = new DateTimeOffset(2026, 11, 26, 10, 15, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(saveTime);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();
        await using TestOutboxDbContext dbContext = CreateDbContext(connection, timeProvider);
        await dbContext.Database.EnsureCreatedAsync();

        var aggregate = TestAggregate.CreateWithGeneratedEventId(
            Guid.Parse("abababab-abab-abab-abab-abababababab"),
            "auto-event-id",
            saveTime);
        Guid originalEventId = aggregate.DomainEvents.Single().EventId;

        dbContext.TestAggregates.Add(aggregate);
        await dbContext.SaveChangesAsync();

        OutboxMessage stored = await dbContext.OutboxMessages.AsNoTracking().SingleAsync();
        AutoEventIdDomainEvent? deserialized = JsonSerializer.Deserialize<AutoEventIdDomainEvent>(stored.Content);

        stored.Id.Should().Be(originalEventId);
        deserialized.Should().NotBeNull();
        deserialized!.EventId.Should().Be(originalEventId);
        deserialized.OccurredOnUtc.Should().Be(saveTime);
        deserialized.Label.Should().Be("auto-event-id");
    }

    [Fact]
    public async Task OutboxProcessor_ProcessBatchAsync_DispatchesNotificationAndMarksProcessed()
    {
        var saveTime = new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
        var processTime = new DateTimeOffset(2026, 11, 26, 10, 0, 5, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(saveTime);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();

        var tracker = new HandlerExecutionTracker();
        await using ServiceProvider provider = BuildServiceProvider(
            connection,
            timeProvider,
            tracker,
            services =>
            {
                services.AddScoped<INotificationHandler<TestAggregateCreatedEvent>, RecordingCreatedEventHandler>();
            });

        await using (AsyncServiceScope seedScope = provider.CreateAsyncScope())
        {
            TestOutboxDbContext seedDb = seedScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
            await seedDb.Database.EnsureCreatedAsync();

            var aggregate = TestAggregate.Create(
                Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
                "processed-item",
                saveTime);
            seedDb.TestAggregates.Add(aggregate);
            await seedDb.SaveChangesAsync();
        }

        timeProvider.SetUtcNow(processTime);
        OutboxProcessor processor = provider.GetRequiredService<OutboxProcessor>();

        int processedCount = await processor.ProcessBatchAsync(CancellationToken.None);

        processedCount.Should().Be(1);
        tracker.Invocations.Should().ContainSingle().Which.Should().Be("processed-item");

        await using AsyncServiceScope verifyScope = provider.CreateAsyncScope();
        TestOutboxDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
        OutboxMessage stored = await verifyDb.OutboxMessages.AsNoTracking().SingleAsync();
        stored.ProcessedOnUtc.Should().Be(processTime);
        stored.Error.Should().BeNull();
    }

    [Fact]
    public async Task OutboxProcessor_WhenHandlerThrows_RecordsErrorWithoutCrashingAndProcessesRemainingMessages()
    {
        var saveTime = new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
        var processTime = new DateTimeOffset(2026, 11, 26, 10, 0, 10, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(saveTime);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();

        var tracker = new HandlerExecutionTracker();
        await using ServiceProvider provider = BuildServiceProvider(
            connection,
            timeProvider,
            tracker,
            services =>
            {
                services.AddScoped<INotificationHandler<TestAggregateCreatedEvent>, FailingThenSucceedingHandler>();
            });

        var failingId = Guid.Parse("cccccccc-1111-1111-1111-111111111111");
        var succeedingId = Guid.Parse("cccccccc-2222-2222-2222-222222222222");

        await using (AsyncServiceScope seedScope = provider.CreateAsyncScope())
        {
            TestOutboxDbContext seedDb = seedScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
            await seedDb.Database.EnsureCreatedAsync();

            seedDb.TestAggregates.Add(TestAggregate.Create(failingId, "fail-first", saveTime));
            await seedDb.SaveChangesAsync();

            timeProvider.SetUtcNow(saveTime.AddSeconds(1));
            seedDb.TestAggregates.Add(TestAggregate.Create(succeedingId, "succeed-second", timeProvider.GetUtcNow()));
            await seedDb.SaveChangesAsync();
        }

        timeProvider.SetUtcNow(processTime);
        OutboxProcessor processor = provider.GetRequiredService<OutboxProcessor>();

        Func<Task> act = () => processor.ProcessBatchAsync(CancellationToken.None);
        await act.Should().NotThrowAsync();

        tracker.Invocations.Should().ContainSingle().Which.Should().Be("succeed-second");

        await using AsyncServiceScope verifyScope = provider.CreateAsyncScope();
        TestOutboxDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
        List<OutboxMessage> messages = await verifyDb.OutboxMessages
            .AsNoTracking()
            .ToListAsync();

        messages.Should().HaveCount(2);
        OutboxMessage failedMessage = messages.OrderBy(m => m.OccurredOnUtc).First();
        OutboxMessage succeededMessage = messages.OrderBy(m => m.OccurredOnUtc).Last();

        failedMessage.Error.Should().Contain("Simulated handler failure");
        failedMessage.ProcessedOnUtc.Should().BeNull();

        succeededMessage.Error.Should().BeNull();
        succeededMessage.ProcessedOnUtc.Should().Be(processTime);
    }

    [Fact]
    public async Task Inbox_SameMessageTwice_RunsOnce()
    {
        var occurredOnUtc = new DateTimeOffset(2026, 11, 26, 11, 0, 0, TimeSpan.Zero);
        var processedOnUtc = new DateTimeOffset(2026, 11, 26, 11, 0, 3, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(processedOnUtc);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();

        var tracker = new HandlerExecutionTracker();
        await using ServiceProvider provider = BuildServiceProvider(
            connection,
            timeProvider,
            tracker,
            services =>
            {
                services.AddIdempotentNotificationHandler<TestAggregateCreatedEvent, RecordingCreatedEventHandler>();
            });

        await using (AsyncServiceScope initScope = provider.CreateAsyncScope())
        {
            TestOutboxDbContext db = initScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
            await db.Database.EnsureCreatedAsync();
        }

        var eventId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var aggregateId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var duplicateEvent = new TestAggregateCreatedEvent(eventId, aggregateId, "idempotent-payload", occurredOnUtc);

        await using (AsyncServiceScope firstScope = provider.CreateAsyncScope())
        {
            IDispatcher dispatcher = firstScope.ServiceProvider.GetRequiredService<IDispatcher>();
            await dispatcher.PublishAsync(duplicateEvent);
        }

        await using (AsyncServiceScope secondScope = provider.CreateAsyncScope())
        {
            IDispatcher dispatcher = secondScope.ServiceProvider.GetRequiredService<IDispatcher>();
            await dispatcher.PublishAsync(duplicateEvent);
        }

        tracker.Invocations.Should().ContainSingle().Which.Should().Be("idempotent-payload");

        await using AsyncServiceScope verifyScope = provider.CreateAsyncScope();
        TestOutboxDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
        List<InboxMessage> inboxRecords = await verifyDb.InboxMessages.AsNoTracking().ToListAsync();

        inboxRecords.Should().ContainSingle();
        inboxRecords[0].MessageId.Should().Be(eventId);
        inboxRecords[0].HandlerName.Should().Contain(nameof(RecordingCreatedEventHandler));
        inboxRecords[0].ProcessedOnUtc.Should().Be(processedOnUtc);
    }

    [Fact]
    public async Task Inbox_DifferentHandlersForSameMessage_EachRunsOnce()
    {
        var occurredOnUtc = new DateTimeOffset(2026, 11, 26, 11, 10, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(occurredOnUtc);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();

        var tracker = new HandlerExecutionTracker();
        await using ServiceProvider provider = BuildServiceProvider(
            connection,
            timeProvider,
            tracker,
            services =>
            {
                services.AddIdempotentNotificationHandler<TestAggregateCreatedEvent, RecordingCreatedEventHandler>();
                services.AddIdempotentNotificationHandler<TestAggregateCreatedEvent, SecondaryCreatedEventHandler>();
            });

        await using (AsyncServiceScope initScope = provider.CreateAsyncScope())
        {
            TestOutboxDbContext db = initScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
            await db.Database.EnsureCreatedAsync();
        }

        var sharedEvent = new TestAggregateCreatedEvent(
            Guid.Parse("12121212-1212-1212-1212-121212121212"),
            Guid.Parse("34343434-3434-3434-3434-343434343434"),
            "fanout",
            occurredOnUtc);

        await using (AsyncServiceScope scope1 = provider.CreateAsyncScope())
        {
            await scope1.ServiceProvider.GetRequiredService<IDispatcher>().PublishAsync(sharedEvent);
        }

        await using (AsyncServiceScope scope2 = provider.CreateAsyncScope())
        {
            await scope2.ServiceProvider.GetRequiredService<IDispatcher>().PublishAsync(sharedEvent);
        }

        tracker.Invocations.Should().BeEquivalentTo("fanout", "secondary:fanout");

        await using AsyncServiceScope verifyScope = provider.CreateAsyncScope();
        TestOutboxDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
        List<InboxMessage> records = await verifyDb.InboxMessages.AsNoTracking().ToListAsync();
        records.Should().HaveCount(2);
    }

    [Fact]
    public async Task Inbox_DuplicateMessageAndHandlerInDatabase_ShouldEnforceUniqueConstraint()
    {
        var occurredOnUtc = new DateTimeOffset(2026, 11, 26, 11, 20, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(occurredOnUtc);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();
        await using TestOutboxDbContext dbContext = CreateDbContext(connection, timeProvider);
        await dbContext.Database.EnsureCreatedAsync();

        var sharedMessageId = Guid.Parse("56565656-5656-5656-5656-565656565656");
        dbContext.InboxMessages.Add(new InboxMessage(
            Guid.NewGuid(),
            sharedMessageId,
            "SameHandler",
            "SampleType",
            "{}",
            occurredOnUtc));
        await dbContext.SaveChangesAsync();

        dbContext.InboxMessages.Add(new InboxMessage(
            Guid.NewGuid(),
            sharedMessageId,
            "SameHandler",
            "SampleType",
            "{}",
            occurredOnUtc));

        Func<Task> act = () => dbContext.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task TransactionRollback_ShouldLeaveZeroOutboxMessagesAndZeroEntities_Inv16()
    {
        var saveTime = new DateTimeOffset(2026, 11, 26, 11, 30, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(saveTime);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();

        await using (TestOutboxDbContext writeContext = CreateDbContext(connection, timeProvider))
        {
            await writeContext.Database.EnsureCreatedAsync();

            await using IDbContextTransaction transaction = await writeContext.Database.BeginTransactionAsync();

            var aggregate = TestAggregate.Create(
                Guid.Parse("78787878-7878-7878-7878-787878787878"),
                "rolled-back-entity",
                saveTime);
            writeContext.TestAggregates.Add(aggregate);

            await writeContext.SaveChangesAsync();

            // Within uncommitted transaction, interceptor generated an outbox message
            int inTxOutboxCount = await writeContext.OutboxMessages.CountAsync();
            inTxOutboxCount.Should().Be(1);

            await transaction.RollbackAsync();
        }

        await using TestOutboxDbContext verifyContext = CreateDbContext(connection, timeProvider);
        int persistedEntities = await verifyContext.TestAggregates.AsNoTracking().CountAsync();
        int persistedOutboxMessages = await verifyContext.OutboxMessages.AsNoTracking().CountAsync();

        persistedEntities.Should().Be(0);
        persistedOutboxMessages.Should().Be(0);
    }

    [Fact]
    public async Task OutboxToInboxEndToEnd_DuplicateOutboxDelivery_ExecutesHandlerOnce()
    {
        var saveTime = new DateTimeOffset(2026, 11, 26, 11, 45, 0, TimeSpan.Zero);
        var processTime = new DateTimeOffset(2026, 11, 26, 11, 45, 5, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(saveTime);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();

        var tracker = new HandlerExecutionTracker();
        await using ServiceProvider provider = BuildServiceProvider(
            connection,
            timeProvider,
            tracker,
            services =>
            {
                services.AddIdempotentNotificationHandler<TestAggregateCreatedEvent, RecordingCreatedEventHandler>();
            });

        OutboxMessage firstOutbox;
        await using (AsyncServiceScope seedScope = provider.CreateAsyncScope())
        {
            TestOutboxDbContext seedDb = seedScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
            await seedDb.Database.EnsureCreatedAsync();

            var aggregate = TestAggregate.Create(
                Guid.Parse("90909090-9090-9090-9090-909090909090"),
                "end-to-end-once",
                saveTime);
            seedDb.TestAggregates.Add(aggregate);
            await seedDb.SaveChangesAsync();

            firstOutbox = await seedDb.OutboxMessages.AsNoTracking().SingleAsync();
        }

        timeProvider.SetUtcNow(processTime);
        OutboxProcessor processor = provider.GetRequiredService<OutboxProcessor>();
        int firstBatch = await processor.ProcessBatchAsync(CancellationToken.None);
        firstBatch.Should().Be(1);

        // Simulate duplicate delivery of the same EventId via a second outbox record
        await using (AsyncServiceScope dupScope = provider.CreateAsyncScope())
        {
            TestOutboxDbContext dupDb = dupScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
            dupDb.OutboxMessages.Add(new OutboxMessage(
                Guid.NewGuid(),
                firstOutbox.Type,
                firstOutbox.Content,
                saveTime.AddSeconds(1)));
            await dupDb.SaveChangesAsync();
        }

        int secondBatch = await processor.ProcessBatchAsync(CancellationToken.None);
        secondBatch.Should().Be(1);

        tracker.Invocations.Should().ContainSingle().Which.Should().Be("end-to-end-once");

        await using AsyncServiceScope verifyScope = provider.CreateAsyncScope();
        TestOutboxDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
        (await verifyDb.InboxMessages.AsNoTracking().CountAsync()).Should().Be(1);
        (await verifyDb.OutboxMessages.AsNoTracking().CountAsync(m => m.ProcessedOnUtc != null)).Should().Be(2);
    }

    [Fact]
    public async Task SaveChanges_WhenDatabaseThrows_ShouldPreserveDomainEventsAndAllowCleanRetry()
    {
        var saveTime = new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(saveTime);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();
        await using TestOutboxDbContext dbContext = CreateDbContext(connection, timeProvider);
        await dbContext.Database.EnsureCreatedAsync();

        var existingId = Guid.Parse("10101010-1010-1010-1010-101010101010");
        dbContext.TestAggregates.Add(TestAggregate.Create(existingId, "existing-row", saveTime));
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();

        // Trigger a primary-key DbUpdateException on SaveChangesAsync
        var conflictingAggregate = TestAggregate.Create(existingId, "conflicting-row", saveTime);
        Guid preservedEventId = conflictingAggregate.DomainEvents.Single().EventId;
        dbContext.TestAggregates.Add(conflictingAggregate);

        Func<Task> failedSave = () => dbContext.SaveChangesAsync();
        await failedSave.Should().ThrowAsync<DbUpdateException>();

        // DomainEvents MUST remain intact when SaveChanges fails
        conflictingAggregate.DomainEvents.Should().ContainSingle()
            .Which.EventId.Should().Be(preservedEventId);

        // Detach the failed entity and retry with a valid non-conflicting entity on the same DbContext
        dbContext.Entry(conflictingAggregate).State = EntityState.Detached;
        var validAggregate = TestAggregate.Create(
            Guid.Parse("20202020-2020-2020-2020-202020202020"),
            "recovered-row",
            saveTime);
        dbContext.TestAggregates.Add(validAggregate);

        await dbContext.SaveChangesAsync();
        validAggregate.DomainEvents.Should().BeEmpty();

        List<OutboxMessage> outbox = await dbContext.OutboxMessages.AsNoTracking().ToListAsync();
        outbox.Should().HaveCount(2);
        outbox.Should().NotContain(m => m.Id == preservedEventId);
    }

    [Fact]
    public async Task OutboxProcessor_WhenFirstMessagePollutesDbContextWithDbUpdateError_IsolatesScopeAndCompletesSecondMessage()
    {
        var saveTime = new DateTimeOffset(2026, 11, 26, 12, 10, 0, TimeSpan.Zero);
        var processTime = new DateTimeOffset(2026, 11, 26, 12, 10, 5, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(saveTime);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();

        var tracker = new HandlerExecutionTracker();
        await using ServiceProvider provider = BuildServiceProvider(
            connection,
            timeProvider,
            tracker,
            services =>
            {
                services.AddScoped<INotificationHandler<TestAggregateCreatedEvent>, DbPollutingThenSucceedingHandler>();
            });

        await using (AsyncServiceScope seedScope = provider.CreateAsyncScope())
        {
            TestOutboxDbContext seedDb = seedScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
            await seedDb.Database.EnsureCreatedAsync();

            seedDb.TestAggregates.Add(TestAggregate.Create(
                Guid.Parse("30303030-1111-1111-1111-111111111111"),
                "pollute-db-first",
                saveTime));
            await seedDb.SaveChangesAsync();

            timeProvider.SetUtcNow(saveTime.AddSeconds(1));
            seedDb.TestAggregates.Add(TestAggregate.Create(
                Guid.Parse("30303030-2222-2222-2222-222222222222"),
                "clean-second",
                timeProvider.GetUtcNow()));
            await seedDb.SaveChangesAsync();
        }

        timeProvider.SetUtcNow(processTime);
        OutboxProcessor processor = provider.GetRequiredService<OutboxProcessor>();

        int processedCount = await processor.ProcessBatchAsync(CancellationToken.None);

        processedCount.Should().Be(1);
        tracker.Invocations.Should().ContainSingle().Which.Should().Be("clean-second");

        await using AsyncServiceScope verifyScope = provider.CreateAsyncScope();
        TestOutboxDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
        List<OutboxMessage> stored = await verifyDb.OutboxMessages
            .AsNoTracking()
            .ToListAsync();

        stored.Should().HaveCount(2);
        OutboxMessage first = stored.OrderBy(m => m.OccurredOnUtc).First();
        OutboxMessage second = stored.OrderBy(m => m.OccurredOnUtc).Last();

        first.ProcessedOnUtc.Should().BeNull();
        first.RetryCount.Should().Be(1);
        first.Error.Should().NotBeNullOrWhiteSpace();

        second.ProcessedOnUtc.Should().Be(processTime);
        second.RetryCount.Should().Be(0);
        second.Error.Should().BeNull();
    }

    [Fact]
    public async Task OutboxProcessor_PoisonMessageExceedingMaxRetries_IsSkippedOnSubsequentBatches()
    {
        var saveTime = new DateTimeOffset(2026, 11, 26, 12, 20, 0, TimeSpan.Zero);
        var processTime = new DateTimeOffset(2026, 11, 26, 12, 20, 5, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(saveTime);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();

        var tracker = new HandlerExecutionTracker();
        await using ServiceProvider provider = BuildServiceProvider(
            connection,
            timeProvider,
            tracker,
            services =>
            {
                services.Configure<OutboxOptions>(options => options.MaxRetries = 2);
                services.AddScoped<INotificationHandler<TestAggregateCreatedEvent>, AlwaysFailingUnlessHealthyHandler>();
            });

        await using (AsyncServiceScope seedScope = provider.CreateAsyncScope())
        {
            TestOutboxDbContext seedDb = seedScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
            await seedDb.Database.EnsureCreatedAsync();

            seedDb.TestAggregates.Add(TestAggregate.Create(
                Guid.Parse("40404040-1111-1111-1111-111111111111"),
                "poison-pill",
                saveTime));
            await seedDb.SaveChangesAsync();
        }

        timeProvider.SetUtcNow(processTime);
        OutboxProcessor processor = provider.GetRequiredService<OutboxProcessor>();

        (await processor.ProcessBatchAsync(CancellationToken.None)).Should().Be(0);
        (await processor.ProcessBatchAsync(CancellationToken.None)).Should().Be(0);

        // RetryCount reached MaxRetries (2): 3rd batch must skip poison message completely
        (await processor.ProcessBatchAsync(CancellationToken.None)).Should().Be(0);

        tracker.Invocations.Count(x => x == "attempt:poison-pill").Should().Be(2);

        // A new healthy message must still be processed without being blocked by the poison message
        await using (AsyncServiceScope healthySeedScope = provider.CreateAsyncScope())
        {
            TestOutboxDbContext healthyDb = healthySeedScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
            healthyDb.TestAggregates.Add(TestAggregate.Create(
                Guid.Parse("40404040-2222-2222-2222-222222222222"),
                "healthy-after-poison",
                saveTime.AddSeconds(2)));
            await healthyDb.SaveChangesAsync();
        }

        (await processor.ProcessBatchAsync(CancellationToken.None)).Should().Be(1);
        tracker.Invocations.Should().Contain("healthy-after-poison");
        tracker.Invocations.Count(x => x == "attempt:poison-pill").Should().Be(2);
    }

    [Fact]
    public async Task InboxStore_TryClaimAsync_HandlesDuplicatesCleanly_AndReleaseClaimAllowsRetry()
    {
        var occurredOnUtc = new DateTimeOffset(2026, 11, 26, 12, 30, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(occurredOnUtc);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();

        var tracker = new HandlerExecutionTracker();
        await using ServiceProvider provider = BuildServiceProvider(
            connection,
            timeProvider,
            tracker,
            services =>
            {
                services.AddIdempotentNotificationHandler<TestAggregateCreatedEvent, FailOnceThenSucceedHandler>();
            });

        await using (AsyncServiceScope initScope = provider.CreateAsyncScope())
        {
            TestOutboxDbContext initDb = initScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>();
            await initDb.Database.EnsureCreatedAsync();

            IInboxStore inboxStore = initScope.ServiceProvider.GetRequiredService<IInboxStore>();
            var directMessageId = Guid.Parse("50505050-1111-1111-1111-111111111111");

            bool firstClaim = await inboxStore.TryClaimAsync(new InboxMessage(
                Guid.NewGuid(),
                directMessageId,
                "AtomicHandler",
                "TypeA",
                "{}",
                occurredOnUtc));
            bool duplicateClaim = await inboxStore.TryClaimAsync(new InboxMessage(
                Guid.NewGuid(),
                directMessageId,
                "AtomicHandler",
                "TypeA",
                "{}",
                occurredOnUtc));

            firstClaim.Should().BeTrue();
            duplicateClaim.Should().BeFalse();

            // Duplicate claim must detach failed entry and keep ChangeTracker clean
            initDb.ChangeTracker.Entries<InboxMessage>()
                .Should().NotContain(e => e.State == EntityState.Added);
        }

        var retryableEvent = new TestAggregateCreatedEvent(
            Guid.Parse("50505050-2222-2222-2222-222222222222"),
            Guid.Parse("50505050-3333-3333-3333-333333333333"),
            "retry-after-failure",
            occurredOnUtc);

        await using (AsyncServiceScope failScope = provider.CreateAsyncScope())
        {
            IDispatcher dispatcher = failScope.ServiceProvider.GetRequiredService<IDispatcher>();
            Func<Task> failAct = () => dispatcher.PublishAsync(retryableEvent);
            await failAct.Should().ThrowAsync<InvalidOperationException>();
        }

        // Claim must have been released so retry succeeds exactly once
        await using (AsyncServiceScope retryScope = provider.CreateAsyncScope())
        {
            IDispatcher dispatcher = retryScope.ServiceProvider.GetRequiredService<IDispatcher>();
            await dispatcher.PublishAsync(retryableEvent);
        }

        await using (AsyncServiceScope duplicateScope = provider.CreateAsyncScope())
        {
            IDispatcher dispatcher = duplicateScope.ServiceProvider.GetRequiredService<IDispatcher>();
            await dispatcher.PublishAsync(retryableEvent);
        }

        tracker.Invocations.Should().ContainSingle().Which.Should().Be("succeeded:retry-after-failure");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddErrifyDispatcher_CombinedWithAddIdempotentNotificationHandler_ExecutesOnceRegardlessOfOrder(
        bool registerDispatcherFirst)
    {
        var occurredOnUtc = new DateTimeOffset(2026, 11, 26, 12, 40, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(occurredOnUtc);
        await using SqliteConnection connection = await CreateOpenSqliteConnectionAsync();

        var tracker = new HandlerExecutionTracker();
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(timeProvider);
        services.AddSingleton(tracker);
        services.AddDbContext<TestOutboxDbContext>(options => options.UseSqlite(connection));
        services.AddScoped<IOutboxDbContext>(sp => sp.GetRequiredService<TestOutboxDbContext>());
        services.AddScoped<IInboxStore, EfCoreInboxStore>();

        if (registerDispatcherFirst)
        {
            services.AddErrifyDispatcher(typeof(OutboxAndInboxTests).Assembly);
            services.AddIdempotentNotificationHandler<OrderInvariantTestEvent, OrderInvariantTestHandler>();
        }
        else
        {
            services.AddIdempotentNotificationHandler<OrderInvariantTestEvent, OrderInvariantTestHandler>();
            services.AddErrifyDispatcher(typeof(OutboxAndInboxTests).Assembly);
        }

        await using ServiceProvider provider = services.BuildServiceProvider();

        await using (AsyncServiceScope initScope = provider.CreateAsyncScope())
        {
            await initScope.ServiceProvider.GetRequiredService<TestOutboxDbContext>().Database.EnsureCreatedAsync();
        }

        var testEvent = new OrderInvariantTestEvent(
            Guid.Parse("60606060-6060-6060-6060-606060606060"),
            occurredOnUtc);

        await using (AsyncServiceScope scope1 = provider.CreateAsyncScope())
        {
            await scope1.ServiceProvider.GetRequiredService<IDispatcher>().PublishAsync(testEvent);
        }

        await using (AsyncServiceScope scope2 = provider.CreateAsyncScope())
        {
            await scope2.ServiceProvider.GetRequiredService<IDispatcher>().PublishAsync(testEvent);
        }

        tracker.Invocations.Should().ContainSingle().Which.Should().Be("order-invariant-handled");
    }

    private static async Task<SqliteConnection> CreateOpenSqliteConnectionAsync()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    private static TestOutboxDbContext CreateDbContext(SqliteConnection connection, TimeProvider timeProvider)
    {
        var interceptor = new OutboxSaveChangesInterceptor(timeProvider);
        DbContextOptions<TestOutboxDbContext> options = new DbContextOptionsBuilder<TestOutboxDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(interceptor)
            .Options;

        return new TestOutboxDbContext(options);
    }

    private static ServiceProvider BuildServiceProvider(
        SqliteConnection connection,
        TimeProvider timeProvider,
        HandlerExecutionTracker tracker,
        Action<IServiceCollection> configureHandlers)
    {
        var services = new ServiceCollection();
        services.AddSingleton(timeProvider);
        services.AddSingleton(tracker);
        services.AddSingleton(NullLogger<OutboxProcessor>.Instance);
        services.AddSingleton<Microsoft.Extensions.Logging.ILogger<OutboxProcessor>>(
            sp => sp.GetRequiredService<NullLogger<OutboxProcessor>>());

        services.AddDbContext<TestOutboxDbContext>((sp, options) =>
        {
            options.UseSqlite(connection)
                .AddInterceptors(sp.GetRequiredService<OutboxSaveChangesInterceptor>());
        });

        services.AddScoped<IOutboxDbContext>(sp => sp.GetRequiredService<TestOutboxDbContext>());
        services.AddErrifyOutboxInfrastructure();
        services.AddErrifyDispatcher(typeof(OutboxProcessor).Assembly);

        configureHandlers(services);

        return services.BuildServiceProvider();
    }

    private sealed class TestOutboxDbContext : DbContext, IOutboxDbContext
    {
        public TestOutboxDbContext(DbContextOptions<TestOutboxDbContext> options)
            : base(options)
        {
        }

        public DbSet<TestAggregate> TestAggregates => Set<TestAggregate>();

        public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

        public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<DateTimeOffset>()
                .HaveConversion<DateTimeOffsetToBinaryConverter>();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.ApplyOutboxInboxConfiguration();
            modelBuilder.Entity<TestAggregate>(builder =>
            {
                builder.HasKey(x => x.Id);
                builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
                builder.Ignore(x => x.DomainEvents);
            });
        }
    }

    private sealed class TestAggregate : AggregateRoot
    {
        private TestAggregate()
        {
            Name = string.Empty;
        }

        private TestAggregate(Guid id, string name)
            : base(id)
        {
            Name = name;
        }

        public string Name { get; private set; }

        public static TestAggregate Create(Guid id, string name, DateTimeOffset occurredOnUtc)
        {
            var aggregate = new TestAggregate(id, name);
            aggregate.RaiseDomainEvent(new TestAggregateCreatedEvent(Guid.NewGuid(), id, name, occurredOnUtc));
            return aggregate;
        }

        public static TestAggregate CreateWithGeneratedEventId(Guid id, string name, DateTimeOffset occurredOnUtc)
        {
            var aggregate = new TestAggregate(id, name);
            aggregate.RaiseDomainEvent(new AutoEventIdDomainEvent(id, name, occurredOnUtc));
            return aggregate;
        }
    }

    private sealed record AutoEventIdDomainEvent(
        Guid AggregateId,
        string Label,
        DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc);

    private sealed record TestAggregateCreatedEvent(
        Guid EventId,
        Guid AggregateId,
        string Name,
        DateTimeOffset OccurredOnUtc) : DomainEvent(EventId, OccurredOnUtc);

    private sealed class HandlerExecutionTracker
    {
        public List<string> Invocations { get; } = [];
    }

    private sealed class RecordingCreatedEventHandler(HandlerExecutionTracker tracker)
        : INotificationHandler<TestAggregateCreatedEvent>
    {
        public Task HandleAsync(TestAggregateCreatedEvent notification, CancellationToken cancellationToken = default)
        {
            tracker.Invocations.Add(notification.Name);
            return Task.CompletedTask;
        }
    }

    private sealed class SecondaryCreatedEventHandler(HandlerExecutionTracker tracker)
        : INotificationHandler<TestAggregateCreatedEvent>
    {
        public Task HandleAsync(TestAggregateCreatedEvent notification, CancellationToken cancellationToken = default)
        {
            tracker.Invocations.Add($"secondary:{notification.Name}");
            return Task.CompletedTask;
        }
    }

    private sealed class FailingThenSucceedingHandler(HandlerExecutionTracker tracker)
        : INotificationHandler<TestAggregateCreatedEvent>
    {
        public Task HandleAsync(TestAggregateCreatedEvent notification, CancellationToken cancellationToken = default)
        {
            if (notification.Name == "fail-first")
            {
                throw new InvalidOperationException("Simulated handler failure");
            }

            tracker.Invocations.Add(notification.Name);
            return Task.CompletedTask;
        }
    }

    private sealed class MutableFakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public void SetUtcNow(DateTimeOffset value)
        {
            _utcNow = value;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }

    private sealed class DbPollutingThenSucceedingHandler(
        TestOutboxDbContext dbContext,
        HandlerExecutionTracker tracker)
        : INotificationHandler<TestAggregateCreatedEvent>
    {
        public async Task HandleAsync(TestAggregateCreatedEvent notification, CancellationToken cancellationToken = default)
        {
            if (notification.Name == "pollute-db-first")
            {
                // Intentionally add a duplicate aggregate ID to pollute ChangeTracker and trigger DbUpdateException
                dbContext.TestAggregates.Add(TestAggregate.Create(
                    notification.AggregateId,
                    "duplicate-pk-to-pollute",
                    notification.OccurredOnUtc));
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            tracker.Invocations.Add(notification.Name);
        }
    }

    private sealed class AlwaysFailingUnlessHealthyHandler(HandlerExecutionTracker tracker)
        : INotificationHandler<TestAggregateCreatedEvent>
    {
        public Task HandleAsync(TestAggregateCreatedEvent notification, CancellationToken cancellationToken = default)
        {
            if (notification.Name == "poison-pill")
            {
                tracker.Invocations.Add("attempt:poison-pill");
                throw new InvalidOperationException("Persistent poison failure");
            }

            tracker.Invocations.Add(notification.Name);
            return Task.CompletedTask;
        }
    }

    private sealed class FailOnceThenSucceedHandler(HandlerExecutionTracker tracker)
        : INotificationHandler<TestAggregateCreatedEvent>
    {
        public Task HandleAsync(TestAggregateCreatedEvent notification, CancellationToken cancellationToken = default)
        {
            if (!tracker.Invocations.Contains("failed-once"))
            {
                tracker.Invocations.Add("failed-once");
                throw new InvalidOperationException("Transient first attempt failure");
            }

            tracker.Invocations.Remove("failed-once");
            tracker.Invocations.Add($"succeeded:{notification.Name}");
            return Task.CompletedTask;
        }
    }

    private sealed record OrderInvariantTestEvent(Guid EventId, DateTimeOffset OccurredOnUtc)
        : DomainEvent(EventId, OccurredOnUtc);

    private sealed class OrderInvariantTestHandler(HandlerExecutionTracker tracker)
        : INotificationHandler<OrderInvariantTestEvent>
    {
        public Task HandleAsync(OrderInvariantTestEvent notification, CancellationToken cancellationToken = default)
        {
            tracker.Invocations.Add("order-invariant-handled");
            return Task.CompletedTask;
        }
    }
}
