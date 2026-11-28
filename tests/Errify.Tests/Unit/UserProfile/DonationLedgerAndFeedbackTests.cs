using Errify.SharedKernel.Results;
using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Application.Commands.DonationRecords;
using Errify.UserProfile.Application.Commands.Feedbacks;
using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Domain.Entities;
using Errify.UserProfile.Domain.Enums;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.UserProfile;

[Trait("Category", "Unit")]
public sealed class DonationLedgerAndFeedbackTests
{
    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RecordDonation_WhenSameDonorContributesMultipleTimes_ShouldAccumulateInsteadOfAddingDuplicate()
    {
        var store = new List<DonationRecord>();
        IDonationRecordRepository repo = Substitute.For<IDonationRecordRepository>();
        repo.GetByNormalizedKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => store.FirstOrDefault(x => x.NormalizedDonorKey == ci.Arg<string>()));
        repo.AddAsync(Arg.Any<DonationRecord>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                store.Add(ci.Arg<DonationRecord>());
                return Task.CompletedTask;
            });

        IUserProfileUnitOfWork uow = Substitute.For<IUserProfileUnitOfWork>();
        var handler = new RecordDonationCommandHandler(repo, uow, new FixedTimeProvider(FixedNow));
        Guid adminId = Guid.NewGuid();

        Result<RecordDonationResultDto> first = await handler.HandleAsync(
            new RecordDonationCommand("Nguyễn Văn A", 50_000, "Ủng hộ lần 1", adminId));

        first.IsSuccess.Should().BeTrue();
        first.Value.WasMerged.Should().BeFalse();
        first.Value.Record.TotalAmountVnd.Should().Be(50_000);
        first.Value.Record.DonationCount.Should().Be(1);

        Result<RecordDonationResultDto> second = await handler.HandleAsync(
            new RecordDonationCommand("  nguyễn   văn a  ", 100_000, "Ủng hộ lần 2", adminId));

        second.IsSuccess.Should().BeTrue();
        second.Value.WasMerged.Should().BeTrue();
        second.Value.Record.TotalAmountVnd.Should().Be(150_000);
        second.Value.Record.DonationCount.Should().Be(2);
        second.Value.Record.LastNote.Should().Be("Ủng hộ lần 2");
        store.Should().HaveCount(1);
    }

    [Fact]
    public async Task SubmitAndResolveFeedback_ShouldStoreUserFeedbackAndAdminReply()
    {
        UserFeedback? stored = null;
        IUserFeedbackRepository repo = Substitute.For<IUserFeedbackRepository>();
        repo.AddAsync(Arg.Any<UserFeedback>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                stored = ci.Arg<UserFeedback>();
                return Task.CompletedTask;
            });
        repo.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => stored);

        IUserProfileUnitOfWork uow = Substitute.For<IUserProfileUnitOfWork>();

        var submitHandler = new SubmitUserFeedbackCommandHandler(repo, uow, new FixedTimeProvider(FixedNow));
        Guid userId = Guid.NewGuid();
        Result<UserFeedbackDto> created = await submitHandler.HandleAsync(
            new SubmitUserFeedbackCommand(
                userId,
                "Minh Quân",
                "quan@errify.test",
                FeedbackCategory.FeatureRequest,
                "Thêm chế độ luyện nghe",
                "Mong hệ thống thêm chế độ luyện nghe theo chủ đề."));

        created.IsSuccess.Should().BeTrue();
        created.Value.Status.Should().Be(FeedbackStatus.New);
        stored.Should().NotBeNull();

        Guid adminId = Guid.NewGuid();
        var resolveHandler = new ResolveUserFeedbackCommandHandler(repo, uow, new FixedTimeProvider(FixedNow.AddHours(1)));
        Result<UserFeedbackDto> resolved = await resolveHandler.HandleAsync(
            new ResolveUserFeedbackCommand(created.Value.Id, FeedbackStatus.Resolved, "Đã đưa vào lộ trình quý tới!", adminId));

        resolved.IsSuccess.Should().BeTrue();
        resolved.Value.Status.Should().Be(FeedbackStatus.Resolved);
        resolved.Value.AdminReply.Should().Be("Đã đưa vào lộ trình quý tới!");
        resolved.Value.HandledByAdminId.Should().Be(adminId);
    }
}
