using Errify.QuestionBank.Application;
using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Commands.CreateQuestion;
using Errify.QuestionBank.Application.Commands.GenerateQuestions;
using Errify.QuestionBank.Application.Commands.ImportQuestions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.QuestionBank.Infrastructure.AI;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.QuestionBank;

[Trait("Category", "Unit")]
public sealed class QuestionBankDomainAndApplicationTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Question_Create_ShouldSucceed_WithValidInputs()
    {
        var questionId = Guid.NewGuid();
        var options = new[]
        {
            AnswerOption.Create(Guid.NewGuid(), "goes", isCorrect: true, displayOrder: 0),
            AnswerOption.Create(Guid.NewGuid(), "go", isCorrect: false, displayOrder: 1),
            AnswerOption.Create(Guid.NewGuid(), "going", isCorrect: false, displayOrder: 2)
        };
        var patterns = new[]
        {
            ErrorPatternCode.Create("THIRD_PERSON_S_MISSING")
        };

        Question question = Question.Create(
            questionId,
            "She ___ to school every morning.",
            ContentLevel.A1,
            "Chủ ngữ ngôi thứ ba số ít 'She' ở thì hiện tại đơn cần chia động từ thêm '-es': goes.",
            QuestionSource.Manual,
            options,
            patterns,
            FixedUtcNow,
            externalKey: "manual-001");

        question.Id.Should().Be(questionId);
        question.Content.Should().Be("She ___ to school every morning.");
        question.ContentLevel.Should().Be(ContentLevel.A1);
        question.ExplanationVi.Should().Contain("goes");
        question.Source.Should().Be(QuestionSource.Manual);
        question.ExternalKey.Should().Be("manual-001");
        question.CreatedAtUtc.Should().Be(FixedUtcNow);
        question.UpdatedAtUtc.Should().Be(FixedUtcNow);
        question.AnswerOptions.Should().HaveCount(3);
        question.AnswerOptions.Count(o => o.IsCorrect).Should().Be(1);
        question.ErrorPatternCodes.Select(p => p.Value).Should().ContainSingle("THIRD_PERSON_S_MISSING");
    }

    [Fact]
    public void Question_Create_ShouldRejectInvalidContentLevel()
    {
        var options = CreateValidDomainOptions();
        var patterns = new[] { ErrorPatternCode.Create("ARTICLE_MISSING") };

        Action act = () => Question.Create(
            Guid.NewGuid(),
            "He bought ___ umbrella.",
            (ContentLevel)99,
            "Cần mạo từ 'an' trước danh từ số ít đếm được bắt đầu bằng âm nguyên âm.",
            QuestionSource.Manual,
            options,
            patterns,
            FixedUtcNow);

        act.Should().Throw<DomainException>()
            .Where(e => e.Error.Code == "QuestionBank.InvalidContentLevel");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Question_Create_ShouldRejectEmptyContent(string invalidContent)
    {
        var options = CreateValidDomainOptions();
        var patterns = new[] { ErrorPatternCode.Create("ARTICLE_MISSING") };

        Action act = () => Question.Create(
            Guid.NewGuid(),
            invalidContent,
            ContentLevel.A2,
            "Giải thích tiếng Việt hợp lệ.",
            QuestionSource.Manual,
            options,
            patterns,
            FixedUtcNow);

        act.Should().Throw<DomainException>()
            .Where(e => e.Error.Code == "QuestionBank.EmptyContent");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Question_Create_ShouldRejectEmptyExplanationVi(string invalidExplanation)
    {
        var options = CreateValidDomainOptions();
        var patterns = new[] { ErrorPatternCode.Create("ARTICLE_MISSING") };

        Action act = () => Question.Create(
            Guid.NewGuid(),
            "He bought ___ umbrella.",
            ContentLevel.A2,
            invalidExplanation,
            QuestionSource.Manual,
            options,
            patterns,
            FixedUtcNow);

        act.Should().Throw<DomainException>()
            .Where(e => e.Error.Code == "QuestionBank.EmptyExplanation");
    }

    [Fact]
    public void Question_Create_ShouldRejectFewerThanTwoOptions()
    {
        var options = new[]
        {
            AnswerOption.Create(Guid.NewGuid(), "an", isCorrect: true, displayOrder: 0)
        };
        var patterns = new[] { ErrorPatternCode.Create("ARTICLE_MISSING") };

        Action act = () => Question.Create(
            Guid.NewGuid(),
            "He bought ___ umbrella.",
            ContentLevel.A1,
            "Cần mạo từ 'an'.",
            QuestionSource.Manual,
            options,
            patterns,
            FixedUtcNow);

        act.Should().Throw<DomainException>()
            .Where(e => e.Error.Code == "QuestionBank.InsufficientOptions");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Question_Create_ShouldRejectZeroOrMultipleCorrectOptions(int correctCount)
    {
        var options = new[]
        {
            AnswerOption.Create(Guid.NewGuid(), "an", isCorrect: correctCount >= 1, displayOrder: 0),
            AnswerOption.Create(Guid.NewGuid(), "a", isCorrect: correctCount >= 2, displayOrder: 1)
        };
        var patterns = new[] { ErrorPatternCode.Create("ARTICLE_A_AN_CONFUSION") };

        Action act = () => Question.Create(
            Guid.NewGuid(),
            "He bought ___ umbrella.",
            ContentLevel.A1,
            "Cần mạo từ 'an'.",
            QuestionSource.Manual,
            options,
            patterns,
            FixedUtcNow);

        act.Should().Throw<DomainException>()
            .Where(e => e.Error.Code == "QuestionBank.InvalidCorrectOptionCount");
    }

    [Fact]
    public void Question_Create_ShouldRejectDuplicateOptionTexts()
    {
        var options = new[]
        {
            AnswerOption.Create(Guid.NewGuid(), "goes", isCorrect: true, displayOrder: 0),
            AnswerOption.Create(Guid.NewGuid(), "GOES", isCorrect: false, displayOrder: 1)
        };
        var patterns = new[] { ErrorPatternCode.Create("THIRD_PERSON_S_MISSING") };

        Action act = () => Question.Create(
            Guid.NewGuid(),
            "She ___ home.",
            ContentLevel.A1,
            "Ngôi thứ ba số ít dùng 'goes'.",
            QuestionSource.Manual,
            options,
            patterns,
            FixedUtcNow);

        act.Should().Throw<DomainException>()
            .Where(e => e.Error.Code == "QuestionBank.DuplicateAnswerOption");
    }

    [Fact]
    public void Question_Create_ShouldRejectEmptyErrorPatternCodes()
    {
        var options = CreateValidDomainOptions();

        Action act = () => Question.Create(
            Guid.NewGuid(),
            "He bought ___ umbrella.",
            ContentLevel.A1,
            "Cần mạo từ 'an'.",
            QuestionSource.Manual,
            options,
            Array.Empty<ErrorPatternCode>(),
            FixedUtcNow);

        act.Should().Throw<DomainException>()
            .Where(e => e.Error.Code == "QuestionBank.MissingErrorPattern");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("lower_case")]
    [InlineData("123_INVALID")]
    [InlineData("UNCLASSIFIED")]
    public void ErrorPatternCode_Create_ShouldRejectInvalidFormat_AndUnclassified(string code)
    {
        Action act = () => ErrorPatternCode.Create(code);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public async Task CreateQuestionCommandHandler_ShouldPersistManualQuestion_AndReturnAdminDto()
    {
        IQuestionRepository repository = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork unitOfWork = Substitute.For<IQuestionBankUnitOfWork>();
        var timeProvider = new FixedTimeProvider(FixedUtcNow);

        var handler = new CreateQuestionCommandHandler(repository, unitOfWork, timeProvider);
        var command = new CreateQuestionCommand(
            "I am looking forward to ___ you.",
            ContentLevel.B1,
            "Sau cụm giới từ 'look forward to' cần dùng danh động từ V-ing (meeting).",
            [
                new AnswerOptionInput("meeting", true),
                new AnswerOptionInput("meet", false),
                new AnswerOptionInput("to meet", false)
            ],
            ["PREPOSITION_FOLLOWED_BY_BARE_VERB"],
            "manual-b1-01");

        Result<AdminQuestionDto> result = await handler.HandleAsync(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Content.Should().Be("I am looking forward to ___ you.");
        result.Value.ContentLevel.Should().Be(ContentLevel.B1);
        result.Value.Source.Should().Be(QuestionSource.Manual);
        result.Value.ExternalKey.Should().Be("manual-b1-01");
        result.Value.AnswerOptions.Should().HaveCount(3);
        result.Value.AnswerOptions.Single(o => o.IsCorrect).Text.Should().Be("meeting");
        result.Value.ErrorPatternCodes.Should().ContainSingle("PREPOSITION_FOLLOWED_BY_BARE_VERB");

        await repository.Received(1).AddAsync(
            Arg.Is<Question>(q => q.Source == QuestionSource.Manual && q.CreatedAtUtc == FixedUtcNow),
            Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportQuestionsCommandHandler_ShouldParseJsonArrayAndWrapper_AndReturnImportedDtos()
    {
        IQuestionRepository repository = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork unitOfWork = Substitute.For<IQuestionBankUnitOfWork>();
        repository.GetByExternalKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((Question?)null);

        var handler = new ImportQuestionsCommandHandler(repository, unitOfWork, new FixedTimeProvider(FixedUtcNow));

        const string jsonPayload = """
            {
              "questions": [
                {
                  "externalKey": "import-001",
                  "content": "There ___ two books on the desk.",
                  "contentLevel": "A1",
                  "explanationVi": "Danh từ số nhiều 'two books' dùng 'There are'.",
                  "answerOptions": [
                    { "text": "are", "isCorrect": true },
                    { "text": "is", "isCorrect": false },
                    { "text": "have", "isCorrect": false }
                  ],
                  "errorPatternCodes": ["THERE_IS_ARE_VS_HAVE_CONFUSION"]
                }
              ]
            }
            """;

        Result<ImportQuestionsResultDto> result = await handler.HandleAsync(
            new ImportQuestionsCommand(jsonPayload),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CreatedCount.Should().Be(1);
        result.Value.UpdatedCount.Should().Be(0);
        result.Value.Questions.Should().HaveCount(1);
        result.Value.Questions[0].Source.Should().Be(QuestionSource.JsonImport);
        result.Value.Questions[0].ContentLevel.Should().Be(ContentLevel.A1);

        await repository.Received(1).AddAsync(Arg.Any<Question>(), Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportQuestionsCommandHandler_ShouldUpsertIdempotently_WhenExternalKeyAlreadyExists()
    {
        Question existingQuestion = Question.Create(
            Guid.NewGuid(),
            "Old content ___.",
            ContentLevel.A1,
            "Giải thích cũ.",
            QuestionSource.JsonImport,
            CreateValidDomainOptions(),
            [ErrorPatternCode.Create("ARTICLE_MISSING")],
            FixedUtcNow.AddDays(-1),
            externalKey: "upsert-001");

        IQuestionRepository repository = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork unitOfWork = Substitute.For<IQuestionBankUnitOfWork>();
        repository.GetByExternalKeyAsync("upsert-001", Arg.Any<CancellationToken>())
            .Returns(existingQuestion);

        var handler = new ImportQuestionsCommandHandler(repository, unitOfWork, new FixedTimeProvider(FixedUtcNow));

        const string arrayJson = """
            [
              {
                "externalKey": "upsert-001",
                "content": "She has lived here ___ 2020.",
                "contentLevel": "B1",
                "explanationVi": "Dùng 'since' với mốc thời gian cụ thể như năm 2020.",
                "answerOptions": [
                  { "text": "since", "isCorrect": true },
                  { "text": "for", "isCorrect": false }
                ],
                "errorPatternCodes": ["FOR_SINCE_CONFUSION"]
              }
            ]
            """;

        Result<ImportQuestionsResultDto> result = await handler.HandleAsync(
            new ImportQuestionsCommand(arrayJson),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.CreatedCount.Should().Be(0);
        result.Value.UpdatedCount.Should().Be(1);
        result.Value.Questions.Should().ContainSingle(q => q.Id == existingQuestion.Id);
        existingQuestion.Content.Should().Be("She has lived here ___ 2020.");
        existingQuestion.ContentLevel.Should().Be(ContentLevel.B1);
        existingQuestion.UpdatedAtUtc.Should().Be(FixedUtcNow);

        await repository.DidNotReceive().AddAsync(Arg.Any<Question>(), Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ not-valid-json")]
    [InlineData("[]")]
    [InlineData("{\"questions\": []}")]
    public async Task ImportQuestionsCommandHandler_ShouldReturnFailure_WhenJsonMalformedOrBatchEmpty(string rawJson)
    {
        IQuestionRepository repository = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork unitOfWork = Substitute.For<IQuestionBankUnitOfWork>();
        var handler = new ImportQuestionsCommandHandler(repository, unitOfWork, new FixedTimeProvider(FixedUtcNow));

        Result<ImportQuestionsResultDto> result = await handler.HandleAsync(
            new ImportQuestionsCommand(rawJson),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GenerateQuestionsCommandHandler_ShouldGenerateAndPersistQuestions_WhenPersistIsTrue()
    {
        IQuestionRepository repository = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork unitOfWork = Substitute.For<IQuestionBankUnitOfWork>();
        IAiQuestionGenerator aiGenerator = Substitute.For<IAiQuestionGenerator>();
        aiGenerator.ProviderName.Returns("FakeAiProvider");
        aiGenerator.GenerateAsync(Arg.Any<AiQuestionGenerationRequest>(), Arg.Any<CancellationToken>())
            .Returns(
            [
                new GeneratedQuestionDraft(
                    "She ___ to Da Nang yesterday.",
                    ContentLevel.A2,
                    "Có trạng từ 'yesterday' nên chia thì quá khứ đơn 'went'.",
                    [
                        new AnswerOptionInput("went", true),
                        new AnswerOptionInput("go", false),
                        new AnswerOptionInput("has gone", false)
                    ],
                    ["PERFECT_VS_PAST_SIMPLE"])
            ]);

        var handler = new GenerateQuestionsCommandHandler(
            aiGenerator,
            repository,
            unitOfWork,
            new FixedTimeProvider(FixedUtcNow));

        Result<GenerateQuestionsResultDto> result = await handler.HandleAsync(
            new GenerateQuestionsCommand("PERFECT_VS_PAST_SIMPLE", ContentLevel.A2, Count: 1, Topic: "Travel", Persist: true),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Provider.Should().Be("FakeAiProvider");
        result.Value.Persisted.Should().BeTrue();
        result.Value.Questions.Should().HaveCount(1);
        result.Value.Questions[0].Source.Should().Be(QuestionSource.AiGenerated);

        await repository.Received(1).AddRangeAsync(
            Arg.Is<IReadOnlyCollection<Question>>(items => items.Count == 1),
            Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GenerateQuestionsCommandHandler_ShouldGenerateWithoutPersisting_WhenPersistIsFalse()
    {
        IQuestionRepository repository = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork unitOfWork = Substitute.For<IQuestionBankUnitOfWork>();
        var generator = new FakeAiQuestionGenerator();
        var handler = new GenerateQuestionsCommandHandler(
            generator,
            repository,
            unitOfWork,
            new FixedTimeProvider(FixedUtcNow));

        Result<GenerateQuestionsResultDto> result = await handler.HandleAsync(
            new GenerateQuestionsCommand("ARTICLE_MISSING", ContentLevel.A1, Count: 2, Topic: "Daily Life", Persist: false),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Persisted.Should().BeFalse();
        result.Value.Questions.Should().HaveCount(2);

        await repository.DidNotReceive().AddRangeAsync(Arg.Any<IReadOnlyCollection<Question>>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FakeAiQuestionGenerator_ShouldReturnDeterministicValidDraftsMatchingRequest()
    {
        var generator = new FakeAiQuestionGenerator();
        var request = new AiQuestionGenerationRequest("PERFECT_VS_PAST_SIMPLE", ContentLevel.B2, 3, "Workplace");

        IReadOnlyList<GeneratedQuestionDraft> firstRun = await generator.GenerateAsync(request, CancellationToken.None);
        IReadOnlyList<GeneratedQuestionDraft> secondRun = await generator.GenerateAsync(request, CancellationToken.None);

        generator.ProviderName.Should().Be("FakeAiProvider");
        firstRun.Should().HaveCount(3);
        firstRun.Should().BeEquivalentTo(secondRun);

        foreach (GeneratedQuestionDraft draft in firstRun)
        {
            draft.ContentLevel.Should().Be(ContentLevel.B2);
            draft.ExplanationVi.Should().NotBeNullOrWhiteSpace();
            draft.AnswerOptions.Should().HaveCountGreaterThanOrEqualTo(2);
            draft.AnswerOptions.Count(o => o.IsCorrect).Should().Be(1);
            draft.ErrorPatternCodes.Should().Contain("PERFECT_VS_PAST_SIMPLE");
        }
    }

    private static IReadOnlyCollection<AnswerOption> CreateValidDomainOptions() =>
    [
        AnswerOption.Create(Guid.NewGuid(), "an", isCorrect: true, displayOrder: 0),
        AnswerOption.Create(Guid.NewGuid(), "a", isCorrect: false, displayOrder: 1)
    ];

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;

        public FixedTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}
