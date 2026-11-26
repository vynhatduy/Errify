using System.Text;
using Errify.Api.Endpoints;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Api.Infrastructure.Outbox;
using Errify.Identity.Application.Commands.Register;
using Errify.Identity.Contracts;
using Errify.Identity.Infrastructure;
using Errify.Identity.Infrastructure.Security;
using Errify.SharedKernel.Abstractions;
using Errify.SharedKernel.Time;
using Errify.UserProfile.Application.IntegrationEvents;
using Errify.UserProfile.Application.Queries.GetMyProfile;
using Errify.UserProfile.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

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

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

if (builder.Configuration.GetConnectionString("Postgres") is { Length: > 0 } postgresConnectionString)
{
    builder.Services.AddSingleton<SaveChangesInterceptor>(sp =>
        sp.GetRequiredService<OutboxSaveChangesInterceptor>());

    builder.Services.AddErrifyOutbox((serviceProvider, options) =>
    {
        options.UseNpgsql(
                postgresConnectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", "public"))
            .AddInterceptors(serviceProvider.GetRequiredService<OutboxSaveChangesInterceptor>());
    });

    builder.Services.AddIdentityModule(builder.Configuration, postgresConnectionString);
    builder.Services.AddUserProfileModule(postgresConnectionString);
    builder.Services.AddErrifyDispatcher(
        typeof(Program).Assembly,
        typeof(RegisterCommand).Assembly,
        typeof(GetMyProfileQuery).Assembly);
    builder.Services.AddIdempotentNotificationHandler<
        UserRegisteredIntegrationEvent,
        UserRegisteredIntegrationEventHandler>();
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
app.UseAuthentication();
app.UseAuthorization();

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

app.Run();

public partial class Program;
