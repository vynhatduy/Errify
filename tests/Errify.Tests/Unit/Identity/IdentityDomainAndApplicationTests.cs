using Errify.Identity.Application;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Commands.Login;
using Errify.Identity.Application.Commands.RefreshToken;
using Errify.Identity.Application.Commands.Register;
using Errify.Identity.Application.Commands.VerifyEmail;
using Errify.Identity.Contracts;
using Errify.Identity.Domain.Entities;
using Errify.Identity.Infrastructure.Security;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Errify.Tests.Unit.Identity;

[Trait("Category", "Unit")]
public sealed class IdentityDomainAndApplicationTests
{
    [Fact]
    public async Task Register_CreatesUser_WithoutRequiringAge_AndNotifiesOutOfBand()
    {
        var now = new DateTimeOffset(2026, 11, 26, 14, 0, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(now);
        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        IPasswordHasher passwordHasher = Substitute.For<IPasswordHasher>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IEmailVerificationNotifier verificationNotifier = Substitute.For<IEmailVerificationNotifier>();

        repository.ExistsByNormalizedEmailAsync("LEARNER@ERRIFY.VN", Arg.Any<CancellationToken>())
            .Returns(false);
        passwordHasher.Hash("StrongPass123!").Returns("hashed-password");
        tokenService.GenerateOpaqueToken().Returns("raw-verify-token");
        tokenService.HashToken("raw-verify-token").Returns("hashed-verify-token");

        User? capturedUser = null;
        repository.AddUserAsync(Arg.Do<User>(u => capturedUser = u), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var handler = new RegisterCommandHandler(
            repository,
            unitOfWork,
            passwordHasher,
            tokenService,
            verificationNotifier,
            timeProvider);

        Result<RegisterResponse> result = await handler.HandleAsync(
            new RegisterCommand("learner@errify.vn", "StrongPass123!"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Email.Should().Be("learner@errify.vn");
        typeof(RegisterResponse).GetProperty("VerificationToken").Should().BeNull();

        capturedUser.Should().NotBeNull();
        capturedUser!.Email.Should().Be("learner@errify.vn");
        capturedUser.NormalizedEmail.Should().Be("LEARNER@ERRIFY.VN");
        capturedUser.IsEmailVerified.Should().BeFalse();
        capturedUser.CreatedAtUtc.Should().Be(now);

        unitOfWork.Received(1).EnqueueIntegrationEvent(Arg.Is<UserRegisteredIntegrationEvent>(e =>
            e.UserId == capturedUser.Id && e.OccurredOnUtc == now));
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await verificationNotifier.Received(1).NotifyAsync(
            capturedUser.Id,
            "learner@errify.vn",
            "raw-verify-token",
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("missing-domain@")]
    [InlineData("user@nodot")]
    public void User_RegisterWithInvalidEmail_ShouldThrowDomainException(string invalidEmail)
    {
        var now = new DateTimeOffset(2026, 11, 26, 14, 0, 0, TimeSpan.Zero);

        Action act = () => _ = User.Register(Guid.NewGuid(), invalidEmail, "hash", now);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void User_RecordFailedLogin_LocksOutOnFifthFailure_AndUnlocksAfter15Minutes()
    {
        var start = new DateTimeOffset(2026, 11, 26, 14, 0, 0, TimeSpan.Zero);
        var user = User.Register(Guid.NewGuid(), "lockout@errify.vn", "hash", start);

        for (int i = 0; i < 4; i++)
        {
            user.RecordFailedLogin(start.AddSeconds(i));
            user.IsLockedOut(start.AddSeconds(i)).Should().BeFalse();
            user.FailedLoginAttempts.Should().Be(i + 1);
        }

        DateTimeOffset fifthAttemptTime = start.AddSeconds(10);
        user.RecordFailedLogin(fifthAttemptTime);

        user.FailedLoginAttempts.Should().Be(5);
        user.LockoutEndUtc.Should().Be(fifthAttemptTime.AddMinutes(15));
        user.IsLockedOut(fifthAttemptTime.AddMinutes(14)).Should().BeTrue();
        user.IsLockedOut(fifthAttemptTime.AddMinutes(15)).Should().BeFalse();

        // After lockout expires, a single failed attempt resets the counter to 1 instead of immediately re-locking
        DateTimeOffset afterExpiry = fifthAttemptTime.AddMinutes(16);
        user.RecordFailedLogin(afterExpiry);
        user.FailedLoginAttempts.Should().Be(1);
        user.IsLockedOut(afterExpiry).Should().BeFalse();

        user.RecordSuccessfulLogin();
        user.FailedLoginAttempts.Should().Be(0);
        user.LockoutEndUtc.Should().BeNull();
    }

    [Fact]
    public void Pbkdf2PasswordHasher_HashAndVerify_ShouldSucceedForCorrectPasswordAndRejectWrongPassword()
    {
        var hasher = new Pbkdf2PasswordHasher();

        string hash1 = hasher.Hash("CorrectHorseBatteryStaple!");
        string hash2 = hasher.Hash("CorrectHorseBatteryStaple!");

        hash1.Should().NotBe(hash2, "different random salts must produce distinct hashes");
        hasher.Verify("CorrectHorseBatteryStaple!", hash1).Should().BeTrue();
        hasher.Verify("WrongPassword!", hash1).Should().BeFalse();
    }

    [Fact]
    public async Task LoginHandler_WhenAccountIsLockedOut_ShouldReturnLockedOutEvenWithValidPassword()
    {
        var now = new DateTimeOffset(2026, 11, 26, 14, 0, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(now);
        var user = User.Register(Guid.NewGuid(), "locked@errify.vn", "valid-hash", now);
        for (int i = 0; i < 5; i++)
        {
            user.RecordFailedLogin(now);
        }

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        IPasswordHasher passwordHasher = Substitute.For<IPasswordHasher>();
        ITokenService tokenService = Substitute.For<ITokenService>();

        repository.FindByNormalizedEmailAsync("LOCKED@ERRIFY.VN", Arg.Any<CancellationToken>())
            .Returns(user);
        passwordHasher.Verify("CorrectPass123!", "valid-hash").Returns(true);

        var handler = new LoginCommandHandler(repository, unitOfWork, passwordHasher, tokenService, timeProvider);
        timeProvider.SetUtcNow(now.AddMinutes(5));

        Result<LoginResponse> result = await handler.HandleAsync(
            new LoginCommand("locked@errify.vn", "CorrectPass123!"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Identity.AccountLockedOut");
        tokenService.DidNotReceive().GenerateAccessToken(Arg.Any<User>());

        // Once 15 minutes have passed, login succeeds again
        timeProvider.SetUtcNow(now.AddMinutes(16));
        tokenService.GenerateAccessToken(user).Returns("jwt-access");
        tokenService.GenerateOpaqueToken().Returns("raw-refresh");
        tokenService.HashToken("raw-refresh").Returns("hash-refresh");
        tokenService.GetRefreshTokenLifetime().Returns(TimeSpan.FromDays(7));

        Result<LoginResponse> unlockedResult = await handler.HandleAsync(
            new LoginCommand("locked@errify.vn", "CorrectPass123!"),
            CancellationToken.None);

        unlockedResult.IsSuccess.Should().BeTrue();
        user.FailedLoginAttempts.Should().Be(0);
    }

    [Fact]
    public async Task RefreshTokenHandler_WhenRevokedTokenIsReused_ShouldRevokeEntireTokenFamily()
    {
        var now = new DateTimeOffset(2026, 11, 26, 14, 30, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(now);
        var userId = Guid.NewGuid();
        var familyId = Guid.NewGuid();

        var revokedToken = new RefreshToken(
            Guid.NewGuid(),
            userId,
            familyId,
            "reused-hash",
            now.AddMinutes(-10),
            now.AddDays(7));
        revokedToken.Revoke(now.AddMinutes(-5), "Rotated", Guid.NewGuid());

        var activeSibling = new RefreshToken(
            Guid.NewGuid(),
            userId,
            familyId,
            "active-sibling-hash",
            now.AddMinutes(-5),
            now.AddDays(7));

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        ITokenService tokenService = Substitute.For<ITokenService>();

        tokenService.HashToken("reused-raw-token").Returns("reused-hash");
        repository.FindRefreshTokenByHashAsync("reused-hash", Arg.Any<CancellationToken>())
            .Returns(revokedToken);
        repository.GetActiveRefreshTokensByFamilyAsync(familyId, Arg.Any<CancellationToken>())
            .Returns([activeSibling]);

        var handler = new RefreshTokenCommandHandler(repository, unitOfWork, tokenService, timeProvider);

        Result<RefreshTokenResponse> result = await handler.HandleAsync(
            new RefreshTokenCommand("reused-raw-token"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Identity.RefreshTokenReused");
        activeSibling.IsRevoked.Should().BeTrue();
        activeSibling.RevocationReason.Should().Contain("reuse");
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RefreshTokenHandler_WhenConcurrencyConflictOccurs_ShouldReturnConcurrencyConflict()
    {
        var now = new DateTimeOffset(2026, 11, 26, 14, 35, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(now);
        var user = User.Register(Guid.NewGuid(), "concurrent@errify.vn", "hash", now.AddMinutes(-30));
        var activeToken = new RefreshToken(
            Guid.NewGuid(),
            user.Id,
            Guid.NewGuid(),
            "active-hash",
            now.AddMinutes(-5),
            now.AddDays(7));

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        ITokenService tokenService = Substitute.For<ITokenService>();

        tokenService.HashToken("raw-refresh").Returns("active-hash");
        repository.FindRefreshTokenByHashAsync("active-hash", Arg.Any<CancellationToken>())
            .Returns(activeToken);
        repository.FindByIdAsync(user.Id, Arg.Any<CancellationToken>())
            .Returns(user);
        tokenService.GenerateAccessToken(user).Returns("jwt");
        tokenService.GenerateOpaqueToken().Returns("new-raw-refresh");
        tokenService.HashToken("new-raw-refresh").Returns("new-hash");
        tokenService.GetAccessTokenLifetime().Returns(TimeSpan.FromMinutes(15));
        tokenService.GetRefreshTokenLifetime().Returns(TimeSpan.FromDays(7));
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConcurrencyConflictException("Simulated xmin conflict"));

        var handler = new RefreshTokenCommandHandler(repository, unitOfWork, tokenService, timeProvider);

        Result<RefreshTokenResponse> result = await handler.HandleAsync(
            new RefreshTokenCommand("raw-refresh"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.ConcurrencyConflict);
        result.Error.Code.Should().Be("Identity.ConcurrencyConflict");
    }

    [Fact]
    public async Task LoginHandler_WhenConcurrencyConflictOccurs_ShouldReturnConcurrencyConflict()
    {
        var now = new DateTimeOffset(2026, 11, 26, 14, 40, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(now);
        var user = User.Register(Guid.NewGuid(), "concurrent.login@errify.vn", "valid-hash", now.AddMinutes(-30));

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        IPasswordHasher passwordHasher = Substitute.For<IPasswordHasher>();
        ITokenService tokenService = Substitute.For<ITokenService>();

        repository.FindByNormalizedEmailAsync("CONCURRENT.LOGIN@ERRIFY.VN", Arg.Any<CancellationToken>())
            .Returns(user);
        passwordHasher.Verify("CorrectPass123!", "valid-hash").Returns(true);
        tokenService.GenerateAccessToken(user).Returns("jwt");
        tokenService.GenerateOpaqueToken().Returns("raw-refresh");
        tokenService.HashToken("raw-refresh").Returns("hash-refresh");
        tokenService.GetAccessTokenLifetime().Returns(TimeSpan.FromMinutes(15));
        tokenService.GetRefreshTokenLifetime().Returns(TimeSpan.FromDays(7));
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConcurrencyConflictException("Simulated xmin conflict"));

        var handler = new LoginCommandHandler(repository, unitOfWork, passwordHasher, tokenService, timeProvider);

        Result<LoginResponse> result = await handler.HandleAsync(
            new LoginCommand("concurrent.login@errify.vn", "CorrectPass123!"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.ConcurrencyConflict);
        result.Error.Code.Should().Be("Identity.ConcurrencyConflict");
    }

    [Fact]
    public async Task VerifyEmailHandler_WhenConcurrencyConflictOccurs_ShouldReturnConcurrencyConflict()
    {
        var now = new DateTimeOffset(2026, 11, 26, 14, 45, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(now);
        var user = User.Register(Guid.NewGuid(), "concurrent.verify@errify.vn", "valid-hash", now.AddMinutes(-30));
        var token = new EmailVerificationToken(
            Guid.NewGuid(),
            user.Id,
            "verify-hash",
            now.AddMinutes(-10),
            now.AddHours(24));

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        ITokenService tokenService = Substitute.For<ITokenService>();

        repository.FindByNormalizedEmailAsync("CONCURRENT.VERIFY@ERRIFY.VN", Arg.Any<CancellationToken>())
            .Returns(user);
        tokenService.HashToken("raw-verify").Returns("verify-hash");
        repository.FindEmailVerificationTokenAsync(user.Id, "verify-hash", Arg.Any<CancellationToken>())
            .Returns(token);
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ConcurrencyConflictException("Simulated xmin conflict"));

        var handler = new VerifyEmailCommandHandler(repository, unitOfWork, tokenService, timeProvider);

        Result result = await handler.HandleAsync(
            new VerifyEmailCommand("concurrent.verify@errify.vn", "raw-verify"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.ConcurrencyConflict);
        result.Error.Code.Should().Be("Identity.ConcurrencyConflict");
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
}
