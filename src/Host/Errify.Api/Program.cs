using System.Data.Common;
using System.Text;
using System.Threading.RateLimiting;
using Errify.AdaptiveLearning.Application.Commands.GenerateDailyReview;
using Errify.AdaptiveLearning.Contracts;
using Errify.AdaptiveLearning.Infrastructure;
using Errify.AdaptiveLearning.Infrastructure.Persistence;
using Errify.AIIntegration.Application.Queries.GetAdminAiSettings;
using Errify.AIIntegration.Application.Queries.StreamTutorChat;
using Errify.AIIntegration.Infrastructure;
using Errify.AIIntegration.Infrastructure.Persistence;
using Errify.Analytics.Application.Commands.RecordVisit;
using Errify.Analytics.Infrastructure;
using Errify.Analytics.Infrastructure.Persistence;
using Errify.Api.Endpoints;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Api.Infrastructure.Observability;
using Errify.Api.Infrastructure.Outbox;
using Errify.Dictation.Application.Queries.ListDictationPacks;
using Errify.Dictation.Infrastructure;
using Errify.Dictation.Infrastructure.Persistence;
using Errify.ErrorAnalysis.Application.IntegrationEvents;
using Errify.ErrorAnalysis.Application.Queries.GetMyErrorAnalysis;
using Errify.ErrorAnalysis.Infrastructure;
using Errify.ErrorAnalysis.Infrastructure.Persistence;
using Errify.Gamification.Application.IntegrationEvents;
using Errify.Gamification.Application.Queries.GetMyGamificationProfile;
using Errify.Gamification.Contracts;
using Errify.Gamification.Infrastructure;
using Errify.Gamification.Infrastructure.Persistence;
using Errify.Identity.Application.Commands.Register;
using Errify.Identity.Contracts;
using Errify.Identity.Infrastructure;
using Errify.Identity.Infrastructure.Persistence;
using Errify.Identity.Infrastructure.Security;
using Errify.Learning.Application.Commands.StartSession;
using Errify.Learning.Contracts;
using Errify.Learning.Infrastructure;
using Errify.Learning.Infrastructure.Persistence;
using Errify.Notifications.Application.IntegrationEvents;
using Errify.Notifications.Application.Queries.GetUserNotifications;
using Errify.Notifications.Infrastructure;
using Errify.Notifications.Infrastructure.Persistence;
using Errify.Notifications.Infrastructure.SignalR;
using Errify.QuestionBank.Application.Commands.CreateQuestion;
using Errify.QuestionBank.Infrastructure;
using Errify.QuestionBank.Infrastructure.Persistence;
using Errify.SharedKernel.Abstractions;
using Errify.SharedKernel.Time;
using Errify.UserProfile.Application.IntegrationEvents;
using Errify.UserProfile.Application.Queries.GetMyProfile;
using Errify.UserProfile.Infrastructure;
using Errify.UserProfile.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.AddErrifyObservability();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IRandom, SystemRandom>();
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>, TimeProvider>((options, jwtOptionsAccessor, timeProvider) =>
    {
        JwtOptions jwt = jwtOptionsAccessor.Value;
        byte[] signingKeyBytes = Encoding.UTF8.GetBytes(jwt.SigningKey);

        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            RoleClaimType = "role",
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = signingKeyBytes.Length >= 32,
            IssuerSigningKey = signingKeyBytes.Length >= 32
                ? new SymmetricSecurityKey(signingKeyBytes)
                : null,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            LifetimeValidator = (notBefore, expires, _, _) =>
            {
                DateTimeOffset now = timeProvider.GetUtcNow();
                if (notBefore.HasValue && now.UtcDateTime < notBefore.Value)
                {
                    return false;
                }

                if (expires.HasValue && now.UtcDateTime >= expires.Value)
                {
                    return false;
                }

                return true;
            }
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (string.IsNullOrEmpty(context.Token) &&
                    context.Request.Cookies.TryGetValue(AuthCookieNames.AccessToken, out string? token) &&
                    !string.IsNullOrWhiteSpace(token))
                {
                    context.Token = token;
                }
                else if (string.IsNullOrEmpty(context.Token) &&
                         context.HttpContext.Request.Path.StartsWithSegments(NotificationHub.HubPath, StringComparison.OrdinalIgnoreCase))
                {
                    string? accessToken = context.Request.Query["access_token"];
                    if (!string.IsNullOrWhiteSpace(accessToken))
                    {
                        context.Token = accessToken;
                    }
                }

                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                if (context.Principal is not null &&
                    context.Principal.TryGetSessionId(out Guid sessionId))
                {
                    Errify.Identity.Application.Abstractions.ISessionValidationService? sessionValidation =
                        context.HttpContext.RequestServices.GetService<Errify.Identity.Application.Abstractions.ISessionValidationService>();
                    if (sessionValidation is not null)
                    {
                        bool isActive = await sessionValidation
                            .IsSessionActiveAsync(sessionId, context.HttpContext.RequestAborted)
                            .ConfigureAwait(false);
                        if (!isActive)
                        {
                            context.Fail("Session has been revoked or expired.");
                        }
                    }
                }
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(static httpContext =>
    {
        AuthConcurrencyRateLimitMetadata? concurrencyMetadata = httpContext
            .GetEndpoint()?
            .Metadata
            .GetMetadata<AuthConcurrencyRateLimitMetadata>();

        if (concurrencyMetadata is null)
        {
            return RateLimitPartition.GetNoLimiter("unrestricted");
        }

        return RateLimitPartition.GetConcurrencyLimiter(
            concurrencyMetadata.PolicyName,
            static _ => new ConcurrencyLimiterOptions
            {
                PermitLimit = 10,
                QueueLimit = 0
            });
    });
    options.AddPolicy(AuthEndpoints.GlobalAuthConcurrencyPolicy, static _ =>
        RateLimitPartition.GetConcurrencyLimiter(
            AuthEndpoints.GlobalAuthConcurrencyPolicy,
            static _ => new ConcurrencyLimiterOptions
            {
                PermitLimit = 10,
                QueueLimit = 0
            }));
    options.AddPolicy(AnalyticsEndpoints.VisitRateLimitPolicy, httpContext =>
    {
        string partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            static _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
    options.AddPolicy(GuestLearningEndpoints.GuestPracticeRateLimitPolicy, httpContext =>
    {
        string partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            static _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
    int loginPermitLimit = Math.Max(1, builder.Configuration.GetValue<int?>("RateLimiting:LoginPermitLimit") ?? 5);
    options.AddPolicy(AuthEndpoints.LoginRateLimitPolicy, httpContext =>
    {
        string partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = loginPermitLimit,
                Window = TimeSpan.FromSeconds(1),
                QueueLimit = 0
            });
    });
    options.AddPolicy(AuthEndpoints.AuthStrictRateLimitPolicy, httpContext =>
    {
        string partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            static _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 15,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
    options.AddPolicy(AuthEndpoints.AuthOtpRateLimitPolicy, httpContext =>
    {
        string partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            static _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(5),
                QueueLimit = 0
            });
    });
    options.AddPolicy(UserProfileEndpoints.UserSearchRateLimitPolicy, httpContext =>
    {
        string partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            static _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
        Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 2;
    options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("10.0.0.0"), 8));
    options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("100.64.0.0"), 10));
    options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("172.16.0.0"), 12));
    options.KnownNetworks.Add(new Microsoft.AspNetCore.HttpOverrides.IPNetwork(System.Net.IPAddress.Parse("192.168.0.0"), 16));
});

const string ConfiguredCorsPolicyName = "ErrifyConfiguredCors";
string[] allowedCorsOrigins = ParseCorsAllowedOrigins(builder.Configuration);
if (allowedCorsOrigins.Length > 0)
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy(ConfiguredCorsPolicyName, policy =>
        {
            policy.WithOrigins(allowedCorsOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        });
    });
}

builder.Services.AddSingleton<IGuestPracticeQuotaStore, GuestPracticeQuotaStore>();

builder.Services.AddSignalR();
builder.Services.AddSingleton<IUserIdProvider, SubClaimUserIdProvider>();

string? postgresConnectionString = builder.Configuration.GetConnectionString("Postgres");
bool hasPostgres = !string.IsNullOrWhiteSpace(postgresConnectionString);

if (hasPostgres)
{
    int defaultMaxPoolSize = Math.Max(
        1,
        builder.Configuration.GetValue<int?>("Database:DefaultMaxPoolSize")
            ?? PostgresConnectionStringDefaults.DefaultMaxPoolSize);
    int defaultCommandTimeout = Math.Max(
        0,
        builder.Configuration.GetValue<int?>("Database:DefaultCommandTimeoutSeconds")
            ?? PostgresConnectionStringDefaults.DefaultCommandTimeoutSeconds);
    SslMode? defaultSslMode = ParseOptionalSslMode(builder.Configuration["Database:SslMode"]);

    postgresConnectionString = PostgresConnectionStringDefaults.Apply(
        postgresConnectionString!,
        defaultMaxPoolSize,
        defaultCommandTimeout,
        defaultSslMode);

    builder.Services.AddSingleton<SaveChangesInterceptor>(sp =>
        sp.GetRequiredService<OutboxSaveChangesInterceptor>());

    builder.Services.AddErrifyOutbox((serviceProvider, options) =>
    {
        options.UseNpgsql(
                postgresConnectionString!,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", "public"))
            .AddInterceptors(serviceProvider.GetRequiredService<OutboxSaveChangesInterceptor>());
    });

    builder.Services.AddIdentityModule(builder.Configuration, postgresConnectionString!);
    builder.Services.AddUserProfileModule(postgresConnectionString!);
    builder.Services.AddAIIntegrationModule(builder.Configuration, postgresConnectionString!);
    bool useRealAi = builder.Configuration.GetValue<bool>("AiOptions:UseRealAi");
    builder.Services.AddQuestionBankModule(postgresConnectionString!, useRealAi);
    builder.Services.AddLearningModule(postgresConnectionString!);
    builder.Services.AddErrorAnalysisModule(postgresConnectionString!);
    builder.Services.AddAdaptiveLearningModule(postgresConnectionString!);
    builder.Services.AddGamificationModule(postgresConnectionString!);
    builder.Services.AddNotificationsModule(postgresConnectionString!);
    builder.Services.AddAnalyticsModule(postgresConnectionString!);
    builder.Services.AddDictationModule(postgresConnectionString!, builder.Configuration);
    builder.Services.AddErrifyDispatcher(
        typeof(Program).Assembly,
        typeof(RegisterCommand).Assembly,
        typeof(GetMyProfileQuery).Assembly,
        typeof(CreateQuestionCommand).Assembly,
        typeof(StartSessionCommand).Assembly,
        typeof(GetMyErrorAnalysisQuery).Assembly,
        typeof(GenerateDailyReviewCommand).Assembly,
        typeof(GetMyGamificationProfileQuery).Assembly,
        typeof(StreamTutorChatQuery).Assembly,
        typeof(GetUserNotificationsQuery).Assembly,
        typeof(RecordVisitCommand).Assembly,
        typeof(ListDictationPacksQuery).Assembly);
    builder.Services.AddIdempotentNotificationHandler<
        UserRegisteredIntegrationEvent,
        UserRegisteredIntegrationEventHandler>();
    builder.Services.AddIdempotentNotificationHandler<
        QuestionFailedIntegrationEvent,
        QuestionFailedIntegrationEventHandler>();
    builder.Services.AddIdempotentNotificationHandler<
        LearningSessionCompletedIntegrationEvent,
        LearningSessionCompletedIntegrationEventHandler>();
    builder.Services.AddIdempotentNotificationHandler<
        DailyReviewQueueGeneratedEvent,
        DailyReviewQueueGeneratedEventHandler>();
    builder.Services.AddIdempotentNotificationHandler<
        StreakAtRiskEvent,
        StreakAtRiskEventHandler>();
}
else
{
    builder.Services.AddSingleton<OutboxSaveChangesInterceptor>();
    builder.Services.AddErrifyDispatcher();
}

var app = builder.Build();

bool migrateOnly = args.Any(static arg => string.Equals(arg, "--migrate-only", StringComparison.OrdinalIgnoreCase));

if (migrateOnly)
{
    if (!hasPostgres)
    {
        throw new InvalidOperationException("ConnectionStrings:Postgres is required when running with --migrate-only.");
    }

    await ApplyAllMigrationsAsync(app.Services, app.Logger, postgresConnectionString!);
    return;
}

if (!app.Environment.IsDevelopment())
{
    JwtOptions jwtOptions = app.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
    if (Encoding.UTF8.GetByteCount(jwtOptions.SigningKey) < 32)
    {
        throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes outside Development.");
    }
}

app.UseForwardedHeaders();
app.Use(static (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    return next();
});
app.UseExceptionHandler();
if (allowedCorsOrigins.Length > 0)
{
    app.UseCors(ConfiguredCorsPolicyName);
}

app.UseErrifyObservability();
app.UseAuthentication();
app.UseMiddleware<ObservabilityEnrichmentMiddleware>();
app.UseMiddleware<AiCallContextMiddleware>();
app.UseAuthorization();
app.UseMiddleware<EmailVerificationGateMiddleware>();
app.UseRateLimiter();
app.MapErrifyObservabilityEndpoints();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapGet("/health", (TimeProvider timeProvider) =>
    Results.Ok(new
    {
        Status = "Healthy",
        Timestamp = timeProvider.GetUtcNow()
    }))
    .WithName("HealthCheck")
    .WithOpenApi();

app.MapAuthEndpoints();
app.MapUserProfileEndpoints();
app.MapAdminQuestionEndpoints();
app.MapAdminReflexQuestionEndpoints();
app.MapQuestionContributionEndpoints();
app.MapAdminAiSettingsEndpoints();
app.MapAdminAuthSettingsEndpoints();
app.MapAdminAiUsageEndpoints();
app.MapAdminUserEndpoints();
app.MapAnalyticsEndpoints();
app.MapDonationEndpoints();
app.MapFeedbackEndpoints();
app.MapLearningSessionEndpoints();
app.MapReflexLearningEndpoints();
app.MapGuestLearningEndpoints();
app.MapErrorAnalysisEndpoints();
app.MapAdaptiveLearningEndpoints();
app.MapGamificationEndpoints();
app.MapTutorEndpoints();
app.MapAudioEndpoints();
app.MapDictationEndpoints();
app.MapNotificationEndpoints();
app.MapHub<NotificationHub>(NotificationHub.HubPath);

if (app.Environment.IsDevelopment() && hasPostgres)
{
    await ApplyAllMigrationsAsync(app.Services, app.Logger, postgresConnectionString!);
}

if (hasPostgres)
{
    await SeedAdminAndWarmAiSettingsAsync(app.Services, app.Logger);
}

app.Run();

static async Task SeedAdminAndWarmAiSettingsAsync(IServiceProvider services, ILogger logger)
{
    try
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        AdminBootstrapSeeder? adminSeeder = scope.ServiceProvider.GetService<AdminBootstrapSeeder>();
        if (adminSeeder is not null)
        {
            await adminSeeder.SeedAsync();
        }

        Errify.QuestionBank.Infrastructure.Seed.ReflexSignalSeeder? reflexSeeder =
            scope.ServiceProvider.GetService<Errify.QuestionBank.Infrastructure.Seed.ReflexSignalSeeder>();
        if (reflexSeeder is not null)
        {
            await reflexSeeder.SeedAsync();
        }

        Errify.Dictation.Infrastructure.Seed.DictationStartupSeeder? dictationSeeder =
            scope.ServiceProvider.GetService<Errify.Dictation.Infrastructure.Seed.DictationStartupSeeder>();
        if (dictationSeeder is not null)
        {
            await dictationSeeder.SeedAsync();
        }

        Errify.AIIntegration.Application.Abstractions.IAiRuntimeSettingsProvider? aiSettingsProvider =
            scope.ServiceProvider.GetService<Errify.AIIntegration.Application.Abstractions.IAiRuntimeSettingsProvider>();
        if (aiSettingsProvider is not null)
        {
            await aiSettingsProvider.GetEffectiveSettingsAsync();
        }
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "Non-fatal warning during startup admin bootstrap or AI settings warm-up.");
    }
}

static string[] ParseCorsAllowedOrigins(IConfiguration configuration)
{
    string[]? configuredArray = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
    if (configuredArray is { Length: > 0 })
    {
        return configuredArray
            .Where(static o => !string.IsNullOrWhiteSpace(o) && !string.Equals(o.Trim(), "*", StringComparison.Ordinal))
            .Select(static o => o.Trim().TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    string? rawCsv = configuration["Cors:AllowedOrigins"];
    if (string.IsNullOrWhiteSpace(rawCsv))
    {
        return [];
    }

    return rawCsv
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(static o => !string.Equals(o, "*", StringComparison.Ordinal))
        .Select(static o => o.TrimEnd('/'))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();
}

static SslMode? ParseOptionalSslMode(string? raw)
{
    if (string.IsNullOrWhiteSpace(raw))
    {
        return null;
    }

    return raw.Trim().ToLowerInvariant() switch
    {
        "disable" => SslMode.Disable,
        "allow" => SslMode.Allow,
        "prefer" => SslMode.Prefer,
        "require" => SslMode.Require,
        "verify-ca" or "verifyca" => SslMode.VerifyCA,
        "verify-full" or "verifyfull" => SslMode.VerifyFull,
        _ => throw new InvalidOperationException($"Unsupported Database:SslMode value '{raw}'.")
    };
}

static async Task ApplyAllMigrationsAsync(IServiceProvider services, ILogger logger, string connectionString)
{
    string safeEndpoint = PostgresConnectionStringDefaults.DescribeSafeEndpoint(connectionString);
    logger.LogInformation("[migrate] Target PostgreSQL endpoint: {Endpoint}", safeEndpoint);

    await using AsyncServiceScope migrationScope = services.CreateAsyncScope();
    IServiceProvider sp = migrationScope.ServiceProvider;

    (string Name, Func<Task> MigrateAsync)[] migrations =
    [
        (nameof(OutboxDbContext), () => sp.GetRequiredService<OutboxDbContext>().Database.MigrateAsync()),
        (nameof(IdentityDbContext), () => sp.GetRequiredService<IdentityDbContext>().Database.MigrateAsync()),
        (nameof(UserProfileDbContext), () => sp.GetRequiredService<UserProfileDbContext>().Database.MigrateAsync()),
        (nameof(QuestionBankDbContext), () => sp.GetRequiredService<QuestionBankDbContext>().Database.MigrateAsync()),
        (nameof(LearningDbContext), () => sp.GetRequiredService<LearningDbContext>().Database.MigrateAsync()),
        (nameof(ErrorAnalysisDbContext), () => sp.GetRequiredService<ErrorAnalysisDbContext>().Database.MigrateAsync()),
        (nameof(AdaptiveLearningDbContext), () => sp.GetRequiredService<AdaptiveLearningDbContext>().Database.MigrateAsync()),
        (nameof(GamificationDbContext), () => sp.GetRequiredService<GamificationDbContext>().Database.MigrateAsync()),
        (nameof(NotificationDbContext), () => sp.GetRequiredService<NotificationDbContext>().Database.MigrateAsync()),
        (nameof(AiIntegrationDbContext), () => sp.GetRequiredService<AiIntegrationDbContext>().Database.MigrateAsync()),
        (nameof(AnalyticsDbContext), () => sp.GetRequiredService<AnalyticsDbContext>().Database.MigrateAsync()),
        (nameof(DictationDbContext), () => sp.GetRequiredService<DictationDbContext>().Database.MigrateAsync())
    ];

    foreach ((string contextName, Func<Task> migrateAsync) in migrations)
    {
        logger.LogInformation("[migrate] Updating {DbContext}...", contextName);
        await migrateAsync();
    }

    logger.LogInformation("[migrate] All 11 schemas migrated successfully.");
}

public partial class Program;
