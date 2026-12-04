using Errify.Gamification.Contracts;
using Errify.Learning.Application.Abstractions;
using Errify.Learning.Application.Commands.StartSession;
using Errify.Learning.Application.Commands.SubmitAnswer;
using Errify.Learning.Application.Models;
using Errify.Learning.Domain.Entities;
using Errify.Learning.Domain.Enums;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Outbox;
using Errify.SharedKernel.Results;
using FluentAssertions;

namespace Errify.Tests.Unit.Learning;

[Trait("Category", "Unit")]
public sealed class CardPracticeSessionTests
{
    [Fact]
    public async Task StartSession_CardPracticeMode_FetchesQuestionsByErrorPatternCode()
    {
        Guid userId = Guid.NewGuid();
        Guid cardId = Guid.NewGuid();
        Guid questionId = Guid.NewGuid();
        var gateway = new StubQuestionBankGateway(questionId, "PERFECT_VS_PAST_SIMPLE");
        var repo = new InMemoryLearningSessionRepository();
        var uow = new FakeLearningUnitOfWork();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));

        var handler = new StartSessionCommandHandler(gateway, repo, uow, clock);
        Result<LearningSessionDto> result = await handler.HandleAsync(new StartSessionCommand(
            userId,
            QuestionCount: 3,
            ErrorPatternCode: "PERFECT_VS_PAST_SIMPLE",
            Mode: LearningSessionMode.CardPractice,
            SourceCardId: cardId));

        result.IsSuccess.Should().BeTrue();
        gateway.LastRequestedPattern.Should().Be("PERFECT_VS_PAST_SIMPLE");
        result.Value.Mode.Should().Be(LearningSessionMode.CardPractice);
        result.Value.SourceCardId.Should().Be(cardId);
    }

    [Fact]
    public async Task SubmitAnswer_CardPracticeMode_DoesNotAwardOrIncrementCards()
    {
        Guid userId = Guid.NewGuid();
        Guid cardId = Guid.NewGuid();
        Guid questionId = Guid.NewGuid();
        Guid optionId = Guid.NewGuid();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));

        LearningSession session = LearningSession.Start(
            Guid.NewGuid(),
            userId,
            [questionId],
            clock.GetUtcNow(),
            LearningSessionMode.CardPractice,
            cardId,
            "PERFECT_VS_PAST_SIMPLE");

        var repo = new InMemoryLearningSessionRepository(session);
        var uow = new FakeLearningUnitOfWork();
        var gateway = new StubQuestionBankGateway(questionId, "PERFECT_VS_PAST_SIMPLE", isCorrect: true);
        var cardAwardGateway = new SpyCardAwardGateway();

        var handler = new SubmitAnswerCommandHandler(repo, uow, gateway, clock, cardAwardGateway);
        Result<SubmitAnswerResultDto> result = await handler.HandleAsync(new SubmitAnswerCommand(
            session.Id,
            userId,
            questionId,
            optionId));

        result.IsSuccess.Should().BeTrue();
        result.Value.IsCorrect.Should().BeTrue();
        result.Value.AwardedCards.Should().BeEmpty();
        cardAwardGateway.CallCount.Should().Be(0);
    }

    [Fact]
    public async Task SubmitAnswer_StandardModeCorrect_AwardsCardsAndReturnsThem()
    {
        Guid userId = Guid.NewGuid();
        Guid questionId = Guid.NewGuid();
        Guid optionId = Guid.NewGuid();
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));

        LearningSession session = LearningSession.Start(
            Guid.NewGuid(),
            userId,
            [questionId],
            clock.GetUtcNow(),
            LearningSessionMode.Standard);

        var repo = new InMemoryLearningSessionRepository(session);
        var uow = new FakeLearningUnitOfWork();
        var gateway = new StubQuestionBankGateway(questionId, "COLLOCATION_ERROR", isCorrect: true);
        var cardAwardGateway = new SpyCardAwardGateway();

        var handler = new SubmitAnswerCommandHandler(repo, uow, gateway, clock, cardAwardGateway);
        Result<SubmitAnswerResultDto> result = await handler.HandleAsync(new SubmitAnswerCommand(
            session.Id,
            userId,
            questionId,
            optionId));

        result.IsSuccess.Should().BeTrue();
        cardAwardGateway.CallCount.Should().Be(1);
        result.Value.AwardedCards.Should().ContainSingle(c => c.IsFirstTime && c.NewQuantity == 1);
    }

    private sealed class SpyCardAwardGateway : ICardAwardGateway
    {
        public int CallCount { get; private set; }

        public Task<IReadOnlyList<AwardedCardContract>> AwardForCorrectAnswerAsync(
            Guid userId,
            IReadOnlyList<string> errorPatternCodes,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            IReadOnlyList<AwardedCardContract> list =
            [
                new AwardedCardContract(
                    Guid.NewGuid(),
                    "KNOW_VOCAB_COLLOCATION",
                    "Cụm Từ Cố Định",
                    "Mô tả",
                    1,
                    2,
                    "book",
                    IsFirstTime: true,
                    NewQuantity: 1,
                    RecipientNumber: 1)
            ];
            return Task.FromResult(list);
        }
    }

    private sealed class StubQuestionBankGateway : IQuestionBankGateway
    {
        private readonly Guid _questionId;
        private readonly string _pattern;
        private readonly bool _isCorrect;

        public StubQuestionBankGateway(Guid questionId, string pattern, bool isCorrect = true)
        {
            _questionId = questionId;
            _pattern = pattern;
            _isCorrect = isCorrect;
        }

        public string? LastRequestedPattern { get; private set; }

        public Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsAsync(
            int count,
            string? contentLevel = null,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<QuestionPromptContract>>([BuildPrompt()]);

        public Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsByPatternAsync(
            string errorPatternCode,
            int count,
            IReadOnlyCollection<Guid>? excludeQuestionIds = null,
            CancellationToken cancellationToken = default)
        {
            LastRequestedPattern = errorPatternCode;
            return Task.FromResult<IReadOnlyList<QuestionPromptContract>>([BuildPrompt()]);
        }

        public Task<IReadOnlyDictionary<Guid, QuestionPromptContract>> GetPromptsByIdsAsync(
            IReadOnlyCollection<Guid> questionIds,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyDictionary<Guid, QuestionPromptContract>>(
                new Dictionary<Guid, QuestionPromptContract> { [_questionId] = BuildPrompt() });

        public Task<QuestionEvaluationContract?> EvaluateAnswerAsync(
            Guid questionId,
            Guid submittedAnswerOptionId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<QuestionEvaluationContract?>(new QuestionEvaluationContract(
                questionId,
                submittedAnswerOptionId,
                _isCorrect,
                "Phải dùng 'make a decision' thay vì 'do a decision'.",
                [_pattern]));

        public Task<QuestionTutorContextContract?> GetTutorContextAsync(
            Guid questionId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<QuestionTutorContextContract?>(null);

        public Task<IReadOnlyList<ReflexQuestionPromptContract>> GetReflexClusteredQuestionsAsync(
            IReadOnlyList<string>? preferredErrorPatternCodes,
            int clusterCount,
            int questionsPerCluster,
            string? contentLevel = null,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ReflexQuestionPromptContract>>([]);

        public Task<ReflexQuestionEvaluationContract?> EvaluateReflexAttemptAsync(
            Guid questionId,
            string? submittedText,
            Guid? submittedAnswerOptionId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<ReflexQuestionEvaluationContract?>(null);

        private QuestionPromptContract BuildPrompt() => new(
            _questionId,
            "Sample question",
            "B1",
            [new QuestionOptionContract(Guid.NewGuid(), "A", 1), new QuestionOptionContract(Guid.NewGuid(), "B", 2)]);
    }

    private sealed class InMemoryLearningSessionRepository : ILearningSessionRepository
    {
        private readonly Dictionary<Guid, LearningSession> _sessions = [];

        public InMemoryLearningSessionRepository(LearningSession? initial = null)
        {
            if (initial is not null)
            {
                _sessions[initial.Id] = initial;
            }
        }

        public Task<LearningSession?> GetByIdAsync(Guid sessionId, CancellationToken cancellationToken = default)
            => Task.FromResult(_sessions.GetValueOrDefault(sessionId));

        public Task<LearningSession?> GetByIdReadOnlyAsync(Guid sessionId, CancellationToken cancellationToken = default)
            => Task.FromResult(_sessions.GetValueOrDefault(sessionId));

        public Task AddAsync(LearningSession session, CancellationToken cancellationToken = default)
        {
            _sessions[session.Id] = session;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeLearningUnitOfWork : ILearningUnitOfWork
    {
        public void EnqueueIntegrationEvent(IIntegrationEvent integrationEvent)
        {
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
