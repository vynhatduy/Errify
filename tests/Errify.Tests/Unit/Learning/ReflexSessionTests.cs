using System.Text.Json;
using Errify.ErrorAnalysis.Contracts;
using Errify.Learning.Application.Abstractions;
using Errify.Learning.Application.Commands.StartReflexSession;
using Errify.Learning.Application.Commands.SubmitReflexAttempt;
using Errify.Learning.Application.Models;
using Errify.Learning.Contracts;
using Errify.Learning.Domain.Entities;
using Errify.Learning.Domain.Enums;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.Learning;

[Trait("Category", "Unit")]
public sealed class ReflexSessionTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 4, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task StartReflexSession_ShouldPrioritizeWeakPatternsAndHideAnswers_Inv01()
    {
        Guid userId = Guid.NewGuid();
        Guid q1 = Guid.NewGuid();
        Guid q2 = Guid.NewGuid();

        IReflexSessionRepository repository = Substitute.For<IReflexSessionRepository>();
        ILearningUnitOfWork unitOfWork = Substitute.For<ILearningUnitOfWork>();
        IQuestionBankGateway questionGateway = Substitute.For<IQuestionBankGateway>();
        IErrorAnalysisGateway errorGateway = Substitute.For<IErrorAnalysisGateway>();
        TimeProvider timeProvider = new FixedTimeProvider(FixedNow);

        errorGateway.GetTopErrorsAsync(userId, 5, Arg.Any<CancellationToken>())
            .Returns([new UserTopErrorContract("PAST_TENSE_MISSING_ED", 4, FixedNow.AddHours(-1))]);

        questionGateway.GetReflexClusteredQuestionsAsync(
                Arg.Is<IReadOnlyList<string>?>(p => p != null && p.Contains("PAST_TENSE_MISSING_ED")),
                2,
                3,
                null,
                Arg.Any<CancellationToken>())
            .Returns([
                new ReflexQuestionPromptContract(q1, "I ___ (walk) <yesterday>", "A1", "yesterday", []),
                new ReflexQuestionPromptContract(q2, "I ___ (walk) <every day>", "A1", "every day", [])
            ]);

        var handler = new StartReflexSessionCommandHandler(
            repository,
            unitOfWork,
            questionGateway,
            errorGateway,
            timeProvider);

        Result<ReflexSessionDto> result = await handler.HandleAsync(
            new StartReflexSessionCommand(userId, ClusterCount: 2, QuestionsPerCluster: 3),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Clusters.Should().HaveCount(2);
        result.Value.Clusters[0].SignalTag.Should().Be("yesterday");
        result.Value.Clusters[1].SignalTag.Should().Be("every day");

        string serialized = JsonSerializer.Serialize(result.Value);
        serialized.Should().NotContain("CorrectAnswer");
        serialized.Should().NotContain("ExplanationVi");
    }

    [Fact]
    public async Task SubmitReflexAttempt_WrongFirstTryThenCorrect_ShouldEmitFailureOnceAndUnlock()
    {
        Guid userId = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        Guid q1 = Guid.NewGuid();
        Guid q2 = Guid.NewGuid();

        var session = ReflexSession.Start(
            sessionId,
            userId,
            [
                (q1, "yesterday", 0, 0),
                (q2, "yesterday", 0, 1)
            ],
            FixedNow);

        IReflexSessionRepository repository = Substitute.For<IReflexSessionRepository>();
        ILearningUnitOfWork unitOfWork = Substitute.For<ILearningUnitOfWork>();
        IQuestionBankGateway questionGateway = Substitute.For<IQuestionBankGateway>();
        TimeProvider timeProvider = new FixedTimeProvider(FixedNow);

        repository.GetByIdAsync(sessionId, Arg.Any<CancellationToken>()).Returns(session);

        questionGateway.EvaluateReflexAttemptAsync(q1, "walk", null, Arg.Any<CancellationToken>())
            .Returns(new ReflexQuestionEvaluationContract(
                q1,
                IsCorrect: false,
                CorrectAnswer: "walked",
                ExplanationVi: "Dấu hiệu <yesterday> dùng quá khứ đơn.",
                ErrorPatternCodes: ["PAST_TENSE_MISSING_ED"]));

        questionGateway.EvaluateReflexAttemptAsync(q1, "walked", null, Arg.Any<CancellationToken>())
            .Returns(new ReflexQuestionEvaluationContract(
                q1,
                IsCorrect: true,
                CorrectAnswer: "walked",
                ExplanationVi: "Dấu hiệu <yesterday> dùng quá khứ đơn.",
                ErrorPatternCodes: ["PAST_TENSE_MISSING_ED"]));

        var handler = new SubmitReflexAttemptCommandHandler(
            repository,
            unitOfWork,
            questionGateway,
            timeProvider);

        // First attempt: wrong -> blocked, inline correction shown, Outbox failure emitted
        Result<ReflexAttemptResultDto> first = await handler.HandleAsync(
            new SubmitReflexAttemptCommand(sessionId, userId, q1, "walk", null),
            CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        first.Value.IsCorrect.Should().BeFalse();
        first.Value.IsUnlockedNext.Should().BeFalse();
        first.Value.IsFirstAttempt.Should().BeTrue();
        first.Value.CorrectAnswer.Should().Be("walked");
        first.Value.ExplanationVi.Should().Contain("yesterday");

        unitOfWork.Received(1).EnqueueIntegrationEvent(Arg.Any<QuestionFailedIntegrationEvent>());

        // Second attempt: corrected -> unlocked, no duplicate failure emitted
        Result<ReflexAttemptResultDto> second = await handler.HandleAsync(
            new SubmitReflexAttemptCommand(sessionId, userId, q1, "walked", null),
            CancellationToken.None);

        second.IsSuccess.Should().BeTrue();
        second.Value.IsCorrect.Should().BeTrue();
        second.Value.IsUnlockedNext.Should().BeTrue();
        second.Value.IsSessionCompleted.Should().BeFalse();
        session.Status.Should().Be(LearningSessionStatus.Active);

        unitOfWork.Received(1).EnqueueIntegrationEvent(Arg.Any<QuestionFailedIntegrationEvent>());
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
