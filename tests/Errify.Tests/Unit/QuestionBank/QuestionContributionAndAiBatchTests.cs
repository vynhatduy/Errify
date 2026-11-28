using Errify.QuestionBank.Application;
using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Commands.ApproveQuestion;
using Errify.QuestionBank.Application.Commands.ContributeQuestion;
using Errify.QuestionBank.Application.Commands.ContributeQuestionsJson;
using Errify.QuestionBank.Application.Commands.GenerateQuestions;
using Errify.QuestionBank.Application.Commands.RejectQuestion;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.QuestionBank.Infrastructure.AI;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.QuestionBank;

[Trait("Category", "Unit")]
public sealed class QuestionContributionAndAiBatchTests
{
    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ContributeQuestion_ShouldCreatePendingQuestionWithContributorInfo()
    {
        IQuestionRepository repo = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork uow = Substitute.For<IQuestionBankUnitOfWork>();
        var handler = new ContributeQuestionCommandHandler(repo, uow, new FixedTimeProvider(FixedNow));

        Guid contributorId = Guid.NewGuid();
        var cmd = new ContributeQuestionCommand(
            contributorId,
            "Nguyễn Minh Anh",
            "She ___ English every evening.",
            ContentLevel.A2,
            "Ngôi thứ ba số ít thêm -es.",
            [new("studies", true), new("study", false)],
            ["THIRD_PERSON_S_MISSING"]);

        Result<AdminQuestionDto> result = await handler.HandleAsync(cmd);

        result.IsSuccess.Should().BeTrue();
        result.Value.Source.Should().Be(QuestionSource.UserContributed);
        result.Value.ApprovalStatus.Should().Be(QuestionApprovalStatus.PendingApproval);
        result.Value.ContributedByUserId.Should().Be(contributorId);
        result.Value.ContributedByName.Should().Be("Nguyễn Minh Anh");
        await repo.Received(1).AddAsync(Arg.Any<Question>(), Arg.Any<CancellationToken>());
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ContributeQuestionsJson_ShouldImportPendingBatchForUser()
    {
        IQuestionRepository repo = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork uow = Substitute.For<IQuestionBankUnitOfWork>();
        var handler = new ContributeQuestionsJsonCommandHandler(repo, uow, new FixedTimeProvider(FixedNow));

        string json = """
            {
              "questions": [
                {
                  "content": "He ___ to work daily.",
                  "contentLevel": "A1",
                  "explanationVi": "Chia ngôi thứ 3 số ít.",
                  "answerOptions": [
                    { "text": "walks", "isCorrect": true },
                    { "text": "walk", "isCorrect": false }
                  ],
                  "errorPatternCodes": ["THIRD_PERSON_S_MISSING"]
                }
              ]
            }
            """;

        Guid userId = Guid.NewGuid();
        Result<ImportQuestionsResultDto> result = await handler.HandleAsync(
            new ContributeQuestionsJsonCommand(userId, "Trần Huy", json));

        result.IsSuccess.Should().BeTrue();
        result.Value.CreatedCount.Should().Be(1);
        result.Value.Questions[0].ApprovalStatus.Should().Be(QuestionApprovalStatus.PendingApproval);
        result.Value.Questions[0].ContributedByName.Should().Be("Trần Huy");
    }

    [Fact]
    public async Task ApproveAndRejectQuestion_ShouldTransitionApprovalStatus()
    {
        Question question = Question.CreateContribution(
            Guid.NewGuid(),
            "We ___ here since 2020.",
            ContentLevel.B1,
            "Dùng hiện tại hoàn thành với since.",
            [AnswerOption.Create(Guid.NewGuid(), "have lived", true, 0), AnswerOption.Create(Guid.NewGuid(), "lived", false, 1)],
            [ErrorPatternCode.Create("FOR_SINCE_CONFUSION")],
            Guid.NewGuid(),
            "Lê Lan",
            FixedNow);

        IQuestionRepository repo = Substitute.For<IQuestionRepository>();
        repo.GetByIdAsync(question.Id, Arg.Any<CancellationToken>()).Returns(question);
        IQuestionBankUnitOfWork uow = Substitute.For<IQuestionBankUnitOfWork>();

        Guid adminId = Guid.NewGuid();
        var approveHandler = new ApproveQuestionCommandHandler(repo, uow, new FixedTimeProvider(FixedNow.AddMinutes(5)));
        Result<AdminQuestionDto> approved = await approveHandler.HandleAsync(new ApproveQuestionCommand(question.Id, adminId));

        approved.IsSuccess.Should().BeTrue();
        approved.Value.ApprovalStatus.Should().Be(QuestionApprovalStatus.Approved);
        approved.Value.ReviewedByUserId.Should().Be(adminId);

        var rejectHandler = new RejectQuestionCommandHandler(repo, uow, new FixedTimeProvider(FixedNow.AddMinutes(10)));
        Result<AdminQuestionDto> rejected = await rejectHandler.HandleAsync(new RejectQuestionCommand(question.Id, adminId, "Trùng lặp"));

        rejected.IsSuccess.Should().BeTrue();
        rejected.Value.ApprovalStatus.Should().Be(QuestionApprovalStatus.Rejected);
        rejected.Value.RejectionReason.Should().Be("Trùng lặp");
    }

    [Fact]
    public async Task GenerateQuestions_ShouldSupportUpTo100AndDistributeAcrossMultiplePatterns()
    {
        var fakeAi = new FakeAiQuestionGenerator();
        IQuestionRepository repo = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork uow = Substitute.For<IQuestionBankUnitOfWork>();
        var handler = new GenerateQuestionsCommandHandler(fakeAi, repo, uow, new FixedTimeProvider(FixedNow));

        var cmd = new GenerateQuestionsCommand(
            "THIRD_PERSON_S_MISSING",
            ContentLevel.B1,
            Count: 100,
            Topic: "Technology & IT",
            Persist: true,
            ErrorPatternCodes: ["THIRD_PERSON_S_MISSING", "ARTICLE_MISSING", "PERFECT_VS_PAST_SIMPLE"]);

        Result<GenerateQuestionsResultDto> result = await handler.HandleAsync(cmd);

        result.IsSuccess.Should().BeTrue();
        result.Value.Questions.Should().HaveCount(100);
        result.Value.Questions.SelectMany(static q => q.ErrorPatternCodes).Distinct()
            .Should().Contain(["THIRD_PERSON_S_MISSING", "ARTICLE_MISSING", "PERFECT_VS_PAST_SIMPLE"]);

        Result<GenerateQuestionsResultDto> overLimit = await handler.HandleAsync(cmd with { Count = 101 });
        overLimit.IsFailure.Should().BeTrue();
        overLimit.Error.Should().Be(QuestionBankErrors.InvalidGenerateCount);
    }
}
