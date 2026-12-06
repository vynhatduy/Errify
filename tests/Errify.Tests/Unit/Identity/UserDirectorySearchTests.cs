using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Queries.GetPublicUserIdentity;
using Errify.Identity.Application.Queries.SearchUsersDirectory;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.Identity;

[Trait("Category", "Unit")]
public sealed class UserDirectorySearchTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task SearchUsersDirectory_ShouldMaskOtherUsersEmail_AndRevealOwnOrAdminEmail()
    {
        Guid selfId = Guid.NewGuid();
        Guid otherId = Guid.NewGuid();

        User selfUser = User.Register(selfId, "alice@errify.app", "hash-1", FixedNow);
        User otherUser = User.Register(otherId, "bob.smith@example.com", "hash-2", FixedNow.AddMinutes(1));

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.SearchUsersDirectoryAsync("err", 8, Arg.Any<CancellationToken>())
            .Returns([selfUser, otherUser]);

        var handler = new SearchUsersDirectoryQueryHandler(repository);

        Result<IReadOnlyList<UserDirectoryItemDto>> learnerResult = await handler.HandleAsync(
            new SearchUsersDirectoryQuery("err", 8, ViewerUserId: selfId, ViewerIsAdmin: false));

        learnerResult.IsSuccess.Should().BeTrue();
        learnerResult.Value.Should().HaveCount(2);
        learnerResult.Value[0].EmailPreview.Should().Be("alice@errify.app");
        learnerResult.Value[0].DisplayName.Should().Be("alice");
        learnerResult.Value[1].EmailPreview.Should().BeEmpty();
        learnerResult.Value[1].Role.Should().BeEmpty();
        learnerResult.Value[1].DisplayName.Should().Be("bob.smith");

        Result<IReadOnlyList<UserDirectoryItemDto>> adminResult = await handler.HandleAsync(
            new SearchUsersDirectoryQuery("err", 8, ViewerUserId: Guid.NewGuid(), ViewerIsAdmin: true));

        adminResult.IsSuccess.Should().BeTrue();
        adminResult.Value[1].EmailPreview.Should().Be("bob.smith@example.com");
        adminResult.Value[1].Role.Should().Be(UserRoles.Learner);
    }

    [Fact]
    public async Task SearchUsersDirectory_WhenQueryBlank_ShouldReturnEmptyWithoutQueryingRepository()
    {
        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        var handler = new SearchUsersDirectoryQueryHandler(repository);

        Result<IReadOnlyList<UserDirectoryItemDto>> result = await handler.HandleAsync(
            new SearchUsersDirectoryQuery("   ", 8));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
        await repository.DidNotReceiveWithAnyArgs().SearchUsersDirectoryAsync(default!, default, default);
    }

    [Fact]
    public async Task GetPublicUserIdentity_ShouldReturnMaskedSummaryOrNotFound()
    {
        Guid userId = Guid.NewGuid();
        User user = User.Register(userId, "learner@errify.vn", "hash-3", FixedNow, UserRoles.Learner);

        IIdentityRepository repository = Substitute.For<IIdentityRepository>();
        repository.FindByIdAsync(userId, Arg.Any<CancellationToken>()).Returns(user);

        var handler = new GetPublicUserIdentityQueryHandler(repository);

        Result<PublicUserIdentityDto> found = await handler.HandleAsync(
            new GetPublicUserIdentityQuery(userId, ViewerUserId: null, ViewerIsAdmin: false));

        found.IsSuccess.Should().BeTrue();
        found.Value.DisplayName.Should().Be("learner");
        found.Value.EmailPreview.Should().Be("le***@errify.vn");

        Result<PublicUserIdentityDto> missing = await handler.HandleAsync(
            new GetPublicUserIdentityQuery(Guid.NewGuid()));

        missing.IsFailure.Should().BeTrue();
    }
}
