using System.Text.Json;
using Errify.AdaptiveLearning.Application;
using Errify.AdaptiveLearning.Application.Abstractions;
using Errify.AdaptiveLearning.Application.Commands.GenerateDailyReview;
using Errify.AdaptiveLearning.Application.Models;
using Errify.AdaptiveLearning.Application.Queries.GetTodayReviewQueue;
using Errify.AdaptiveLearning.Contracts;
using Errify.AdaptiveLearning.Domain.Entities;
using Errify.AdaptiveLearning.Domain.Enums;
using Errify.ErrorAnalysis.Contracts;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.AdaptiveLearning;

[Trait("Category", "Unit")]
public sealed class AdaptiveLearningDomainAndApplicationTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FixedDate = DateOnly.FromDateTime(FixedUtcNow.UtcDateTime);

    [Fact]
    public void DailyReviewQueue_Create_ShouldInitializePendingQueueWithOrderedItems()
    {
        Guid queueId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        Guid q1 = Guid.NewGuid();
        Guid q2 = Guid.NewGuid();

        DailyReviewQueue queue = DailyReviewQueue.Create(
            queueId,
            userId,
            FixedDate,
            [
                new DailyReviewItemSpec("THIRD_PERSON_S_MISSING", q1),
                new DailyReviewItemSpec("ARTICLE_MISSING", q2)
            ],
            FixedUtcNow);

        queue.Id.Should().Be(queueId);
        queue.UserId.Should().Be(userId);
        queue.Date.Should().Be(FixedDate);
        queue.Status.Should().Be(DailyReviewQueueStatus.Pending);
        queue.Items.Should().HaveCount(2);
        queue.Items.Select(i => i.OrderIndex).Should().ContainInOrder(0, 1);

        queue.MarkCompleted();
        queue.Status.Should().Be(DailyReviewQueueStatus.Completed);
    }

    [Fact]
    public void DailyReviewQueue_Create_ShouldRejectEmptyOrDuplicateQuestionIds()
    {
        Guid userId = Guid.NewGuid();
        Guid dupQuestion = Guid.NewGuid();

        Action emptyAct = () => DailyReviewQueue.Create(
            Guid.NewGuid(),
            userId,
            FixedDate,
            Array.Empty<DailyReviewItemSpec>(),
            FixedUtcNow);
        emptyAct.Should().Throw<DomainException>().Where(e => e.Error.Code == "AdaptiveLearning.EmptyQueue");

        Action dupAct = () => DailyReviewQueue.Create(
            Guid.NewGuid(),
            userId,
            FixedDate,
            [
                new DailyReviewItemSpec("THIRD_PERSON_S_MISSING", dupQuestion),
                new DailyReviewItemSpec("ARTICLE_MISSING", dupQuestion)
            ],
            FixedUtcNow);
        dupAct.Should().Throw<DomainException>().Where(e => e.Error.Code == "AdaptiveLearning.DuplicateQuestion");
    }

    [Fact]
    [Trait("Invariant", "INV-01")]
    public async Task GenerateDailyReviewCommandHandler_ShouldAggregateTop3ErrorsAndQuestions_WithoutAnswerLeakage()
    {
        Guid userId = Guid.NewGuid();
        Guid[] p1Questions = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Guid[] p2Questions = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Guid[] p3Questions = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];

        IErrorAnalysisGateway errorGateway = Substitute.For<IErrorAnalysisGateway>();
        IQuestionBankGateway questionGateway = Substitute.For<IQuestionBankGateway>();
        IDailyReviewQueueRepository repository = Substitute.For<IDailyReviewQueueRepository>();
        IAdaptiveLearningUnitOfWork unitOfWork = Substitute.For<IAdaptiveLearningUnitOfWork>();

        repository.GetByUserAndDateAsync(userId, FixedDate, Arg.Any<CancellationToken>())
            .Returns((DailyReviewQueue?)null);

        errorGateway.GetTopErrorsAsync(userId, 3, Arg.Any<CancellationToken>())
            .Returns(
            [
                new UserTopErrorContract("THIRD_PERSON_S_MISSING", 10, FixedUtcNow.AddMinutes(-10)),
                new UserTopErrorContract("ARTICLE_A_AN_CONFUSION", 6, FixedUtcNow.AddMinutes(-20)),
                new UserTopErrorContract("PERFECT_VS_PAST_SIMPLE", 3, FixedUtcNow.AddMinutes(-30))
            ]);

        questionGateway.GetRandomQuestionsByPatternAsync(
                "THIRD_PERSON_S_MISSING",
                Arg.Any<int>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo => BuildPrompts(p1Questions, callInfo.ArgAt<int>(1)));

        questionGateway.GetRandomQuestionsByPatternAsync(
                "ARTICLE_A_AN_CONFUSION",
                Arg.Any<int>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo => BuildPrompts(p2Questions, callInfo.ArgAt<int>(1)));

        questionGateway.GetRandomQuestionsByPatternAsync(
                "PERFECT_VS_PAST_SIMPLE",
                Arg.Any<int>(),
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo => BuildPrompts(p3Questions, callInfo.ArgAt<int>(1)));

        var handler = new GenerateDailyReviewCommandHandler(
            errorGateway,
            questionGateway,
            repository,
            unitOfWork,
            new FixedTimeProvider(FixedUtcNow));

        Result<DailyReviewQueueDto> result = await handler.HandleAsync(
            new GenerateDailyReviewCommand(userId, TargetQuestionCount: 12),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Date.Should().Be(FixedDate);
        result.Value.Status.Should().Be(DailyReviewQueueStatus.Pending);
        result.Value.Items.Should().HaveCount(12);
        result.Value.Items.Select(i => i.QuestionId).Should().OnlyHaveUniqueItems();
        result.Value.Items.Select(i => i.ErrorPatternCode).Distinct()
            .Should().BeEquivalentTo(["THIRD_PERSON_S_MISSING", "ARTICLE_A_AN_CONFUSION", "PERFECT_VS_PAST_SIMPLE"]);

        string json = JsonSerializer.Serialize(result.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web)).ToLowerInvariant();
        json.Should().NotContain("iscorrect");
        json.Should().NotContain("explanationvi");

        await repository.Received(1).AddAsync(
            Arg.Is<DailyReviewQueue>(q => q.Items.Count == 12 && q.Date == FixedDate),
            Arg.Any<CancellationToken>());
        unitOfWork.Received(1).EnqueueIntegrationEvent(
            Arg.Is<DailyReviewQueueGeneratedEvent>(e =>
                e.UserId == userId &&
                e.ReviewDate == FixedDate &&
                e.QuestionCount == 12));
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GenerateDailyReviewCommandHandler_WhenAlreadyGeneratedToday_ShouldReturnExistingQueueIdempotently()
    {
        Guid userId = Guid.NewGuid();
        Guid existingQ = Guid.NewGuid();
        var existingQueue = DailyReviewQueue.Create(
            Guid.NewGuid(),
            userId,
            FixedDate,
            [new DailyReviewItemSpec("ARTICLE_MISSING", existingQ)],
            FixedUtcNow.AddHours(-1));

        IErrorAnalysisGateway errorGateway = Substitute.For<IErrorAnalysisGateway>();
        IQuestionBankGateway questionGateway = Substitute.For<IQuestionBankGateway>();
        IDailyReviewQueueRepository repository = Substitute.For<IDailyReviewQueueRepository>();
        IAdaptiveLearningUnitOfWork unitOfWork = Substitute.For<IAdaptiveLearningUnitOfWork>();

        repository.GetByUserAndDateAsync(userId, FixedDate, Arg.Any<CancellationToken>()).Returns(existingQueue);
        questionGateway.GetPromptsByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, QuestionPromptContract>
            {
                [existingQ] = new(existingQ, "She bought ___ book.", "A1", [new(Guid.NewGuid(), "a", 0), new(Guid.NewGuid(), "an", 1)])
            });

        var handler = new GenerateDailyReviewCommandHandler(
            errorGateway,
            questionGateway,
            repository,
            unitOfWork,
            new FixedTimeProvider(FixedUtcNow));

        Result<DailyReviewQueueDto> result = await handler.HandleAsync(
            new GenerateDailyReviewCommand(userId, TargetQuestionCount: 12),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.QueueId.Should().Be(existingQueue.Id);
        await errorGateway.DidNotReceive().GetTopErrorsAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GenerateDailyReviewCommandHandler_WhenUserHasNoErrors_ShouldReturnFailure()
    {
        Guid userId = Guid.NewGuid();
        IErrorAnalysisGateway errorGateway = Substitute.For<IErrorAnalysisGateway>();
        IQuestionBankGateway questionGateway = Substitute.For<IQuestionBankGateway>();
        IDailyReviewQueueRepository repository = Substitute.For<IDailyReviewQueueRepository>();
        IAdaptiveLearningUnitOfWork unitOfWork = Substitute.For<IAdaptiveLearningUnitOfWork>();

        repository.GetByUserAndDateAsync(userId, FixedDate, Arg.Any<CancellationToken>()).Returns((DailyReviewQueue?)null);
        errorGateway.GetTopErrorsAsync(userId, 3, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<UserTopErrorContract>());

        var handler = new GenerateDailyReviewCommandHandler(
            errorGateway,
            questionGateway,
            repository,
            unitOfWork,
            new FixedTimeProvider(FixedUtcNow));

        Result<DailyReviewQueueDto> result = await handler.HandleAsync(
            new GenerateDailyReviewCommand(userId, TargetQuestionCount: 12),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(AdaptiveLearningErrors.NoUserErrorsRecorded);
    }

    [Fact]
    public async Task GetTodayReviewQueueQueryHandler_WhenMissing_ShouldReturnNotFound()
    {
        IDailyReviewQueueRepository repository = Substitute.For<IDailyReviewQueueRepository>();
        IQuestionBankGateway questionGateway = Substitute.For<IQuestionBankGateway>();
        Guid userId = Guid.NewGuid();
        repository.GetByUserAndDateAsync(userId, FixedDate, Arg.Any<CancellationToken>()).Returns((DailyReviewQueue?)null);

        var handler = new GetTodayReviewQueueQueryHandler(repository, questionGateway, new FixedTimeProvider(FixedUtcNow));
        Result<DailyReviewQueueDto> result = await handler.HandleAsync(new GetTodayReviewQueueQuery(userId), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(AdaptiveLearningErrors.QueueNotFoundForToday);
    }

    private static IReadOnlyList<QuestionPromptContract> BuildPrompts(Guid[] ids, int count)
    {
        return ids.Take(count)
            .Select(id => new QuestionPromptContract(
                id,
                $"Question {id:N}",
                "A1",
                [new(Guid.NewGuid(), "opt1", 0), new(Guid.NewGuid(), "opt2", 1)]))
            .ToList();
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
