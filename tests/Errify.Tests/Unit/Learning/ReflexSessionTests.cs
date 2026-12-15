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

    [Fact]
    public async Task SubmitReflexAttempt_WrongFirstTry_ShouldEnqueueReviewItem_AndComputeSummaryOnComplete()
    {
        Guid userId = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        Guid q1 = Guid.NewGuid();
        Guid q2 = Guid.NewGuid();
        Guid q3 = Guid.NewGuid();

        var session = ReflexSession.Start(
            sessionId,
            userId,
            [
                (q1, "yesterday", 0, 0, "BlockedPast", "walk", "I ______ (walk) <yesterday>"),
                (q2, "every day", 1, 1, "BlockedPresent", "cook", "She ______ (cook) <every day>"),
                (q3, "yesterday", 2, 2, "Mixed", "go", "He ______ (go) <yesterday>")
            ],
            FixedNow);

        IReflexSessionRepository repository = Substitute.For<IReflexSessionRepository>();
        ILearningUnitOfWork unitOfWork = Substitute.For<ILearningUnitOfWork>();
        IQuestionBankGateway questionGateway = Substitute.For<IQuestionBankGateway>();
        TimeProvider timeProvider = new FixedTimeProvider(FixedNow);

        repository.GetByIdAsync(sessionId, Arg.Any<CancellationToken>()).Returns(session);

        questionGateway.GetPromptsByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, QuestionPromptContract>());

        questionGateway.GetReflexClusteredQuestionsAsync(Arg.Any<IReadOnlyList<string>?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns([]);

        questionGateway.EvaluateReflexAttemptAsync(q1, "walk", null, Arg.Any<CancellationToken>())
            .Returns(new ReflexQuestionEvaluationContract(q1, false, "walked", "yesterday → V-ed", ["PAST_TENSE_MISSING_ED"]));
        questionGateway.EvaluateReflexAttemptAsync(q1, "walked", null, Arg.Any<CancellationToken>())
            .Returns(new ReflexQuestionEvaluationContract(q1, true, "walked", "yesterday → V-ed", ["PAST_TENSE_MISSING_ED"]));
        questionGateway.EvaluateReflexAttemptAsync(q2, "cooks", null, Arg.Any<CancellationToken>())
            .Returns(new ReflexQuestionEvaluationContract(q2, true, "cooks", "every day + She → V-s", ["THIRD_PERSON_S_MISSING"]));
        questionGateway.EvaluateReflexAttemptAsync(q3, "went", null, Arg.Any<CancellationToken>())
            .Returns(new ReflexQuestionEvaluationContract(q3, true, "went", "yesterday → go → went", ["IRREGULAR_PAST_FORM_ERROR"]));

        var handler = new SubmitReflexAttemptCommandHandler(repository, unitOfWork, questionGateway, timeProvider);

        // 1. Wrong on q1 first try -> enqueues review item at end
        Result<ReflexAttemptResultDto> wrong = await handler.HandleAsync(
            new SubmitReflexAttemptCommand(sessionId, userId, q1, "walk", null, ResponseTimeMs: 3000),
            CancellationToken.None);

        wrong.IsSuccess.Should().BeTrue();
        wrong.Value.IsCorrect.Should().BeFalse();
        wrong.Value.TotalQuestions.Should().Be(4);
        wrong.Value.AppendedReviewItem.Should().NotBeNull();
        wrong.Value.AppendedReviewItem!.QuestionId.Should().Be(q1);
        wrong.Value.AppendedReviewItem.IsReviewItem.Should().BeTrue();
        wrong.Value.AppendedReviewItem.OrderIndex.Should().Be(3);

        // 2. Retry q1 -> unlocks next
        Result<ReflexAttemptResultDto> retry = await handler.HandleAsync(
            new SubmitReflexAttemptCommand(sessionId, userId, q1, "walked", null, ResponseTimeMs: 1200),
            CancellationToken.None);
        retry.Value.IsUnlockedNext.Should().BeTrue();
        retry.Value.IsSessionCompleted.Should().BeFalse();

        // 3. Pass q2 & q3 -> still not completed until review q1 is passed
        await handler.HandleAsync(new SubmitReflexAttemptCommand(sessionId, userId, q2, "cooks", null, ResponseTimeMs: 1000), CancellationToken.None);
        Result<ReflexAttemptResultDto> afterQ3 = await handler.HandleAsync(
            new SubmitReflexAttemptCommand(sessionId, userId, q3, "went", null, ResponseTimeMs: 2000),
            CancellationToken.None);
        afterQ3.Value.IsSessionCompleted.Should().BeFalse();

        // 4. Pass review q1 -> completes session and returns summary
        Result<ReflexAttemptResultDto> reviewPass = await handler.HandleAsync(
            new SubmitReflexAttemptCommand(sessionId, userId, q1, "walked", null, ResponseTimeMs: 900),
            CancellationToken.None);

        reviewPass.Value.IsSessionCompleted.Should().BeTrue();
        reviewPass.Value.Summary.Should().NotBeNull();
        reviewPass.Value.Summary!.MixedCorrectCount.Should().Be(1);
        reviewPass.Value.Summary.MixedTotalCount.Should().Be(1);
        reviewPass.Value.Summary.FirstAttemptCorrectCount.Should().Be(2);
        reviewPass.Value.Summary.TotalMainQuestions.Should().Be(3);
        reviewPass.Value.Summary.MedianResponseTimeSeconds.Should().Be(2.0);
        reviewPass.Value.Summary.WrongQuestions.Should().ContainSingle(w => w.QuestionId == q1 && w.CorrectAnswer == "walked");
    }

    [Fact]
    public async Task SubmitReflexAttempt_For10QuestionSessionWith2WrongInMixed_ShouldReport8Of10FirstAttemptAccuracy()
    {
        Guid userId = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        var items = new List<(Guid QuestionId, string SignalTag, int ClusterIndex, int OrderIndex, string Phase, string BaseVerb, string? PromptSentence)>();
        for (int i = 0; i < 10; i++)
        {
            string phase = i < 2 ? "BlockedPast" : i < 4 ? "BlockedPresent" : "Mixed";
            items.Add((Guid.NewGuid(), "yesterday", i < 2 ? 0 : i < 4 ? 1 : 2, i, phase, "walk", $"Sentence {i + 1}."));
        }

        var session = ReflexSession.Start(sessionId, userId, items, FixedNow);

        IReflexSessionRepository repository = Substitute.For<IReflexSessionRepository>();
        ILearningUnitOfWork unitOfWork = Substitute.For<ILearningUnitOfWork>();
        IQuestionBankGateway questionGateway = Substitute.For<IQuestionBankGateway>();
        repository.GetByIdAsync(sessionId, Arg.Any<CancellationToken>()).Returns(session);

        foreach (var item in items)
        {
            questionGateway.EvaluateReflexAttemptAsync(item.QuestionId, "wrong", null, Arg.Any<CancellationToken>())
                .Returns(new ReflexQuestionEvaluationContract(item.QuestionId, false, "walked", "yesterday → V-ed", ["PAST_TENSE_MISSING_ED"]));
            questionGateway.EvaluateReflexAttemptAsync(item.QuestionId, "walked", null, Arg.Any<CancellationToken>())
                .Returns(new ReflexQuestionEvaluationContract(item.QuestionId, true, "walked", "yesterday → V-ed", ["PAST_TENSE_MISSING_ED"]));
        }

        var handler = new SubmitReflexAttemptCommandHandler(repository, unitOfWork, questionGateway, new FixedTimeProvider(FixedNow));

        // Pass 8 main items on first try; fail 2 Mixed items on first try then pass them on retry
        for (int i = 0; i < 10; i++)
        {
            Guid qId = items[i].QuestionId;
            if (i is 6 or 8)
            {
                await handler.HandleAsync(new SubmitReflexAttemptCommand(sessionId, userId, qId, "wrong", null, 2500), CancellationToken.None);
                await handler.HandleAsync(new SubmitReflexAttemptCommand(sessionId, userId, qId, "walked", null, 1200), CancellationToken.None);
            }
            else
            {
                await handler.HandleAsync(new SubmitReflexAttemptCommand(sessionId, userId, qId, "walked", null, 2000), CancellationToken.None);
            }
        }

        // Pass the 2 appended review items
        await handler.HandleAsync(new SubmitReflexAttemptCommand(sessionId, userId, items[6].QuestionId, "walked", null, 1500), CancellationToken.None);
        Result<ReflexAttemptResultDto> finalResult = await handler.HandleAsync(
            new SubmitReflexAttemptCommand(sessionId, userId, items[8].QuestionId, "walked", null, 1500),
            CancellationToken.None);

        finalResult.IsSuccess.Should().BeTrue();
        finalResult.Value.IsSessionCompleted.Should().BeTrue();
        finalResult.Value.Summary.Should().NotBeNull();
        finalResult.Value.Summary!.FirstAttemptCorrectCount.Should().Be(8);
        finalResult.Value.Summary.TotalMainQuestions.Should().Be(10);
        finalResult.Value.Summary.MixedCorrectCount.Should().Be(4);
        finalResult.Value.Summary.MixedTotalCount.Should().Be(6);
        finalResult.Value.Summary.WrongQuestions.Should().HaveCount(2);
    }

    [Fact]
    public async Task StartReflexSession_WithQuestionCountAndTenseGroup_ShouldPassConfigurationAndAssignTensePhase()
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
            .Returns([]);

        questionGateway.GetReflexClusteredQuestionsAsync(
                Arg.Any<IReadOnlyList<string>?>(),
                3,
                3,
                null,
                10,
                "PresentPerfect",
                Arg.Any<CancellationToken>())
            .Returns([
                new ReflexQuestionPromptContract(q1, "I ___ (finish) <already>", "B1", "already", [], "finish", "PresentPerfect", false),
                new ReflexQuestionPromptContract(q2, "She ___ (live) here <since 2020>", "B1", "since 2020", [], "live", "PresentPerfect", false)
            ]);

        var handler = new StartReflexSessionCommandHandler(
            repository,
            unitOfWork,
            questionGateway,
            errorGateway,
            timeProvider);

        Result<ReflexSessionDto> result = await handler.HandleAsync(
            new StartReflexSessionCommand(userId, QuestionCount: 10, TenseGroup: "PresentPerfect"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Should().HaveCount(2);
        result.Value.Items.Should().OnlyContain(i => i.Phase == "PresentPerfect");
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
