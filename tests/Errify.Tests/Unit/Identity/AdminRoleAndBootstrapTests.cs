using System.IdentityModel.Tokens.Jwt;
using Errify.Identity.Application;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Commands.Register;
using Errify.Identity.Application.Commands.UnlockUser;
using Errify.Identity.Application.Commands.UpdateUserRole;
using Errify.Identity.Application.Queries.ListAdminUsers;
using Errify.Identity.Contracts;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Errify.Identity.Infrastructure.Security;
using Errify.SharedKernel.Exceptions;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Errify.Tests.Unit.Identity;

[Trait("Category", "Unit")]
public sealed class AdminRoleAndBootstrapTests
{
    [Fact]
    public void User_Role_ShouldDefaultToLearner_ValidateRole_AndSupportPromotion()
    {
        var now = new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.Zero);
        var user = User.Register(Guid.NewGuid(), "user@errify.vn", "hash", now);

        user.Role.Should().Be(UserRoles.Learner);

        user.PromoteToAdmin();
        user.Role.Should().Be(UserRoles.Admin);

        Action invalidAction = () => user.SetRole("SuperOwner");
        invalidAction.Should().Throw<DomainException>().Where(e => e.ErrorCode == "Identity.InvalidRole");
    }

    [Fact]
    public void JwtTokenService_ShouldIncludeRoleClaim_InGeneratedAccessToken()
    {
        var now = new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.Zero);
        var timeProvider = new TestTimeProvider(now);
        IOptions<JwtOptions> jwtOptions = Options.Create(new JwtOptions
        {
            Issuer = "Errify.Tests",
            Audience = "Errify.Clients",
            SigningKey = "test-signing-key-with-minimum-32-bytes-length",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        });

        var tokenService = new JwtTokenService(jwtOptions, timeProvider);
        var adminUser = User.Register(Guid.NewGuid(), "admin@errify.vn", "hash", now, UserRoles.Admin);

        string jwt = tokenService.GenerateAccessToken(adminUser);
        JwtSecurityToken parsed = new JwtSecurityTokenHandler().ReadJwtToken(jwt);

        parsed.Claims.Should().Contain(c => c.Type == "role" && c.Value == UserRoles.Admin);
    }

    [Fact]
    public async Task RegisterCommandHandler_WhenAutoPromoteFirstUserEnabled_ShouldPromoteOnlyFirstUser()
    {
        var now = new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.Zero);
        var timeProvider = new TestTimeProvider(now);

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        IPasswordHasher passwordHasher = Substitute.For<IPasswordHasher>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        IEmailVerificationNotifier notifier = Substitute.For<IEmailVerificationNotifier>();
        IAdminBootstrapSettings bootstrapSettings = Substitute.For<IAdminBootstrapSettings>();

        bootstrapSettings.AutoPromoteFirstUser.Returns(true);
        repository.ExistsByNormalizedEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        repository.AnyAdminExistsAsync(Arg.Any<CancellationToken>()).Returns(false, true);
        passwordHasher.Hash(Arg.Any<string>()).Returns("hashed");
        tokenService.GenerateOpaqueToken().Returns("verify-tok");
        tokenService.HashToken("verify-tok").Returns("verify-hash");

        var addedUsers = new List<User>();
        repository.AddUserAsync(Arg.Do<User>(u => addedUsers.Add(u)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var handler = new RegisterCommandHandler(
            repository,
            unitOfWork,
            passwordHasher,
            tokenService,
            notifier,
            timeProvider,
            bootstrapSettings);

        await handler.HandleAsync(new RegisterCommand("first@errify.vn", "StrongPass123!"), CancellationToken.None);
        await handler.HandleAsync(new RegisterCommand("second@errify.vn", "StrongPass123!"), CancellationToken.None);

        addedUsers.Should().HaveCount(2);
        addedUsers[0].Role.Should().Be(UserRoles.Admin);
        addedUsers[1].Role.Should().Be(UserRoles.Learner);
    }

    [Fact]
    public async Task AdminBootstrapSeeder_ShouldCreateAdminWhenMissing_AndPromoteExistingLearner()
    {
        var now = new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.Zero);
        var timeProvider = new TestTimeProvider(now);
        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        IPasswordHasher passwordHasher = Substitute.For<IPasswordHasher>();
        passwordHasher.Hash("AdminPass123!").Returns("admin-hash");

        repository.FindByNormalizedEmailAsync("ADMIN@ERRIFY.VN", Arg.Any<CancellationToken>())
            .Returns((User?)null);

        User? createdAdmin = null;
        repository.AddUserAsync(Arg.Do<User>(u => createdAdmin = u), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var seeder = new AdminBootstrapSeeder(
            repository,
            unitOfWork,
            passwordHasher,
            timeProvider,
            Options.Create(new AdminBootstrapOptions
            {
                Email = "admin@errify.vn",
                Password = "AdminPass123!"
            }),
            NullLogger<AdminBootstrapSeeder>.Instance);

        await seeder.SeedAsync(CancellationToken.None);

        createdAdmin.Should().NotBeNull();
        createdAdmin!.Role.Should().Be(UserRoles.Admin);
        createdAdmin.IsEmailVerified.Should().BeTrue();
        unitOfWork.Received(1).EnqueueIntegrationEvent(Arg.Any<UserRegisteredIntegrationEvent>());

        // Existing Learner case
        var existingLearner = User.Register(Guid.NewGuid(), "admin@errify.vn", "old-hash", now);
        repository.FindByNormalizedEmailAsync("ADMIN@ERRIFY.VN", Arg.Any<CancellationToken>())
            .Returns(existingLearner);

        await seeder.SeedAsync(CancellationToken.None);
        existingLearner.Role.Should().Be(UserRoles.Admin);
    }

    [Fact]
    public async Task UpdateUserRoleCommandHandler_ShouldPromoteDemote_AndPreventSelfOrLastAdminDemotion()
    {
        var now = new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero);
        var timeProvider = new TestTimeProvider(now);
        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        Guid actorId = Guid.NewGuid();
        var actorAdmin = User.Register(actorId, "actor@errify.vn", "hash", now, UserRoles.Admin);
        var targetUser = User.Register(Guid.NewGuid(), "target@errify.vn", "hash", now, UserRoles.Learner);

        repository.FindByIdAsync(actorId, Arg.Any<CancellationToken>()).Returns(actorAdmin);
        repository.FindByIdAsync(targetUser.Id, Arg.Any<CancellationToken>()).Returns(targetUser);

        var handler = new UpdateUserRoleCommandHandler(repository, unitOfWork, timeProvider);

        // 1. Promote Learner -> Admin
        var promoted = await handler.HandleAsync(
            new UpdateUserRoleCommand(targetUser.Id, UserRoles.Admin, actorId),
            CancellationToken.None);
        promoted.IsSuccess.Should().BeTrue();
        promoted.Value.Role.Should().Be(UserRoles.Admin);

        // 2. Reject self-demotion
        var selfDemote = await handler.HandleAsync(
            new UpdateUserRoleCommand(actorId, UserRoles.Learner, actorId),
            CancellationToken.None);
        selfDemote.IsFailure.Should().BeTrue();
        selfDemote.Error.Should().Be(IdentityErrors.CannotDemoteSelf);

        // 3. Reject demoting when only 1 Admin exists
        repository.CountAdminsAsync(Arg.Any<CancellationToken>()).Returns(1);
        var lastAdminDemote = await handler.HandleAsync(
            new UpdateUserRoleCommand(targetUser.Id, UserRoles.Learner, actorId),
            CancellationToken.None);
        lastAdminDemote.IsFailure.Should().BeTrue();
        lastAdminDemote.Error.Should().Be(IdentityErrors.CannotDemoteLastAdmin);

        // 4. Succeed when 2+ Admins exist
        repository.CountAdminsAsync(Arg.Any<CancellationToken>()).Returns(2);
        var demoted = await handler.HandleAsync(
            new UpdateUserRoleCommand(targetUser.Id, UserRoles.Learner, actorId),
            CancellationToken.None);
        demoted.IsSuccess.Should().BeTrue();
        demoted.Value.Role.Should().Be(UserRoles.Learner);
    }

    [Fact]
    public async Task UnlockUserCommandHandler_ShouldClearLockoutAndResetFailedAttempts()
    {
        var now = new DateTimeOffset(2026, 11, 28, 8, 0, 0, TimeSpan.Zero);
        var timeProvider = new TestTimeProvider(now);
        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var user = User.Register(Guid.NewGuid(), "locked@errify.vn", "hash", now);
        for (int i = 0; i < User.MaxFailedAccessAttempts; i++)
        {
            user.RecordFailedLogin(now);
        }

        user.IsLockedOut(now).Should().BeTrue();
        repository.FindByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var handler = new UnlockUserCommandHandler(repository, unitOfWork, timeProvider);
        var unlocked = await handler.HandleAsync(new UnlockUserCommand(user.Id), CancellationToken.None);

        unlocked.IsSuccess.Should().BeTrue();
        unlocked.Value.IsLockedOut.Should().BeFalse();
        unlocked.Value.FailedLoginAttempts.Should().Be(0);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
