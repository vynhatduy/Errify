using System.Text;
using Errify.AdaptiveLearning.Application.Commands.GenerateDailyReview;
using Errify.AdaptiveLearning.Contracts;
using Errify.AdaptiveLearning.Infrastructure;
using Errify.AdaptiveLearning.Infrastructure.Persistence;
using Errify.AIIntegration.Application.Queries.StreamTutorChat;
using Errify.AIIntegration.Infrastructure;
using Errify.Api.Endpoints;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Api.Infrastructure.Observability;
using Errify.Api.Infrastructure.Outbox;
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
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));
});

builder.Services.AddSignalR();
builder.Services.AddSingleton<IUserIdProvider, SubClaimUserIdProvider>();

string? postgresConnectionString = builder.Configuration.GetConnectionString("Postgres");
bool hasPostgres = !string.IsNullOrWhiteSpace(postgresConnectionString);

if (hasPostgres)
{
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
    builder.Services.AddAIIntegrationModule(builder.Configuration);
    bool useRealAi = builder.Configuration.GetValue<bool>("AiOptions:UseRealAi");
    builder.Services.AddQuestionBankModule(postgresConnectionString!, useRealAi);
    builder.Services.AddLearningModule(postgresConnectionString!);
    builder.Services.AddErrorAnalysisModule(postgresConnectionString!);
    builder.Services.AddAdaptiveLearningModule(postgresConnectionString!);
    builder.Services.AddGamificationModule(postgresConnectionString!);
    builder.Services.AddNotificationsModule(postgresConnectionString!);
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
        typeof(GetUserNotificationsQuery).Assembly);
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

if (app.Environment.IsProduction())
{
    JwtOptions jwtOptions = app.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
    if (Encoding.UTF8.GetByteCount(jwtOptions.SigningKey) < 32)
    {
        throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes in Production.");
    }
}

app.UseExceptionHandler();
app.UseErrifyObservability();
app.UseAuthentication();
app.UseMiddleware<ObservabilityEnrichmentMiddleware>();
app.UseAuthorization();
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
app.MapLearningSessionEndpoints();
app.MapErrorAnalysisEndpoints();
app.MapAdaptiveLearningEndpoints();
app.MapGamificationEndpoints();
app.MapTutorEndpoints();
app.MapAudioEndpoints();
app.MapNotificationEndpoints();
app.MapHub<NotificationHub>(NotificationHub.HubPath);

if (app.Environment.IsDevelopment() && hasPostgres)
{
    await using AsyncServiceScope migrationScope = app.Services.CreateAsyncScope();
    IServiceProvider sp = migrationScope.ServiceProvider;
    await sp.GetRequiredService<OutboxDbContext>().Database.MigrateAsync();
    await sp.GetRequiredService<IdentityDbContext>().Database.MigrateAsync();
    await sp.GetRequiredService<UserProfileDbContext>().Database.MigrateAsync();
    await sp.GetRequiredService<QuestionBankDbContext>().Database.MigrateAsync();
    await sp.GetRequiredService<LearningDbContext>().Database.MigrateAsync();
    await sp.GetRequiredService<ErrorAnalysisDbContext>().Database.MigrateAsync();
    await sp.GetRequiredService<AdaptiveLearningDbContext>().Database.MigrateAsync();
    await sp.GetRequiredService<GamificationDbContext>().Database.MigrateAsync();
    await sp.GetRequiredService<NotificationDbContext>().Database.MigrateAsync();
}

app.Run();

public partial class Program;
