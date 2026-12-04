using Errify.Identity.Application;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Commands.ForgotPassword;
using Errify.Identity.Application.Commands.Login;
using Errify.Identity.Application.Commands.RefreshToken;
using Errify.Identity.Application.Commands.Register;
using Errify.Identity.Application.Commands.ResetPassword;
using Errify.Identity.Application.Commands.VerifyEmail;
using Errify.Identity.Application.Models;
using Errify.Identity.Application.Queries.ValidatePasswordResetToken;
using Errify.Identity.Contracts;
using Errify.Identity.Domain.Entities;
using Errify.Identity.Infrastructure.Notifications;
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

    [Fact]
    public void PasswordResetToken_ShouldExpireAtExactFiveMinutesAndMarkUsed()
    {
        var created = new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);
        var expires = created.AddMinutes(5);
        var token = new PasswordResetToken(Guid.NewGuid(), Guid.NewGuid(), "hash-123", created, expires);

        token.IsUsed.Should().BeFalse();
        token.IsExpired(created.AddMinutes(4).AddSeconds(59)).Should().BeFalse();
        token.IsExpired(expires).Should().BeTrue();

        token.MarkUsed(created.AddMinutes(2));
        token.IsUsed.Should().BeTrue();
        token.UsedAtUtc.Should().Be(created.AddMinutes(2));
    }

    [Fact]
    public async Task ForgotPasswordHandler_WhenUserExistsAndSmtpConfigured_ShouldCreateFiveMinuteTokenAndSendLink()
    {
        var now = new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(now);
        var user = User.Register(Guid.NewGuid(), "reset.user@errify.vn", "old-hash", now.AddDays(-1));

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IPasswordResetNotifier notifier = Substitute.For<IPasswordResetNotifier>();
        IIdentitySettingsProvider settingsProvider = Substitute.For<IIdentitySettingsProvider>();

        settingsProvider.GetEffectiveSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(new EffectiveIdentitySettings(false, "smtp.example.com", 587, true, "u", "p", "noreply@errify.vn", "Errify"));
        repository.FindByNormalizedEmailAsync("RESET.USER@ERRIFY.VN", Arg.Any<CancellationToken>())
            .Returns(user);
        repository.GetLatestPasswordResetTokenCreatedAtAsync(user.Id, Arg.Any<CancellationToken>())
            .Returns((DateTimeOffset?)null);
        tokenService.GenerateOpaqueToken().Returns("raw-reset-token");
        tokenService.HashToken("raw-reset-token").Returns("hashed-reset-token");

        PasswordResetToken? savedToken = null;
        repository.AddPasswordResetTokenAsync(Arg.Do<PasswordResetToken>(t => savedToken = t), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var handler = new ForgotPasswordCommandHandler(
            repository,
            unitOfWork,
            tokenService,
            notifier,
            timeProvider,
            settingsProvider);

        Result result = await handler.HandleAsync(
            new ForgotPasswordCommand("reset.user@errify.vn", "https://errify.io.vn"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        savedToken.Should().NotBeNull();
        savedToken!.UserId.Should().Be(user.Id);
        savedToken.TokenHash.Should().Be("hashed-reset-token");
        savedToken.ExpiresAtUtc.Should().Be(now.AddMinutes(5));

        await repository.Received(1).InvalidateUnusedPasswordResetTokensAsync(user.Id, now, Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await notifier.Received(1).NotifyAsync(
            user.Id,
            "reset.user@errify.vn",
            "https://errify.io.vn/reset-password?token=raw-reset-token",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ForgotPasswordHandler_WhenCooldownActive_ShouldReturnCooldownError()
    {
        var now = new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(now);
        var user = User.Register(Guid.NewGuid(), "cooldown@errify.vn", "old-hash", now.AddDays(-1));

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IPasswordResetNotifier notifier = Substitute.For<IPasswordResetNotifier>();

        repository.FindByNormalizedEmailAsync("COOLDOWN@ERRIFY.VN", Arg.Any<CancellationToken>())
            .Returns(user);
        repository.GetLatestPasswordResetTokenCreatedAtAsync(user.Id, Arg.Any<CancellationToken>())
            .Returns(now.AddSeconds(-30));

        var handler = new ForgotPasswordCommandHandler(
            repository,
            unitOfWork,
            tokenService,
            notifier,
            timeProvider);

        Result result = await handler.HandleAsync(
            new ForgotPasswordCommand("cooldown@errify.vn", "https://errify.io.vn"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.PasswordResetCooldownActive);
        await notifier.DidNotReceiveWithAnyArgs().NotifyAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task ResetPasswordHandler_WhenTokenValid_ShouldUpdatePasswordMarkUsedAndRevokeRefreshTokens()
    {
        var now = new DateTimeOffset(2026, 12, 4, 8, 3, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(now);
        var user = User.Register(Guid.NewGuid(), "valid.reset@errify.vn", "old-hash", now.AddDays(-1));
        var token = new PasswordResetToken(
            Guid.NewGuid(),
            user.Id,
            "hashed-token",
            now.AddMinutes(-3),
            now.AddMinutes(2));

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IPasswordHasher passwordHasher = Substitute.For<IPasswordHasher>();

        tokenService.HashToken("raw-token").Returns("hashed-token");
        repository.FindPasswordResetTokenByHashAsync("hashed-token", Arg.Any<CancellationToken>())
            .Returns(token);
        repository.FindByIdAsync(user.Id, Arg.Any<CancellationToken>())
            .Returns(user);
        passwordHasher.Hash("NewStrongPass123").Returns("new-hash");

        var handler = new ResetPasswordCommandHandler(
            repository,
            unitOfWork,
            tokenService,
            passwordHasher,
            timeProvider);

        Result result = await handler.HandleAsync(
            new ResetPasswordCommand("raw-token", "NewStrongPass123"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        user.PasswordHash.Should().Be("new-hash");
        token.IsUsed.Should().BeTrue();
        await repository.Received(1).RevokeAllUserRefreshTokensAsync(
            user.Id,
            now,
            "Password reset",
            Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResetPasswordHandler_WhenTokenExpiredAfterFiveMinutes_ShouldFail()
    {
        var created = new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(created.AddMinutes(5));
        var token = new PasswordResetToken(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "expired-hash",
            created,
            created.AddMinutes(5));

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IPasswordHasher passwordHasher = Substitute.For<IPasswordHasher>();

        tokenService.HashToken("expired-raw").Returns("expired-hash");
        repository.FindPasswordResetTokenByHashAsync("expired-hash", Arg.Any<CancellationToken>())
            .Returns(token);

        var handler = new ResetPasswordCommandHandler(
            repository,
            unitOfWork,
            tokenService,
            passwordHasher,
            timeProvider);

        Result result = await handler.HandleAsync(
            new ResetPasswordCommand("expired-raw", "NewStrongPass123"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(IdentityErrors.InvalidPasswordResetToken);
    }

    [Fact]
    public async Task ValidatePasswordResetTokenQueryHandler_ShouldValidateExpiryAndUsage()
    {
        var created = new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);
        var timeProvider = new MutableFakeTimeProvider(created.AddMinutes(4));
        var token = new PasswordResetToken(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "valid-hash",
            created,
            created.AddMinutes(5));

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        tokenService.HashToken("valid-raw").Returns("valid-hash");
        repository.FindPasswordResetTokenByHashAsync("valid-hash", Arg.Any<CancellationToken>())
            .Returns(token);

        var handler = new ValidatePasswordResetTokenQueryHandler(repository, tokenService, timeProvider);

        Result validResult = await handler.HandleAsync(new ValidatePasswordResetTokenQuery("valid-raw"), CancellationToken.None);
        validResult.IsSuccess.Should().BeTrue();

        timeProvider.SetUtcNow(created.AddMinutes(5));
        Result expiredResult = await handler.HandleAsync(new ValidatePasswordResetTokenQuery("valid-raw"), CancellationToken.None);
        expiredResult.IsFailure.Should().BeTrue();
        expiredResult.Error.Should().Be(IdentityErrors.InvalidPasswordResetToken);
    }

    [Fact]
    public void EmailTemplateBuilder_ShouldRenderResponsiveHtmlWithEncodedInputsAndExpiryNotices()
    {
        var otpEmail = EmailTemplateBuilder.BuildOtpVerification(
            "user+test@errify.vn",
            "123456",
            "https://errify.io.vn/verify-email");
        otpEmail.HtmlBody.Should().Contain("<!DOCTYPE html>");
        otpEmail.HtmlBody.Should().Contain("#F4F5F7");
        otpEmail.HtmlBody.Should().Contain("#1D4ED8");
        otpEmail.HtmlBody.Should().Contain("123456");
        otpEmail.HtmlBody.Should().Contain(System.Net.WebUtility.HtmlEncode("15 phút"));
        otpEmail.HtmlBody.Should().Contain("user+test@errify.vn");
        otpEmail.HtmlBody.Should().Contain(System.Net.WebUtility.HtmlEncode("Xác thực tài khoản ngay"));
        otpEmail.HtmlBody.Should().Contain("Trân trọng");
        otpEmail.HtmlBody.Should().Contain(System.Net.WebUtility.HtmlEncode("Đội ngũ Errify"));
        otpEmail.HtmlBody.Should().Contain("<hr");
        otpEmail.PlainTextBody.Should().Contain("123456");

        var resetEmail = EmailTemplateBuilder.BuildPasswordReset(
            "user@errify.vn",
            "https://errify.io.vn/reset-password?token=abc&x=1");
        resetEmail.HtmlBody.Should().Contain("<!DOCTYPE html>");
        resetEmail.HtmlBody.Should().Contain("#F4F5F7");
        resetEmail.HtmlBody.Should().Contain("#1D4ED8");
        resetEmail.HtmlBody.Should().Contain(System.Net.WebUtility.HtmlEncode("5 phút"));
        resetEmail.HtmlBody.Should().Contain("https://errify.io.vn/reset-password?token=abc&amp;x=1");
        resetEmail.HtmlBody.Should().Contain(System.Net.WebUtility.HtmlEncode("Đặt lại mật khẩu ngay"));
        resetEmail.PlainTextBody.Should().Contain("https://errify.io.vn/reset-password?token=abc&x=1");

        var testEmail = EmailTemplateBuilder.BuildSmtpTest("admin@errify.vn");
        testEmail.HtmlBody.Should().Contain("#1D4ED8");
        testEmail.HtmlBody.Should().Contain("Errify Admin Console");
        testEmail.PlainTextBody.Should().Contain("Errify Admin Console");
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
