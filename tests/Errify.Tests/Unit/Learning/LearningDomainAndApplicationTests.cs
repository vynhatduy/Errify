using System.Text.Json;
using Errify.Learning.Application;
using Errify.Learning.Application.Abstractions;
using Errify.Learning.Application.Commands.StartSession;
using Errify.Learning.Application.Commands.SubmitAnswer;
using Errify.Learning.Application.Models;
using Errify.Learning.Application.Queries.GetLearningSession;
using Errify.Learning.Contracts;
using Errify.Learning.Domain.Entities;
using Errify.Learning.Domain.Enums;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.Learning;

[Trait("Category", "Unit")]
public sealed class LearningDomainAndApplicationTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 11, 26, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Invariant", "INV-01")]
    public async Task GetSession_ResponseJson_MustNeverExposeIsCorrectOrAnswerFields()
    {
        Guid userId = Guid.NewGuid();
        Guid q1 = Guid.NewGuid();
        Guid q2 = Guid.NewGuid();

        var session = LearningSession.Start(Guid.NewGuid(), userId, [q1, q2], FixedUtcNow);
        session.SubmitAnswer(q1, Guid.NewGuid(), isCorrect: true, FixedUtcNow.AddSeconds(10));

        ILearningSessionRepository repository = Substitute.For<ILearningSessionRepository>();
        repository.GetByIdReadOnlyAsync(session.Id, Arg.Any<CancellationToken>()).Returns(session);

        IQuestionBankGateway gateway = Substitute.For<IQuestionBankGateway>();
        gateway.GetPromptsByIdsAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, QuestionPromptContract>
            {
                [q1] = new(q1, "She ___ home.", "A1", [new(Guid.NewGuid(), "goes", 0), new(Guid.NewGuid(), "go", 1)]),
                [q2] = new(q2, "He bought ___ apple.", "A1", [new(Guid.NewGuid(), "an", 0), new(Guid.NewGuid(), "a", 1)])
            });

        var handler = new GetLearningSessionQueryHandler(repository, gateway);
        Result<LearningSessionDto> result = await handler.HandleAsync(
            new GetLearningSessionQuery(session.Id, userId),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();

        // Reflection check on DTO types: zero answer-leaking property names
        string[] forbiddenPropertyNames = ["iscorrect", "correctanswer", "correctoption", "explanation", "explanationvi", "errorpattern", "errorpatterncodes"];
        typeof(LearningSessionDto).GetProperties().Select(p => p.Name.ToLowerInvariant())
            .Should().NotContain(forbiddenPropertyNames);
        typeof(SessionQuestionDto).GetProperties().Select(p => p.Name.ToLowerInvariant())
            .Should().NotContain(forbiddenPropertyNames);
        typeof(LearnerAnswerOptionDto).GetProperties().Select(p => p.Name.ToLowerInvariant())
            .Should().NotContain(forbiddenPropertyNames);

        // Serialized JSON payload check
        string json = JsonSerializer.Serialize(result.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web)).ToLowerInvariant();
        foreach (string forbidden in forbiddenPropertyNames)
        {
            json.Should().NotContain(forbidden);
        }
    }

    [Fact]
    public void LearningSession_Start_ShouldCreateActiveSessionWithPendingQuestions()
    {
        Guid sessionId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        Guid q1 = Guid.NewGuid();
        Guid q2 = Guid.NewGuid();

        LearningSession session = LearningSession.Start(sessionId, userId, [q1, q2], FixedUtcNow);

        session.Id.Should().Be(sessionId);
        session.UserId.Should().Be(userId);
        session.Status.Should().Be(LearningSessionStatus.Active);
        session.Score.Should().Be(0);
        session.StartedAtUtc.Should().Be(FixedUtcNow);
        session.CompletedAtUtc.Should().BeNull();
        session.Questions.Should().HaveCount(2);
        session.Questions.Should().OnlyContain(q => q.Status == SessionQuestionStatus.Pending && q.SubmittedAnswerOptionId == null);
    }

    [Fact]
    public void LearningSession_Start_ShouldRejectEmptyOrDuplicateQuestions()
    {
        Guid userId = Guid.NewGuid();
        Guid duplicateId = Guid.NewGuid();

        Action emptyAct = () => LearningSession.Start(Guid.NewGuid(), userId, Array.Empty<Guid>(), FixedUtcNow);
        emptyAct.Should().Throw<DomainException>().Where(e => e.Error.Code == "Learning.EmptyQuestionList");

        Action dupAct = () => LearningSession.Start(Guid.NewGuid(), userId, [duplicateId, duplicateId], FixedUtcNow);
        dupAct.Should().Throw<DomainException>().Where(e => e.Error.Code == "Learning.DuplicateQuestionInSession");
    }

    [Fact]
    public void LearningSession_SubmitAnswer_ShouldUpdateScoreAndCompleteWhenAllAnswered()
    {
        Guid q1 = Guid.NewGuid();
        Guid q2 = Guid.NewGuid();
        Guid opt1 = Guid.NewGuid();
        Guid opt2 = Guid.NewGuid();
        LearningSession session = LearningSession.Start(Guid.NewGuid(), Guid.NewGuid(), [q1, q2], FixedUtcNow);

        SessionQuestion sq1 = session.SubmitAnswer(q1, opt1, isCorrect: false, FixedUtcNow.AddSeconds(5));
        sq1.Status.Should().Be(SessionQuestionStatus.Incorrect);
        sq1.SubmittedAnswerOptionId.Should().Be(opt1);
        session.Score.Should().Be(0);
        session.Status.Should().Be(LearningSessionStatus.Active);
        session.CompletedAtUtc.Should().BeNull();

        // Duplicate submission for same question must fail
        Action dupSubmit = () => session.SubmitAnswer(q1, opt1, isCorrect: true, FixedUtcNow.AddSeconds(6));
        dupSubmit.Should().Throw<DomainException>().Where(e => e.Error.Code == "Learning.QuestionAlreadyAnswered");

        // Second answer completes session
        SessionQuestion sq2 = session.SubmitAnswer(q2, opt2, isCorrect: true, FixedUtcNow.AddSeconds(12));
        sq2.Status.Should().Be(SessionQuestionStatus.Correct);
        session.Score.Should().Be(1);
        session.Status.Should().Be(LearningSessionStatus.Completed);
        session.CompletedAtUtc.Should().Be(FixedUtcNow.AddSeconds(12));
    }

    [Fact]
    public async Task StartSessionCommandHandler_ShouldFetchQuestionsViaGateway_AndPersistSession()
    {
        Guid userId = Guid.NewGuid();
        Guid q1 = Guid.NewGuid();
        IQuestionBankGateway gateway = Substitute.For<IQuestionBankGateway>();
        ILearningSessionRepository repository = Substitute.For<ILearningSessionRepository>();
        ILearningUnitOfWork unitOfWork = Substitute.For<ILearningUnitOfWork>();

        gateway.GetRandomQuestionsAsync(1, "A1", Arg.Any<CancellationToken>())
            .Returns([new QuestionPromptContract(q1, "She ___ home.", "A1", [new(Guid.NewGuid(), "goes", 0), new(Guid.NewGuid(), "go", 1)])]);

        var handler = new StartSessionCommandHandler(gateway, repository, unitOfWork, new FixedTimeProvider(FixedUtcNow));

        Result<LearningSessionDto> result = await handler.HandleAsync(
            new StartSessionCommand(userId, QuestionCount: 1, ContentLevel: "A1"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.UserId.Should().Be(userId);
        result.Value.Status.Should().Be(LearningSessionStatus.Active);
        result.Value.Questions.Should().ContainSingle(q => q.QuestionId == q1);

        await repository.Received(1).AddAsync(
            Arg.Is<LearningSession>(s => s.UserId == userId && s.StartedAtUtc == FixedUtcNow),
            Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitAnswerCommandHandler_WhenIncorrect_ShouldEnqueueQuestionFailedIntegrationEvent()
    {
        Guid userId = Guid.NewGuid();
        Guid q1 = Guid.NewGuid();
        Guid wrongOpt = Guid.NewGuid();
        LearningSession session = LearningSession.Start(Guid.NewGuid(), userId, [q1], FixedUtcNow);

        ILearningSessionRepository repository = Substitute.For<ILearningSessionRepository>();
        ILearningUnitOfWork unitOfWork = Substitute.For<ILearningUnitOfWork>();
        IQuestionBankGateway gateway = Substitute.For<IQuestionBankGateway>();

        repository.GetByIdAsync(session.Id, Arg.Any<CancellationToken>()).Returns(session);
        gateway.EvaluateAnswerAsync(q1, wrongOpt, Arg.Any<CancellationToken>())
            .Returns(new QuestionEvaluationContract(
                q1,
                wrongOpt,
                IsCorrect: false,
                "Ngôi thứ ba số ít 'She' dùng 'goes'.",
                ["THIRD_PERSON_S_MISSING"]));

        var handler = new SubmitAnswerCommandHandler(repository, unitOfWork, gateway, new FixedTimeProvider(FixedUtcNow.AddSeconds(20)));

        Result<SubmitAnswerResultDto> result = await handler.HandleAsync(
            new SubmitAnswerCommand(session.Id, userId, q1, wrongOpt),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsCorrect.Should().BeFalse();
        result.Value.ExplanationVi.Should().Contain("goes");
        result.Value.CurrentScore.Should().Be(0);
        result.Value.SessionStatus.Should().Be(LearningSessionStatus.Completed);

        unitOfWork.Received(1).EnqueueIntegrationEvent(Arg.Is<QuestionFailedIntegrationEvent>(evt =>
            evt.SessionId == session.Id &&
            evt.UserId == userId &&
            evt.QuestionId == q1 &&
            evt.SubmittedAnswerOptionId == wrongOpt &&
            evt.ErrorPatternCodes.Contains("THIRD_PERSON_S_MISSING") &&
            evt.OccurredOnUtc == FixedUtcNow.AddSeconds(20)));
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitAnswerCommandHandler_WhenCorrect_ShouldIncrementScore_AndNotEnqueueFailedEvent()
    {
        Guid userId = Guid.NewGuid();
        Guid q1 = Guid.NewGuid();
        Guid rightOpt = Guid.NewGuid();
        LearningSession session = LearningSession.Start(Guid.NewGuid(), userId, [q1], FixedUtcNow);

        ILearningSessionRepository repository = Substitute.For<ILearningSessionRepository>();
        ILearningUnitOfWork unitOfWork = Substitute.For<ILearningUnitOfWork>();
        IQuestionBankGateway gateway = Substitute.For<IQuestionBankGateway>();

        repository.GetByIdAsync(session.Id, Arg.Any<CancellationToken>()).Returns(session);
        gateway.EvaluateAnswerAsync(q1, rightOpt, Arg.Any<CancellationToken>())
            .Returns(new QuestionEvaluationContract(
                q1,
                rightOpt,
                IsCorrect: true,
                "Đáp án chính xác.",
                ["THIRD_PERSON_S_MISSING"]));

        var handler = new SubmitAnswerCommandHandler(repository, unitOfWork, gateway, new FixedTimeProvider(FixedUtcNow.AddSeconds(20)));

        Result<SubmitAnswerResultDto> result = await handler.HandleAsync(
            new SubmitAnswerCommand(session.Id, userId, q1, rightOpt),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsCorrect.Should().BeTrue();
        result.Value.CurrentScore.Should().Be(1);

        unitOfWork.DidNotReceive().EnqueueIntegrationEvent(Arg.Any<QuestionFailedIntegrationEvent>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetLearningSessionQueryHandler_WhenDifferentUserRequests_ShouldReturnForbidden()
    {
        Guid ownerId = Guid.NewGuid();
        Guid otherUserId = Guid.NewGuid();
        LearningSession session = LearningSession.Start(Guid.NewGuid(), ownerId, [Guid.NewGuid()], FixedUtcNow);

        ILearningSessionRepository repository = Substitute.For<ILearningSessionRepository>();
        IQuestionBankGateway gateway = Substitute.For<IQuestionBankGateway>();
        repository.GetByIdReadOnlyAsync(session.Id, Arg.Any<CancellationToken>()).Returns(session);

        var handler = new GetLearningSessionQueryHandler(repository, gateway);

        Result<LearningSessionDto> result = await handler.HandleAsync(
            new GetLearningSessionQuery(session.Id, otherUserId),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(LearningErrors.ForbiddenSessionAccess);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
