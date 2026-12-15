using System.IdentityModel.Tokens.Jwt;
using Errify.Identity.Application;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Commands.Login;
using Errify.Identity.Application.Commands.RefreshToken;
using Errify.Identity.Application.Commands.RevokeAllUserSessions;
using Errify.Identity.Application.Commands.RevokeOtherSessions;
using Errify.Identity.Application.Commands.RevokeSession;
using Errify.Identity.Application.Models;
using Errify.Identity.Application.Queries.GetUserSessions;
using Errify.Identity.Domain.Entities;
using Errify.Identity.Infrastructure.Security;
using Errify.SharedKernel.ClientMetadata;
using Errify.SharedKernel.Results;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Errify.Tests.Unit.Identity;

[Trait("Category", "Unit")]
public sealed class UserSessionAndTrackingTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 15, 8, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36", "Chrome", "Windows", "Desktop")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1", "Safari", "iOS", "Mobile")]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36 Edg/130.0.0.0", "Edge", "macOS", "Desktop")]
    [InlineData("Mozilla/5.0 (X11; Ubuntu; Linux x86_64; rv:132.0) Gecko/20100101 Firefox/132.0", "Firefox", "Linux", "Desktop")]
    [InlineData("Mozilla/5.0 (Linux; Android 14; SM-X910) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/129.0.0.0 Safari/537.36", "Chrome", "Android", "Tablet")]
    public void UserAgentParser_ShouldDetectBrowserOsAndDeviceType(
        string ua,
        string expectedBrowser,
        string expectedOs,
        string expectedDevice)
    {
        (string browser, string os, string device) = UserAgentParser.Parse(ua);
        browser.Should().Be(expectedBrowser);
        os.Should().Be(expectedOs);
        device.Should().Be(expectedDevice);
    }

    [Theory]
    [InlineData("::ffff:203.0.113.10", "203.0.113.10")]
    [InlineData(" 198.51.100.25, 10.0.0.1 ", "198.51.100.25")]
    [InlineData("   ", null)]
    public void UserAgentParser_ShouldNormalizeIpAddress(string? raw, string? expected)
    {
        UserAgentParser.NormalizeIpAddress(raw).Should().Be(expected);
    }

    [Fact]
    public async Task Login_ShouldCreateUserSessionWithIpAndDeviceAndEmbedSidInJwt()
    {
        Guid userId = Guid.NewGuid();
        User user = User.Register(userId, "learner@errify.vn", "hashed-pw", FixedNow);

        UserSession? capturedSession = null;
        RefreshToken? capturedToken = null;

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.FindByNormalizedEmailAsync("LEARNER@ERRIFY.VN", Arg.Any<CancellationToken>()).Returns(user);
        repository.AddUserSessionAsync(Arg.Do<UserSession>(s => capturedSession = s), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        repository.AddRefreshTokenAsync(Arg.Do<RefreshToken>(t => capturedToken = t), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        IPasswordHasher hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("Secret123!", "hashed-pw").Returns(true);

        var clock = new FixedTimeProvider(FixedNow);
        var tokenService = new JwtTokenService(
            Options.Create(new JwtOptions
            {
                Issuer = "Errify.Api",
                Audience = "Errify.Web",
                SigningKey = "super-secret-signing-key-for-unit-tests-1234567890",
                AccessTokenMinutes = 15,
                RefreshTokenDays = 14
            }),
            clock);

        var handler = new LoginCommandHandler(repository, unitOfWork, hasher, tokenService, clock);
        string ua = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0.0.0 Safari/537.36";

        Result<LoginResponse> result = await handler.HandleAsync(
            new LoginCommand("learner@errify.vn", "Secret123!", "::ffff:203.0.113.42", ua));

        result.IsSuccess.Should().BeTrue();
        capturedSession.Should().NotBeNull();
        capturedToken.Should().NotBeNull();
        capturedSession!.Id.Should().Be(capturedToken!.TokenFamilyId);
        capturedSession.LoginIpAddress.Should().Be("203.0.113.42");
        capturedSession.LastIpAddress.Should().Be("203.0.113.42");
        capturedSession.Browser.Should().Be("Chrome");
        capturedSession.OperatingSystem.Should().Be("Windows");
        capturedSession.DeviceType.Should().Be("Desktop");

        JwtSecurityToken jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Value.AccessToken);
        jwt.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Sid)?.Value
            .Should().Be(capturedSession.Id.ToString());
    }

    [Fact]
    public async Task RevokeOtherSessions_ShouldKeepCurrentSessionAndInvalidateOthers()
    {
        Guid userId = Guid.NewGuid();
        Guid currentSessionId = Guid.NewGuid();
        Guid otherSessionA = Guid.NewGuid();
        Guid otherSessionB = Guid.NewGuid();

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.RevokeOtherUserSessionsAsync(
                userId,
                currentSessionId,
                FixedNow,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(new[] { otherSessionA, otherSessionB });

        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        ISessionValidationService validationService = Substitute.For<ISessionValidationService>();
        var clock = new FixedTimeProvider(FixedNow);

        var handler = new RevokeOtherSessionsCommandHandler(repository, unitOfWork, clock, validationService);
        Result<RevokeSessionsResponse> result = await handler.HandleAsync(
            new RevokeOtherSessionsCommand(userId, currentSessionId));

        result.IsSuccess.Should().BeTrue();
        result.Value.RevokedCount.Should().Be(2);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        validationService.Received(1).InvalidateSessions(
            Arg.Is<IEnumerable<Guid>>(ids => ids.SequenceEqual(new[] { otherSessionA, otherSessionB })));
    }

    [Fact]
    public async Task RevokeSession_WhenTargetingCurrentSessionAndNotAllowed_ShouldFail()
    {
        Guid userId = Guid.NewGuid();
        Guid currentSessionId = Guid.NewGuid();

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var handler = new RevokeSessionCommandHandler(repository, unitOfWork, new FixedTimeProvider(FixedNow));

        Result result = await handler.HandleAsync(
            new RevokeSessionCommand(userId, currentSessionId, currentSessionId, AllowRevokeCurrent: false));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.CannotRevokeCurrentSession);
    }

    [Fact]
    public async Task RevokeSession_WhenTargetingOtherSession_ShouldRevokeAndInvalidateCache()
    {
        Guid userId = Guid.NewGuid();
        Guid currentSessionId = Guid.NewGuid();
        Guid otherSessionId = Guid.NewGuid();

        var session = new UserSession(
            otherSessionId,
            userId,
            FixedNow.AddHours(-2),
            FixedNow.AddDays(14),
            "198.51.100.7",
            "Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) Mobile/15E148 Safari/604.1",
            "Safari",
            "iOS",
            "Mobile");

        var refreshToken = new RefreshToken(
            Guid.NewGuid(),
            userId,
            otherSessionId,
            "hash-abc",
            FixedNow.AddHours(-2),
            FixedNow.AddDays(14));

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.FindUserSessionByIdAsync(otherSessionId, Arg.Any<CancellationToken>()).Returns(session);
        repository.GetActiveRefreshTokensByFamilyAsync(otherSessionId, Arg.Any<CancellationToken>())
            .Returns(new[] { refreshToken });

        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        ISessionValidationService validationService = Substitute.For<ISessionValidationService>();

        var handler = new RevokeSessionCommandHandler(repository, unitOfWork, new FixedTimeProvider(FixedNow), validationService);
        Result result = await handler.HandleAsync(
            new RevokeSessionCommand(userId, otherSessionId, currentSessionId, AllowRevokeCurrent: false));

        result.IsSuccess.Should().BeTrue();
        session.IsRevoked.Should().BeTrue();
        refreshToken.IsRevoked.Should().BeTrue();
        validationService.Received(1).InvalidateSession(otherSessionId);
    }

    [Fact]
    public async Task GetUserSessions_ShouldPlaceCurrentSessionFirstAndFlagIsCurrent()
    {
        Guid userId = Guid.NewGuid();
        Guid currentId = Guid.NewGuid();
        Guid otherActiveId = Guid.NewGuid();
        Guid revokedId = Guid.NewGuid();

        var current = new UserSession(currentId, userId, FixedNow.AddHours(-3), FixedNow.AddDays(14), "1.1.1.1", null, "Chrome", "Windows", "Desktop");
        var otherActive = new UserSession(otherActiveId, userId, FixedNow.AddMinutes(-10), FixedNow.AddDays(14), "2.2.2.2", null, "Safari", "iOS", "Mobile");
        var revoked = new UserSession(revokedId, userId, FixedNow.AddDays(-1), FixedNow.AddDays(13), "3.3.3.3", null, "Firefox", "Linux", "Desktop");
        revoked.Revoke(FixedNow.AddHours(-1), "LoggedOut");

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.GetUserSessionsAsync(userId, Arg.Any<CancellationToken>())
            .Returns(new[] { otherActive, revoked, current });

        var handler = new GetUserSessionsQueryHandler(repository, new FixedTimeProvider(FixedNow));
        Result<IReadOnlyList<UserSessionDto>> result = await handler.HandleAsync(new GetUserSessionsQuery(userId, currentId));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(3);
        result.Value[0].SessionId.Should().Be(currentId);
        result.Value[0].IsCurrent.Should().BeTrue();
        result.Value[0].Status.Should().Be("Active");
        result.Value[1].SessionId.Should().Be(otherActiveId);
        result.Value[1].IsCurrent.Should().BeFalse();
        result.Value[2].SessionId.Should().Be(revokedId);
        result.Value[2].Status.Should().Be("Revoked");
    }

    [Fact]
    public async Task RefreshToken_WhenSessionAlreadyRevoked_ShouldRejectRefresh()
    {
        Guid userId = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();

        var session = new UserSession(sessionId, userId, FixedNow.AddHours(-1), FixedNow.AddDays(14), "1.1.1.1", null, "Chrome", "Windows", "Desktop");
        session.Revoke(FixedNow.AddMinutes(-5), "Signed out other sessions");

        var token = new RefreshToken(Guid.NewGuid(), userId, sessionId, "HASHED", FixedNow.AddHours(-1), FixedNow.AddDays(14));

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.FindRefreshTokenByHashAsync("HASHED", Arg.Any<CancellationToken>()).Returns(token);
        repository.FindUserSessionByIdAsync(sessionId, Arg.Any<CancellationToken>()).Returns(session);

        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        tokenService.HashToken("raw-token").Returns("HASHED");
        ISessionValidationService validationService = Substitute.For<ISessionValidationService>();

        var handler = new RefreshTokenCommandHandler(repository, unitOfWork, tokenService, new FixedTimeProvider(FixedNow), validationService);
        Result<RefreshTokenResponse> result = await handler.HandleAsync(new RefreshTokenCommand("raw-token", "1.1.1.2", null));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.InvalidRefreshToken);
        token.IsRevoked.Should().BeTrue();
        validationService.Received(1).InvalidateSession(sessionId);
    }

    [Fact]
    public async Task RevokeAllUserSessions_ShouldRevokeTokensAndSessionsAndInvalidateCache()
    {
        Guid userId = Guid.NewGuid();
        Guid s1 = Guid.NewGuid();

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.RevokeAllUserSessionsAsync(userId, FixedNow, "Revoked by admin", Arg.Any<CancellationToken>())
            .Returns(new[] { s1 });
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        ISessionValidationService validationService = Substitute.For<ISessionValidationService>();

        var handler = new RevokeAllUserSessionsCommandHandler(repository, unitOfWork, new FixedTimeProvider(FixedNow), validationService);
        Result<RevokeSessionsResponse> result = await handler.HandleAsync(new RevokeAllUserSessionsCommand(userId));

        result.IsSuccess.Should().BeTrue();
        result.Value.RevokedCount.Should().Be(1);
        await repository.Received(1).RevokeAllUserRefreshTokensAsync(userId, FixedNow, "Revoked by admin", Arg.Any<CancellationToken>());
        validationService.Received(1).InvalidateSessions(Arg.Is<IEnumerable<Guid>>(ids => ids.SequenceEqual(new[] { s1 })));
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
