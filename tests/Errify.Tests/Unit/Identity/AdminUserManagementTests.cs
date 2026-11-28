using Errify.Identity.Application;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Commands.DeleteUser;
using Errify.Identity.Application.Commands.LockUser;
using Errify.Identity.Application.Commands.UpdateAdminUser;
using Errify.Identity.Application.Queries.ListAdminUsers;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.Identity;

[Trait("Category", "Unit")]
public sealed class AdminUserManagementTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task LockUserCommandHandler_ShouldLockLearner_AndRejectSelfOrLastAdmin()
    {
        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var timeProvider = new FixedTimeProvider(FixedNow);

        Guid actorId = Guid.NewGuid();
        var learner = User.Register(Guid.NewGuid(), "learner@errify.vn", "hash", FixedNow, UserRoles.Learner);
        var selfAdmin = User.Register(actorId, "admin@errify.vn", "hash", FixedNow, UserRoles.Admin);
        var otherAdmin = User.Register(Guid.NewGuid(), "lastadmin@errify.vn", "hash", FixedNow, UserRoles.Admin);

        repository.FindByIdAsync(learner.Id, Arg.Any<CancellationToken>()).Returns(learner);
        repository.FindByIdAsync(selfAdmin.Id, Arg.Any<CancellationToken>()).Returns(selfAdmin);
        repository.FindByIdAsync(otherAdmin.Id, Arg.Any<CancellationToken>()).Returns(otherAdmin);
        repository.CountAdminsAsync(Arg.Any<CancellationToken>()).Returns(1);

        var handler = new LockUserCommandHandler(repository, unitOfWork, timeProvider);

        Result<AdminUserDto> ok = await handler.HandleAsync(new LockUserCommand(learner.Id, 60, actorId), CancellationToken.None);
        ok.IsSuccess.Should().BeTrue();
        ok.Value.IsLockedOut.Should().BeTrue();
        ok.Value.LockoutEndUtc.Should().Be(FixedNow.AddMinutes(60));

        Result<AdminUserDto> selfResult = await handler.HandleAsync(new LockUserCommand(selfAdmin.Id, 60, actorId), CancellationToken.None);
        selfResult.IsFailure.Should().BeTrue();
        selfResult.Error.Should().Be(IdentityErrors.CannotLockSelf);

        Result<AdminUserDto> lastAdminResult = await handler.HandleAsync(new LockUserCommand(otherAdmin.Id, 60, actorId), CancellationToken.None);
        lastAdminResult.IsFailure.Should().BeTrue();
        lastAdminResult.Error.Should().Be(IdentityErrors.CannotLockLastAdmin);
    }

    [Fact]
    public async Task DeleteUserCommandHandler_ShouldDeleteLearner_AndProtectSelfAndLastAdmin()
    {
        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        Guid actorId = Guid.NewGuid();
        var learner = User.Register(Guid.NewGuid(), "learner@errify.vn", "hash", FixedNow, UserRoles.Learner);
        var selfAdmin = User.Register(actorId, "admin@errify.vn", "hash", FixedNow, UserRoles.Admin);
        var lastAdmin = User.Register(Guid.NewGuid(), "onlyadmin@errify.vn", "hash", FixedNow, UserRoles.Admin);

        repository.FindByIdAsync(learner.Id, Arg.Any<CancellationToken>()).Returns(learner);
        repository.FindByIdAsync(selfAdmin.Id, Arg.Any<CancellationToken>()).Returns(selfAdmin);
        repository.FindByIdAsync(lastAdmin.Id, Arg.Any<CancellationToken>()).Returns(lastAdmin);
        repository.CountAdminsAsync(Arg.Any<CancellationToken>()).Returns(1);

        var handler = new DeleteUserCommandHandler(repository, unitOfWork);

        Result deleteLearner = await handler.HandleAsync(new DeleteUserCommand(learner.Id, actorId), CancellationToken.None);
        deleteLearner.IsSuccess.Should().BeTrue();
        repository.Received(1).RemoveUser(learner);

        Result deleteSelf = await handler.HandleAsync(new DeleteUserCommand(selfAdmin.Id, actorId), CancellationToken.None);
        deleteSelf.IsFailure.Should().BeTrue();
        deleteSelf.Error.Should().Be(IdentityErrors.CannotDeleteSelf);

        Result deleteLastAdmin = await handler.HandleAsync(new DeleteUserCommand(lastAdmin.Id, actorId), CancellationToken.None);
        deleteLastAdmin.IsFailure.Should().BeTrue();
        deleteLastAdmin.Error.Should().Be(IdentityErrors.CannotDeleteLastAdmin);
    }

    [Fact]
    public async Task UpdateAdminUserCommandHandler_ShouldUpdateRoleVerificationAndLockAtomically()
    {
        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var timeProvider = new FixedTimeProvider(FixedNow);

        Guid actorId = Guid.NewGuid();
        var learner = User.Register(Guid.NewGuid(), "student@errify.vn", "hash", FixedNow, UserRoles.Learner);
        repository.FindByIdAsync(learner.Id, Arg.Any<CancellationToken>()).Returns(learner);

        var handler = new UpdateAdminUserCommandHandler(repository, unitOfWork, timeProvider);

        Result<AdminUserDto> result = await handler.HandleAsync(
            new UpdateAdminUserCommand(learner.Id, UserRoles.Admin, true, "lock", 1440, actorId),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Role.Should().Be(UserRoles.Admin);
        result.Value.IsEmailVerified.Should().BeTrue();
        result.Value.IsLockedOut.Should().BeTrue();
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
