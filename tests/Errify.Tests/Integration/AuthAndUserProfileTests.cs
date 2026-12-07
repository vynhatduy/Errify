using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Errify.Api.Infrastructure.Outbox;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Domain.Entities;
using Errify.Identity.Infrastructure.Persistence;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Outbox;
using Errify.UserProfile.Domain.Enums;
using Errify.UserProfile.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Errify.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("Invariant", "INV-09")]
[Trait("Invariant", "INV-16")]
public sealed class AuthAndUserProfileTests : IClassFixture<PostgresContainerFixture>, IAsyncLifetime
{
    private readonly PostgresContainerFixture _postgres;
    private readonly InMemoryVerificationNotifier _verificationSink = new();
    private WebApplicationFactory<Program>? _factory;

    public AuthAndUserProfileTests(PostgresContainerFixture postgres)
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
                builder.UseSetting("Jwt:Issuer", "Errify.IntegrationTests");
                builder.UseSetting("Jwt:Audience", "Errify.Clients");
                builder.UseSetting("Jwt:SigningKey", "errify-super-secure-integration-test-signing-key-2026");
                builder.UseSetting("Jwt:AccessTokenMinutes", "15");
                builder.UseSetting("Jwt:RefreshTokenDays", "7");
                builder.UseSetting("Email:RequireEmailVerification", "true");
                builder.UseSetting("RateLimiting:LoginPermitLimit", "100");
                builder.ConfigureServices(services =>
                {
                    services.Configure<OutboxOptions>(options => options.EnableBackgroundPolling = false);
                    services.RemoveAll<IEmailVerificationNotifier>();
                    services.AddSingleton<IEmailVerificationNotifier>(_verificationSink);
                });
            });

        using IServiceScope scope = _factory.Services.CreateScope();
        OutboxDbContext outboxDb = scope.ServiceProvider.GetRequiredService<OutboxDbContext>();
        IdentityDbContext identityDb = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        UserProfileDbContext userProfileDb = scope.ServiceProvider.GetRequiredService<UserProfileDbContext>();

        await outboxDb.Database.MigrateAsync();
        await identityDb.Database.MigrateAsync();
        await userProfileDb.Database.MigrateAsync();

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
    public async Task EndToEnd_Register_OutboxProfileCreation_Verify_Lockout_Login_Settings_RefreshReuse_Logout_And_Idor()
    {
        using HttpClient clientA = CreateHttpsCookieClient();

        // 1. Register without requiring age -> 201 Created, MUST NOT leak verificationToken in HTTP response
        HttpResponseMessage registerResponse = await clientA.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { Email = "learner.a@errify.vn", Password = "StrongPassword123!" });

        registerResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        string rawRegisterJson = await registerResponse.Content.ReadAsStringAsync();
        rawRegisterJson.ToLowerInvariant().Should().NotContain("verificationtoken");

        RegisterPayload? registeredA = JsonSerializer.Deserialize<RegisterPayload>(
            rawRegisterJson,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        registeredA.Should().NotBeNull();
        registeredA!.Email.Should().Be("learner.a@errify.vn");

        string capturedVerificationToken = _verificationSink.GetLatestToken("learner.a@errify.vn");
        capturedVerificationToken.Should().NotBeNullOrWhiteSpace();

        using (IServiceScope verifyOutboxScope = _factory!.Services.CreateScope())
        {
            IdentityDbContext identityDb = verifyOutboxScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            OutboxDbContext outboxDb = verifyOutboxScope.ServiceProvider.GetRequiredService<OutboxDbContext>();

            (await identityDb.Users.CountAsync()).Should().Be(1);
            OutboxMessage outbox = await outboxDb.OutboxMessages.SingleAsync();
            outbox.ProcessedOnUtc.Should().BeNull();
            outbox.Type.Should().Contain("UserRegisteredIntegrationEvent");
        }

        // 2. Process Outbox -> Idempotent Inbox creates default UserProfile (INV-09 all privacy flags false)
        OutboxProcessor processor = _factory!.Services.GetRequiredService<OutboxProcessor>();
        int processed = await processor.ProcessBatchAsync(CancellationToken.None);
        processed.Should().Be(1);

        using (IServiceScope verifyProfileScope = _factory.Services.CreateScope())
        {
            UserProfileDbContext profileDb = verifyProfileScope.ServiceProvider.GetRequiredService<UserProfileDbContext>();
            OutboxDbContext outboxDb = verifyProfileScope.ServiceProvider.GetRequiredService<OutboxDbContext>();

            var profile = await profileDb.UserProfiles.SingleAsync(p => p.Id == registeredA.UserId);
            profile.Settings.UiLanguage.Should().Be("vi");
            profile.Settings.ExplanationLanguage.Should().Be("vi");
            profile.Settings.ToneMode.Should().Be(ToneMode.Gentle);
            profile.Settings.DifficultyPreset.Should().Be(DifficultyPreset.Easy);
            profile.Settings.TimeZone.Should().Be("Asia/Ho_Chi_Minh");

            profile.PrivacySettings.ProfilePublic.Should().BeFalse();
            profile.PrivacySettings.ShowFavoriteMistakes.Should().BeFalse();
            profile.PrivacySettings.ShowTitles.Should().BeFalse();
            profile.PrivacySettings.LeaderboardOptIn.Should().BeFalse();

            (await outboxDb.InboxMessages.CountAsync()).Should().Be(1);
        }

        // 3. Verify email using token captured via IEmailVerificationNotifier sink
        HttpResponseMessage verifyResponse = await clientA.PostAsJsonAsync(
            "/api/v1/auth/verify-email",
            new { Email = "learner.a@errify.vn", Token = capturedVerificationToken });
        verifyResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Fail login 5 times -> Lockout triggered
        await clientA.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { Email = "lockout.user@errify.vn", Password = "ValidPassword123!" });

        for (int attempt = 1; attempt <= 5; attempt++)
        {
            HttpResponseMessage badLogin = await clientA.PostAsJsonAsync(
                "/api/v1/auth/login",
                new { Email = "lockout.user@errify.vn", Password = "WrongPassword!" });
            badLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        HttpResponseMessage lockedAttempt = await clientA.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = "lockout.user@errify.vn", Password = "ValidPassword123!" });
        lockedAttempt.StatusCode.Should().Be(HttpStatusCode.Locked);

        // 5. Login User A -> 200 OK with HttpOnly, Secure, SameSite=Strict cookies
        HttpResponseMessage loginResponse = await clientA.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = "learner.a@errify.vn", Password = "StrongPassword123!" });
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        List<string> setCookies = loginResponse.Headers.GetValues("Set-Cookie").ToList();
        string accessSetCookie = setCookies.Single(c => c.StartsWith("errify_access_token=", StringComparison.Ordinal));
        string refreshSetCookie = setCookies.Single(c => c.StartsWith("errify_refresh_token=", StringComparison.Ordinal));

        AssertSecureStrictHttpOnlyCookie(accessSetCookie);
        AssertSecureStrictHttpOnlyCookie(refreshSetCookie);

        string initialRefreshTokenValue = ExtractCookieValue(refreshSetCookie, "errify_refresh_token");

        // 6. Unauthenticated request returns 401; authenticated GET /me & PATCH /settings & /privacy succeed
        using (HttpClient anonymousClient = CreateHttpsCookieClient())
        {
            HttpResponseMessage unauth = await anonymousClient.GetAsync("/api/v1/users/me");
            unauth.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        HttpResponseMessage meResponse = await clientA.GetAsync("/api/v1/users/me");
        meResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        UserProfilePayload? mePayload = await meResponse.Content.ReadFromJsonAsync<UserProfilePayload>();
        mePayload.Should().NotBeNull();
        mePayload!.UserId.Should().Be(registeredA.UserId);
        mePayload.PrivacySettings.ProfilePublic.Should().BeFalse();

        // Invalid TimeZone -> 422 RFC 7807 ProblemDetails
        HttpResponseMessage invalidSettingsResp = await clientA.PatchAsJsonAsync(
            "/api/v1/users/me/settings",
            new
            {
                UiLanguage = "vi",
                ExplanationLanguage = "vi",
                ToneMode = ToneMode.Direct,
                DifficultyPreset = DifficultyPreset.Medium,
                TimeZone = "Invalid/NoSuchTimeZone"
            });
        invalidSettingsResp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        invalidSettingsResp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        using (JsonDocument invalidJson = JsonDocument.Parse(await invalidSettingsResp.Content.ReadAsStringAsync()))
        {
            invalidJson.RootElement.GetProperty("errorCode").GetString().Should().Be("UserProfile.InvalidTimeZone");
        }

        // Valid settings & privacy updates
        HttpResponseMessage validSettingsResp = await clientA.PatchAsJsonAsync(
            "/api/v1/users/me/settings",
            new
            {
                UiLanguage = "en",
                ExplanationLanguage = "vi",
                ToneMode = ToneMode.Direct,
                DifficultyPreset = DifficultyPreset.Hard,
                TimeZone = "UTC"
            });
        validSettingsResp.StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage privacyResp = await clientA.PatchAsJsonAsync(
            "/api/v1/users/me/privacy",
            new
            {
                ProfilePublic = true,
                ShowFavoriteMistakes = false,
                ShowTitles = true,
                LeaderboardOptIn = false
            });
        privacyResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 7. IDOR Check: User B authenticates and cannot affect User A's profile even if passing UserId in payload
        using HttpClient clientB = CreateHttpsCookieClient();
        HttpResponseMessage registerB = await clientB.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { Email = "learner.b@errify.vn", Password = "StrongPassword123!" });
        registerB.StatusCode.Should().Be(HttpStatusCode.Created);
        RegisterPayload? registeredB = await registerB.Content.ReadFromJsonAsync<RegisterPayload>();
        await processor.ProcessBatchAsync(CancellationToken.None);

        string verificationTokenB = _verificationSink.GetLatestToken("learner.b@errify.vn");
        HttpResponseMessage verifyB = await clientB.PostAsJsonAsync(
            "/api/v1/auth/verify-email",
            new { Email = "learner.b@errify.vn", Token = verificationTokenB });
        verifyB.StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage loginB = await clientB.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = "learner.b@errify.vn", Password = "StrongPassword123!" });
        loginB.StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage bAttemptUpdate = await clientB.PatchAsJsonAsync(
            "/api/v1/users/me/privacy",
            new
            {
                UserId = registeredA.UserId,
                ProfilePublic = false,
                ShowFavoriteMistakes = true,
                ShowTitles = false,
                LeaderboardOptIn = true
            });
        bAttemptUpdate.StatusCode.Should().Be(HttpStatusCode.OK);

        UserProfilePayload? bProfile = await clientB.GetFromJsonAsync<UserProfilePayload>("/api/v1/users/me");
        bProfile!.UserId.Should().Be(registeredB!.UserId);
        bProfile.PrivacySettings.LeaderboardOptIn.Should().BeTrue();

        UserProfilePayload? aProfileStillIntact = await clientA.GetFromJsonAsync<UserProfilePayload>("/api/v1/users/me");
        aProfileStillIntact!.UserId.Should().Be(registeredA.UserId);
        aProfileStillIntact.Settings.UiLanguage.Should().Be("en");
        aProfileStillIntact.PrivacySettings.ProfilePublic.Should().BeTrue();
        aProfileStillIntact.PrivacySettings.LeaderboardOptIn.Should().BeFalse();

        // 8. Refresh Token Rotation + Reuse Detection
        HttpResponseMessage refreshResp = await clientA.PostAsync("/api/v1/auth/refresh", content: null);
        refreshResp.StatusCode.Should().Be(HttpStatusCode.OK);
        List<string> rotatedCookies = refreshResp.Headers.GetValues("Set-Cookie").ToList();
        string rotatedRefreshCookie = rotatedCookies.Single(c => c.StartsWith("errify_refresh_token=", StringComparison.Ordinal));
        string rotatedRefreshTokenValue = ExtractCookieValue(rotatedRefreshCookie, "errify_refresh_token");
        rotatedRefreshTokenValue.Should().NotBe(initialRefreshTokenValue);

        // Attacker replays old revoked refresh token -> 401 Identity.RefreshTokenReused & revokes entire family
        using (HttpClient attackerClient = CreateHttpsCookieClient(useCookies: false))
        {
            using var reuseRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
            reuseRequest.Headers.Add("Cookie", $"errify_refresh_token={initialRefreshTokenValue}");

            HttpResponseMessage reuseResp = await attackerClient.SendAsync(reuseRequest);
            reuseResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

            using JsonDocument reuseJson = JsonDocument.Parse(await reuseResp.Content.ReadAsStringAsync());
            reuseJson.RootElement.GetProperty("errorCode").GetString().Should().Be("Identity.RefreshTokenReused");
        }

        // Now even the previously rotated token in the same family must be rejected
        HttpResponseMessage postReuseAttempt = await clientA.PostAsync("/api/v1/auth/refresh", content: null);
        postReuseAttempt.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 9. Logout -> 204 No Content and expires/clears cookies
        HttpResponseMessage logoutResp = await clientB.PostAsync("/api/v1/auth/logout", content: null);
        logoutResp.StatusCode.Should().Be(HttpStatusCode.NoContent);

        List<string> logoutSetCookies = logoutResp.Headers.GetValues("Set-Cookie").ToList();
        logoutSetCookies.Should().Contain(c => c.StartsWith("errify_access_token=;", StringComparison.Ordinal));
        logoutSetCookies.Should().Contain(c => c.StartsWith("errify_refresh_token=;", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Refresh_WhenConcurrentUpdateTriggersPostgresXminConflict_Returns409ProblemDetailsAndPreservesCookies()
    {
        await _postgres.ResetDatabaseAsync();

        var raceInterceptor = new ConcurrentRefreshRaceInterceptor(_postgres.ConnectionString);
        using WebApplicationFactory<Program> raceFactory = _factory!.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<SaveChangesInterceptor>(raceInterceptor);
            });
        });

        using HttpClient client = raceFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        });

        await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { Email = "race@errify.vn", Password = "StrongPassword123!" });

        HttpResponseMessage loginResp = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = "race@errify.vn", Password = "StrongPassword123!" });
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // 1. Direct DB-level xmin concurrency verification across two independent IdentityDbContext instances
        using (IServiceScope scope1 = raceFactory.Services.CreateScope())
        using (IServiceScope scope2 = raceFactory.Services.CreateScope())
        {
            IdentityDbContext db1 = scope1.ServiceProvider.GetRequiredService<IdentityDbContext>();
            IdentityDbContext db2 = scope2.ServiceProvider.GetRequiredService<IdentityDbContext>();
            IIdentityUnitOfWork uow1 = scope1.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>();
            IIdentityUnitOfWork uow2 = scope2.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>();

            User user1 = await db1.Users.SingleAsync(u => u.NormalizedEmail == "RACE@ERRIFY.VN");
            User user2 = await db2.Users.SingleAsync(u => u.NormalizedEmail == "RACE@ERRIFY.VN");

            user1.VerifyEmail();
            await uow1.SaveChangesAsync();

            user2.RecordFailedLogin(new DateTimeOffset(2026, 11, 26, 16, 0, 0, TimeSpan.Zero));
            Func<Task> staleUpdateAct = () => uow2.SaveChangesAsync();
            await staleUpdateAct.Should().ThrowAsync<ConcurrencyConflictException>();
        }

        // 2. End-to-end HTTP POST /api/v1/auth/refresh hitting real PostgreSQL xmin conflict -> 409 Conflict RFC 7807
        raceInterceptor.Arm();
        HttpResponseMessage refreshConflictResp = await client.PostAsync("/api/v1/auth/refresh", content: null);

        refreshConflictResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        refreshConflictResp.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        refreshConflictResp.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? setCookieValues)
            .Should().BeFalse("transient 409 conflict must not clear valid client cookies");

        using JsonDocument conflictJson = JsonDocument.Parse(await refreshConflictResp.Content.ReadAsStringAsync());
        conflictJson.RootElement.GetProperty("status").GetInt32().Should().Be(409);
        conflictJson.RootElement.GetProperty("errorCode").GetString().Should().Be("Identity.ConcurrencyConflict");
    }

    private HttpClient CreateHttpsCookieClient(bool useCookies = true)
    {
        return _factory!.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = useCookies
        });
    }

    private static void AssertSecureStrictHttpOnlyCookie(string setCookieHeader)
    {
        string lower = setCookieHeader.ToLowerInvariant();
        lower.Should().Contain("httponly");
        lower.Should().Contain("secure");
        lower.Should().Contain("samesite=strict");
    }

    private static string ExtractCookieValue(string setCookieHeader, string cookieName)
    {
        string prefix = $"{cookieName}=";
        int start = setCookieHeader.IndexOf(prefix, StringComparison.Ordinal);
        start.Should().BeGreaterThanOrEqualTo(0);
        int valueStart = start + prefix.Length;
        int end = setCookieHeader.IndexOf(';', valueStart);
        return end < 0
            ? setCookieHeader[valueStart..]
            : setCookieHeader[valueStart..end];
    }

    private sealed class InMemoryVerificationNotifier : IEmailVerificationNotifier
    {
        private readonly ConcurrentDictionary<string, string> _tokens = new(StringComparer.OrdinalIgnoreCase);

        public Task NotifyAsync(
            Guid userId,
            string email,
            string verificationToken,
            CancellationToken cancellationToken = default)
        {
            _tokens[email] = verificationToken;
            return Task.CompletedTask;
        }

        public string GetLatestToken(string email)
        {
            return _tokens.TryGetValue(email, out string? token)
                ? token
                : throw new InvalidOperationException($"No verification token was recorded for '{email}'.");
        }
    }

    private sealed class ConcurrentRefreshRaceInterceptor : SaveChangesInterceptor
    {
        private readonly string _connectionString;
        private int _armed;

        public ConcurrentRefreshRaceInterceptor(string connectionString)
        {
            _connectionString = connectionString;
        }

        public void Arm() => Interlocked.Exchange(ref _armed, 1);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context is not IdentityDbContext context || Volatile.Read(ref _armed) == 0)
            {
                return await base.SavingChangesAsync(eventData, result, cancellationToken);
            }

            RefreshToken? modifiedToken = context.ChangeTracker
                .Entries<RefreshToken>()
                .Where(static e => e.State == EntityState.Modified)
                .Select(static e => e.Entity)
                .FirstOrDefault();

            if (modifiedToken is not null && Interlocked.CompareExchange(ref _armed, 0, 1) == 1)
            {
                await using var connection = new NpgsqlConnection(_connectionString);
                await connection.OpenAsync(cancellationToken);

                await using DbCommand cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE identity.identity_refresh_tokens
                    SET revocation_reason = 'ConcurrentWinner',
                        revoked_at_utc = @revokedAt
                    WHERE id = @id;
                    """;
                cmd.Parameters.Add(new NpgsqlParameter("id", modifiedToken.Id));
                cmd.Parameters.Add(new NpgsqlParameter("revokedAt", new DateTimeOffset(2026, 11, 26, 16, 5, 0, TimeSpan.Zero)));
                await cmd.ExecuteNonQueryAsync(cancellationToken);
            }

            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed record RegisterPayload(Guid UserId, string Email);

    private sealed record UserProfilePayload(
        Guid UserId,
        UserSettingsPayload Settings,
        UserPrivacyPayload PrivacySettings,
        DateTimeOffset UpdatedAtUtc);

    private sealed record UserSettingsPayload(
        string UiLanguage,
        string ExplanationLanguage,
        ToneMode ToneMode,
        DifficultyPreset DifficultyPreset,
        string TimeZone);

    private sealed record UserPrivacyPayload(
        bool ProfilePublic,
        bool ShowFavoriteMistakes,
        bool ShowTitles,
        bool LeaderboardOptIn);
}
