using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Errify.AdaptiveLearning.Contracts;
using Errify.Api.Infrastructure.Outbox;
using Errify.Gamification.Contracts;
using Errify.Identity.Infrastructure.Persistence;
using Errify.Notifications.Application.Models;
using Errify.Notifications.Domain.Enums;
using Errify.Notifications.Infrastructure.Persistence;
using Errify.Notifications.Infrastructure.SignalR;
using Errify.SharedKernel.Messaging;
using Errify.UserProfile.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Errify.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("Invariant", "INV-16")]
public sealed class NotificationsApiAndOutboxTests : IClassFixture<PostgresContainerFixture>, IAsyncLifetime
{
    private const string TestJwtIssuer = "Errify.IntegrationTests";
    private const string TestJwtAudience = "Errify.Clients";
    private const string TestJwtSigningKey = "errify-super-secure-integration-test-signing-key-2026";

    private static readonly JsonSerializerOptions WebJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly PostgresContainerFixture _postgres;
    private WebApplicationFactory<Program>? _factory;

    public NotificationsApiAndOutboxTests(PostgresContainerFixture postgres)
    {
        _postgres = postgres;
    }

    public async Task InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:Postgres", _postgres.ConnectionString);
                builder.UseSetting("Jwt:Issuer", TestJwtIssuer);
                builder.UseSetting("Jwt:Audience", TestJwtAudience);
                builder.UseSetting("Jwt:SigningKey", TestJwtSigningKey);
                builder.UseSetting("Jwt:AccessTokenMinutes", "15");
                builder.UseSetting("Jwt:RefreshTokenDays", "7");
                builder.ConfigureServices(services =>
                {
                    services.Configure<OutboxOptions>(options => options.EnableBackgroundPolling = false);
                });
            });

        using IServiceScope scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<UserProfileDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().Database.MigrateAsync();

        await _postgres.ResetDatabaseAsync();
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task EndToEnd_IntegrationEvents_InboxIdempotency_SignalRNegotiate_And_RestApi_ShouldWork()
    {
        // 1. Anonymous REST & SignalR Hub negotiate must return 401
        using (HttpClient anonymous = _factory!.CreateClient())
        {
            HttpResponseMessage unauthRest = await anonymous.GetAsync("/api/v1/notifications");
            unauthRest.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

            HttpResponseMessage unauthHub = await anonymous.PostAsync(
                $"{NotificationHub.HubPath}/negotiate?negotiateVersion=1",
                content: null);
            unauthHub.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        // 2. Register & Login Learner A (cookie auth) and Learner B (IDOR check)
        using HttpClient learnerAClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        });
        using HttpClient learnerBClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        });

        Guid learnerAId = await RegisterAndLoginAsync(learnerAClient, "notify.a@errify.vn");
        _ = await RegisterAndLoginAsync(learnerBClient, "notify.b@errify.vn");

        // 3. Verify SignalR Hub negotiate succeeds with Auth Cookie AND with ?access_token query fallback
        HttpResponseMessage hubCookieResp = await learnerAClient.PostAsync(
            $"{NotificationHub.HubPath}/negotiate?negotiateVersion=1",
            content: null);
        hubCookieResp.StatusCode.Should().Be(HttpStatusCode.OK);

        using (HttpClient queryTokenClient = _factory.CreateClient())
        {
            string jwt = CreateSignedJwt(learnerAId, "Learner");
            HttpResponseMessage hubQueryResp = await queryTokenClient.PostAsync(
                $"{NotificationHub.HubPath}/negotiate?negotiateVersion=1&access_token={Uri.EscapeDataString(jwt)}",
                content: null);
            hubQueryResp.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // 4. Publish DailyReviewQueueGeneratedEvent & StreakAtRiskEvent via IDispatcher (Inbox Idempotency INV-16)
        Guid dailyEventId = Guid.NewGuid();
        Guid streakEventId = Guid.NewGuid();
        DateTimeOffset baseTime = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            IDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

            var dailyEvent = new DailyReviewQueueGeneratedEvent(
                dailyEventId,
                Guid.NewGuid(),
                learnerAId,
                new DateOnly(2026, 11, 26),
                12,
                baseTime);

            var streakEvent = new StreakAtRiskEvent(
                streakEventId,
                learnerAId,
                5,
                baseTime.AddMinutes(1));

            await dispatcher.PublishAsync(dailyEvent, CancellationToken.None);
            await dispatcher.PublishAsync(streakEvent, CancellationToken.None);

            // Re-publish dailyEvent with identical EventId: Inbox must ignore duplicate
            await dispatcher.PublishAsync(dailyEvent, CancellationToken.None);

            OutboxDbContext outboxDb = scope.ServiceProvider.GetRequiredService<OutboxDbContext>();
            int dailyInboxCount = await outboxDb.InboxMessages
                .CountAsync(i => i.MessageId == dailyEventId);
            dailyInboxCount.Should().Be(1);
        }

        // 5. GET /api/v1/notifications returns exactly 2 records for Learner A
        HttpResponseMessage listResp = await learnerAClient.GetAsync("/api/v1/notifications");
        listResp.StatusCode.Should().Be(HttpStatusCode.OK);
        List<NotificationDto>? notifications =
            await listResp.Content.ReadFromJsonAsync<List<NotificationDto>>(WebJsonOptions);

        notifications.Should().NotBeNull();
        notifications!.Should().HaveCount(2);
        notifications.Should().ContainSingle(n => n.Type == NotificationType.AdaptiveLearning && !n.IsRead);
        notifications.Should().ContainSingle(n => n.Type == NotificationType.Gamification && !n.IsRead);

        Guid targetNotificationId = notifications![0].Id;

        // 6. IDOR check: Learner B cannot mark Learner A's notification as read -> 404 NotFound
        HttpResponseMessage idorResp = await learnerBClient.PatchAsync(
            $"/api/v1/notifications/{targetNotificationId}/read",
            content: null);
        idorResp.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // 7. Learner A marks notification as read -> 200 OK with IsRead = true
        HttpResponseMessage markResp = await learnerAClient.PatchAsync(
            $"/api/v1/notifications/{targetNotificationId}/read",
            content: null);
        markResp.StatusCode.Should().Be(HttpStatusCode.OK);

        NotificationDto? updated = await markResp.Content.ReadFromJsonAsync<NotificationDto>(WebJsonOptions);
        updated.Should().NotBeNull();
        updated!.IsRead.Should().BeTrue();
        updated.ReadAtUtc.Should().NotBeNull();

        // 8. Re-query GET /api/v1/notifications confirms persisted state
        List<NotificationDto>? afterMark = await learnerAClient.GetFromJsonAsync<List<NotificationDto>>(
            "/api/v1/notifications",
            WebJsonOptions);
        afterMark.Should().NotBeNull();
        afterMark!.Single(n => n.Id == targetNotificationId).IsRead.Should().BeTrue();
    }

    private static async Task<Guid> RegisterAndLoginAsync(HttpClient client, string email)
    {
        HttpResponseMessage regResp = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { Email = email, Password = "StrongPassword123!" });
        regResp.StatusCode.Should().Be(HttpStatusCode.Created);

        JsonDocument regDoc = JsonDocument.Parse(await regResp.Content.ReadAsStringAsync());
        Guid userId = regDoc.RootElement.GetProperty("userId").GetGuid();

        HttpResponseMessage loginResp = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = email, Password = "StrongPassword123!" });
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);

        return userId;
    }

    private static string CreateSignedJwt(Guid userId, string role)
    {
        byte[] keyBytes = Encoding.UTF8.GetBytes(TestJwtSigningKey);
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(keyBytes),
            SecurityAlgorithms.HmacSha256);

        DateTimeOffset now = TimeProvider.System.GetUtcNow();
        Claim[] claims =
        [
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("role", role)
        ];

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = TestJwtIssuer,
            Audience = TestJwtAudience,
            Subject = new ClaimsIdentity(claims),
            NotBefore = now.UtcDateTime.AddMinutes(-1),
            IssuedAt = now.UtcDateTime.AddMinutes(-1),
            Expires = now.UtcDateTime.AddMinutes(10),
            SigningCredentials = credentials
        };

        var handler = new JwtSecurityTokenHandler { SetDefaultTimesOnTokenCreation = false };
        return handler.WriteToken(handler.CreateToken(descriptor));
    }
}
