using Errify.Identity.Application;
using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Commands.ChangeMyPassword;
using Errify.Identity.Application.Commands.UpdateMyAccount;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.Identity;

[Trait("Category", "Unit")]
public sealed class AccountAndPasswordTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task UpdateMyAccount_ShouldUpdateDisplayNameBioAndPhone()
    {
        Guid userId = Guid.NewGuid();
        User user = User.Register(userId, "minh@errify.vn", "hash-1", FixedNow);

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.FindByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = new UpdateMyAccountCommandHandler(repository, unitOfWork);
        Result<UserAccountInfoDto> result = await handler.HandleAsync(
            new UpdateMyAccountCommand(userId, "  Minh Anh  ", "Học IELTS 7.5", "0901234567"));

        result.IsSuccess.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Minh Anh");
        result.Value.Bio.Should().Be("Học IELTS 7.5");
        result.Value.PhoneNumber.Should().Be("0901234567");
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateMyAccount_WhenDisplayNameTooLong_ShouldFailValidation()
    {
        Guid userId = Guid.NewGuid();
        User user = User.Register(userId, "minh@errify.vn", "hash-1", FixedNow);

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.FindByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();

        var handler = new UpdateMyAccountCommandHandler(repository, unitOfWork);
        Result<UserAccountInfoDto> result = await handler.HandleAsync(
            new UpdateMyAccountCommand(userId, new string('A', 101), null, null));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Identity.InvalidDisplayName");
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ChangeMyPassword_ShouldValidateCurrentPasswordAndHashNewPassword()
    {
        Guid userId = Guid.NewGuid();
        User user = User.Register(userId, "minh@errify.vn", "old-hash", FixedNow);

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.FindByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);
        IIdentityUnitOfWork unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        IPasswordHasher hasher = Substitute.For<IPasswordHasher>();
        hasher.Verify("wrong-pass", "old-hash").Returns(false);
        hasher.Verify("OldPass123!", "old-hash").Returns(true);
        hasher.Hash("NewPass456!").Returns("new-hash");

        var handler = new ChangeMyPasswordCommandHandler(repository, unitOfWork, hasher);

        Result wrongCurrent = await handler.HandleAsync(new ChangeMyPasswordCommand(userId, "wrong-pass", "NewPass456!"));
        wrongCurrent.IsFailure.Should().BeTrue();
        wrongCurrent.Error.Should().Be(IdentityErrors.CurrentPasswordIncorrect);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        Result shortNew = await handler.HandleAsync(new ChangeMyPasswordCommand(userId, "OldPass123!", "12345"));
        shortNew.IsFailure.Should().BeTrue();
        shortNew.Error.Should().Be(IdentityErrors.InvalidPassword);

        Result samePassword = await handler.HandleAsync(new ChangeMyPasswordCommand(userId, "OldPass123!", "OldPass123!"));
        samePassword.IsFailure.Should().BeTrue();
        samePassword.Error.Should().Be(IdentityErrors.NewPasswordSameAsCurrent);

        Result success = await handler.HandleAsync(new ChangeMyPasswordCommand(userId, "OldPass123!", "NewPass456!"));
        success.IsSuccess.Should().BeTrue();
        user.PasswordHash.Should().Be("new-hash");
        await unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
