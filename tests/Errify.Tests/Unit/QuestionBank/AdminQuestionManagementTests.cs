using Errify.QuestionBank.Application;
using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Commands.DeleteQuestion;
using Errify.QuestionBank.Application.Commands.UpdateQuestion;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Application.Queries.SearchAdminQuestions;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.QuestionBank;

[Trait("Category", "Unit")]
public sealed class AdminQuestionManagementTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task UpdateQuestionCommandHandler_WhenQuestionExists_ShouldUpdateContentAndSave()
    {
        IQuestionRepository repository = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork unitOfWork = Substitute.For<IQuestionBankUnitOfWork>();
        var timeProvider = new FixedTimeProvider(FixedNow.AddHours(2));

        Question existing = CreateSampleQuestion();
        repository.GetByIdAsync(existing.Id, Arg.Any<CancellationToken>()).Returns(existing);

        var handler = new UpdateQuestionCommandHandler(repository, unitOfWork, timeProvider);
        var command = new UpdateQuestionCommand(
            existing.Id,
            "He ___ to work by bus every day.",
            ContentLevel.B1,
            "Chủ ngữ ngôi thứ ba số ít 'He' chia động từ thêm -es.",
            [
                new AnswerOptionInput("goes", true),
                new AnswerOptionInput("go", false),
                new AnswerOptionInput("going", false)
            ],
            ["THIRD_PERSON_S_MISSING"]);

        Result<AdminQuestionDto> result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Content.Should().Be("He ___ to work by bus every day.");
        result.Value.ContentLevel.Should().Be(ContentLevel.B1);
        result.Value.UpdatedAtUtc.Should().Be(FixedNow.AddHours(2));
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateQuestionCommandHandler_WhenMissing_ShouldReturnNotFound()
    {
        IQuestionRepository repository = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork unitOfWork = Substitute.For<IQuestionBankUnitOfWork>();
        var timeProvider = new FixedTimeProvider(FixedNow);

        repository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Question?)null);

        var handler = new UpdateQuestionCommandHandler(repository, unitOfWork, timeProvider);
        var command = new UpdateQuestionCommand(
            Guid.NewGuid(),
            "She ___ coffee.",
            ContentLevel.A1,
            "Giải thích",
            [new AnswerOptionInput("likes", true), new AnswerOptionInput("like", false)],
            ["THIRD_PERSON_S_MISSING"]);

        Result<AdminQuestionDto> result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(QuestionBankErrors.NotFound);
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteQuestionCommandHandler_WhenQuestionExists_ShouldRemoveAndSave()
    {
        IQuestionRepository repository = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork unitOfWork = Substitute.For<IQuestionBankUnitOfWork>();

        Question existing = CreateSampleQuestion();
        repository.GetByIdAsync(existing.Id, Arg.Any<CancellationToken>()).Returns(existing);

        var handler = new DeleteQuestionCommandHandler(repository, unitOfWork);
        Result result = await handler.HandleAsync(new DeleteQuestionCommand(existing.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        repository.Received(1).Remove(existing);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SearchAdminQuestionsQueryHandler_ShouldForwardFilterAndSortCriteria()
    {
        IQuestionRepository repository = Substitute.For<IQuestionRepository>();
        Question sample = CreateSampleQuestion();

        repository.SearchPagedAsync(
                "office",
                ContentLevel.A2,
                QuestionSource.Manual,
                "THIRD_PERSON_S_MISSING",
                "level",
                "asc",
                0,
                20,
                null,
                Arg.Any<CancellationToken>())
            .Returns(([sample], 10, 1));

        var handler = new SearchAdminQuestionsQueryHandler(repository);
        Result<AdminQuestionsPageDto> result = await handler.HandleAsync(
            new SearchAdminQuestionsQuery("office", ContentLevel.A2, QuestionSource.Manual, "THIRD_PERSON_S_MISSING", "level", "asc", -5, 20),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(10);
        result.Value.FilteredCount.Should().Be(1);
        result.Value.Items.Should().ContainSingle(q => q.Id == sample.Id);
    }

    private static Question CreateSampleQuestion()
    {
        return Question.Create(
            Guid.NewGuid(),
            "She ___ to the office every morning.",
            ContentLevel.A2,
            "Chia động từ ngôi thứ ba số ít.",
            QuestionSource.Manual,
            [
                AnswerOption.Create(Guid.NewGuid(), "walks", true, 0),
                AnswerOption.Create(Guid.NewGuid(), "walk", false, 1)
            ],
            [ErrorPatternCode.Create("THIRD_PERSON_S_MISSING")],
            FixedNow,
            "ext-001");
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
