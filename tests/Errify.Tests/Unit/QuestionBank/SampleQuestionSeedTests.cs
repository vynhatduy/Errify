using Errify.ErrorAnalysis.Domain.Seed;
using Errify.QuestionBank.Application;
using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Commands.ImportSampleQuestions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Application.Queries.GetSampleSeedStatus;
using Errify.QuestionBank.Application.SampleSeed;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Infrastructure.Seed;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.QuestionBank;

[Trait("Category", "Unit")]
public sealed class SampleQuestionSeedTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Catalog_ShouldMatchStarterTaxonomyV1Exactly()
    {
        HashSet<string> taxonomyCodes = StarterTaxonomyV1.ErrorPatterns
            .Select(static p => p.Code)
            .ToHashSet(StringComparer.Ordinal);

        SampleQuestionSeedCatalog.PatternCodeSet.Should().BeEquivalentTo(taxonomyCodes);
        SampleQuestionSeedCatalog.ExpectedTotalCount.Should().Be(38 * 6 * 50);
    }

    [Fact]
    public void EmbeddedSeed_ShouldContainExactly50QuestionsPerPatternAndLevel()
    {
        var provider = new EmbeddedSampleQuestionSeedProvider();
        IReadOnlyList<SampleSeedQuestionItem> items = provider.GetQuestions();

        items.Should().HaveCount(SampleQuestionSeedCatalog.ExpectedTotalCount);

        foreach (string pattern in SampleQuestionSeedCatalog.AllPatternCodes)
        {
            foreach (ContentLevel level in SampleQuestionSeedCatalog.AllLevels)
            {
                items.Count(x => x.ErrorPatternCodes.Contains(pattern) && x.ContentLevel == level)
                    .Should().Be(SampleQuestionSeedCatalog.QuestionsPerPatternPerLevel,
                        $"pattern {pattern} at level {level} must have exactly 50 questions");
            }
        }
    }

    [Fact]
    public void EmbeddedSeed_AllQuestions_ShouldPassGeneralAndPatternRules()
    {
        var provider = new EmbeddedSampleQuestionSeedProvider();
        IReadOnlyList<SampleSeedQuestionItem> items = provider.GetQuestions();

        SampleSeedValidationReport report = SampleQuestionSeedValidator.Validate(items, requireCompleteCatalog: true);

        report.IsValid.Should().BeTrue(
            report.Issues.Count == 0
                ? string.Empty
                : string.Join(Environment.NewLine, report.Issues.Take(20).Select(static i => $"[{i.RuleCode}] {i.ExternalKey}: {i.Message}")));
    }

    [Fact]
    public void EmbeddedSeed_CorrectAnswerPosition_ShouldBeBalanced()
    {
        var provider = new EmbeddedSampleQuestionSeedProvider();
        IReadOnlyList<SampleSeedQuestionItem> items = provider.GetQuestions();

        int[] counts = new int[4];
        foreach (SampleSeedQuestionItem item in items)
        {
            int idx = item.AnswerOptions.ToList().FindIndex(static o => o.IsCorrect);
            idx.Should().BeInRange(0, 3);
            counts[idx]++;
        }

        double total = items.Count;
        for (int pos = 0; pos < 4; pos++)
        {
            double share = counts[pos] / total;
            share.Should().BeInRange(0.15, 0.45, $"correct answer position {pos} should stay balanced");
        }
    }

    [Fact]
    public void EmbeddedSeed_ShouldMatchGeneratorOutput()
    {
        var provider = new EmbeddedSampleQuestionSeedProvider();
        IReadOnlyList<SampleSeedQuestionItem> embedded = provider.GetQuestions();
        IReadOnlyList<SampleSeedQuestionItem> generated = Errify.SampleSeedGenerator.Program.GenerateAllItems();

        embedded.Should().HaveCount(generated.Count);

        Dictionary<string, SampleSeedQuestionItem> embeddedMap = embedded.ToDictionary(static x => x.ExternalKey, StringComparer.Ordinal);
        foreach (SampleSeedQuestionItem expected in generated)
        {
            embeddedMap.TryGetValue(expected.ExternalKey, out SampleSeedQuestionItem? actual).Should().BeTrue();
            actual!.Content.Should().Be(expected.Content);
            actual.ContentLevel.Should().Be(expected.ContentLevel);
            actual.ExplanationVi.Should().Be(expected.ExplanationVi);
            actual.AnswerOptions.Should().Equal(expected.AnswerOptions);
            actual.ErrorPatternCodes.Should().Equal(expected.ErrorPatternCodes);
        }
    }

    [Fact]
    public async Task ImportSampleQuestionsHandler_FirstRun_ShouldCreateQuestionsWithSampleSeedAndApproved()
    {
        IReadOnlyList<SampleSeedQuestionItem> sampleSubset = new EmbeddedSampleQuestionSeedProvider()
            .GetQuestions()
            .Take(5)
            .ToList();

        ISampleQuestionSeedProvider seedProvider = Substitute.For<ISampleQuestionSeedProvider>();
        seedProvider.GetQuestions().Returns(sampleSubset);

        ISampleSeedImportRepository importRepo = Substitute.For<ISampleSeedImportRepository>();
        importRepo.GetBySeedKeyAsync(SampleQuestionSeedCatalog.SeedKey, Arg.Any<CancellationToken>())
            .Returns((SampleSeedImport?)null);
        importRepo.TryInsertMarkerAsync(Arg.Any<SampleSeedImport>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var addedQuestions = new List<Question>();
        IQuestionRepository questionRepo = Substitute.For<IQuestionRepository>();
        questionRepo.GetExistingExternalKeysAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.Ordinal));
        questionRepo.AddRangeAsync(Arg.Do<IReadOnlyCollection<Question>>(q => addedQuestions.AddRange(q)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        IQuestionBankUnitOfWork uow = Substitute.For<IQuestionBankUnitOfWork>();
        uow.ExecuteInTransactionAsync(Arg.Any<Func<CancellationToken, Task<Result<ImportSampleQuestionsResultDto>>>>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.ArgAt<Func<CancellationToken, Task<Result<ImportSampleQuestionsResultDto>>>>(0)(CancellationToken.None));

        var handler = new ImportSampleQuestionsCommandHandler(
            seedProvider,
            importRepo,
            questionRepo,
            uow,
            new FixedTimeProvider(FixedNow));

        Result<ImportSampleQuestionsResultDto> result = await handler.HandleAsync(
            new ImportSampleQuestionsCommand(Guid.NewGuid(), "admin@errify.local"));

        result.IsSuccess.Should().BeTrue();
        result.Value.CreatedCount.Should().Be(5);
        result.Value.SkippedCount.Should().Be(0);
        addedQuestions.Should().HaveCount(5);
        addedQuestions.Should().OnlyContain(static q => q.Source == QuestionSource.SampleSeed && q.ApprovalStatus == QuestionApprovalStatus.Approved);
        await importRepo.Received(1).UpdateCountAsync(Arg.Any<Guid>(), 5, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportSampleQuestionsHandler_SecondRun_ShouldReturnAlreadyImportedError()
    {
        ISampleQuestionSeedProvider seedProvider = Substitute.For<ISampleQuestionSeedProvider>();
        ISampleSeedImportRepository importRepo = Substitute.For<ISampleSeedImportRepository>();
        importRepo.GetBySeedKeyAsync(SampleQuestionSeedCatalog.SeedKey, Arg.Any<CancellationToken>())
            .Returns(SampleSeedImport.Create(Guid.NewGuid(), SampleQuestionSeedCatalog.SeedKey, Guid.NewGuid(), "admin@errify.local", FixedNow, 11400));

        IQuestionRepository questionRepo = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork uow = Substitute.For<IQuestionBankUnitOfWork>();

        var handler = new ImportSampleQuestionsCommandHandler(
            seedProvider,
            importRepo,
            questionRepo,
            uow,
            new FixedTimeProvider(FixedNow));

        Result<ImportSampleQuestionsResultDto> result = await handler.HandleAsync(
            new ImportSampleQuestionsCommand(Guid.NewGuid(), "admin@errify.local"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(QuestionBankErrors.SampleSeedAlreadyImported.Code);
        await questionRepo.DidNotReceive().AddRangeAsync(Arg.Any<IReadOnlyCollection<Question>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportSampleQuestionsHandler_InvalidSeed_ShouldFailWithoutWriting()
    {
        ISampleQuestionSeedProvider seedProvider = Substitute.For<ISampleQuestionSeedProvider>();
        seedProvider.GetQuestions().Returns(
        [
            new SampleSeedQuestionItem(
                "BAD-KEY",
                "Broken sentence without blank.",
                ContentLevel.A1,
                "Too short",
                [new AnswerOptionInput("a", true)],
                ["UNKNOWN_PATTERN"],
                "BAD-01")
        ]);

        ISampleSeedImportRepository importRepo = Substitute.For<ISampleSeedImportRepository>();
        importRepo.GetBySeedKeyAsync(SampleQuestionSeedCatalog.SeedKey, Arg.Any<CancellationToken>())
            .Returns((SampleSeedImport?)null);

        IQuestionRepository questionRepo = Substitute.For<IQuestionRepository>();
        IQuestionBankUnitOfWork uow = Substitute.For<IQuestionBankUnitOfWork>();

        var handler = new ImportSampleQuestionsCommandHandler(
            seedProvider,
            importRepo,
            questionRepo,
            uow,
            new FixedTimeProvider(FixedNow));

        Result<ImportSampleQuestionsResultDto> result = await handler.HandleAsync(
            new ImportSampleQuestionsCommand(Guid.NewGuid(), "admin@errify.local"));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(QuestionBankErrors.SampleSeedInvalid.Code);
        await importRepo.DidNotReceive().TryInsertMarkerAsync(Arg.Any<SampleSeedImport>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetSampleSeedStatusHandler_ShouldReturnImportedMetadataWhenRecordExists()
    {
        ISampleQuestionSeedProvider seedProvider = Substitute.For<ISampleQuestionSeedProvider>();
        seedProvider.GetQuestions().Returns(new EmbeddedSampleQuestionSeedProvider().GetQuestions());

        ISampleSeedImportRepository importRepo = Substitute.For<ISampleSeedImportRepository>();
        importRepo.GetBySeedKeyAsync(SampleQuestionSeedCatalog.SeedKey, Arg.Any<CancellationToken>())
            .Returns(SampleSeedImport.Create(Guid.NewGuid(), SampleQuestionSeedCatalog.SeedKey, Guid.NewGuid(), "boss@errify.local", FixedNow, 11400));

        var handler = new GetSampleSeedStatusQueryHandler(importRepo, seedProvider);
        Result<SampleSeedStatusDto> result = await handler.HandleAsync(new GetSampleSeedStatusQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.IsImported.Should().BeTrue();
        result.Value.ImportedByEmail.Should().Be("boss@errify.local");
        result.Value.QuestionCount.Should().Be(11400);
        result.Value.AvailableCount.Should().Be(11400);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
