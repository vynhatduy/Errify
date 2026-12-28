using Errify.ErrorAnalysis.Application.Abstractions;
using Errify.ErrorAnalysis.Application.IntegrationEvents;
using Errify.ErrorAnalysis.Application.Models;
using Errify.ErrorAnalysis.Application.Queries.GetMyErrorAnalysis;
using Errify.ErrorAnalysis.Domain.Entities;
using Errify.Learning.Contracts;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.ErrorAnalysis;

[Trait("Category", "Unit")]
public sealed class ErrorAnalysisDomainAndApplicationTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 11, 26, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Invariant", "INV-18")]
    public void UserErrorRecord_Create_ShouldInitializeCount1_AndRejectUnclassifiedOrInvalidCode()
    {
        Guid userId = Guid.NewGuid();
        UserErrorRecord record = UserErrorRecord.Create(
            Guid.NewGuid(),
            userId,
            "THIRD_PERSON_S_MISSING",
            FixedUtcNow);

        record.UserId.Should().Be(userId);
        record.ErrorPatternCode.Should().Be("THIRD_PERSON_S_MISSING");
        record.FailedCount.Should().Be(1);
        record.LastFailedAtUtc.Should().Be(FixedUtcNow);
        record.CreatedAtUtc.Should().Be(FixedUtcNow);

        Action unclassifiedAct = () => UserErrorRecord.Create(
            Guid.NewGuid(),
            userId,
            "UNCLASSIFIED",
            FixedUtcNow);

        unclassifiedAct.Should().Throw<DomainException>()
            .Where(e => e.Error.Code == "ErrorAnalysis.UnclassifiedPatternForbidden");

        Action invalidFormatAct = () => UserErrorRecord.Create(
            Guid.NewGuid(),
            userId,
            "invalid_lower",
            FixedUtcNow);

        invalidFormatAct.Should().Throw<DomainException>();
    }

    [Fact]
    public void UserErrorRecord_RecordFailure_ShouldIncrementFailedCount_AndUpdateTimestamp()
    {
        UserErrorRecord record = UserErrorRecord.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "ARTICLE_MISSING",
            FixedUtcNow);

        DateTimeOffset later = FixedUtcNow.AddMinutes(5);
        record.RecordFailure(later);

        record.FailedCount.Should().Be(2);
        record.LastFailedAtUtc.Should().Be(later);
    }

    [Fact]
    public async Task QuestionFailedIntegrationEventHandler_WhenNoRecordExists_ShouldCreateRecordWithCount1()
    {
        Guid userId = Guid.NewGuid();
        IUserErrorRecordRepository repository = Substitute.For<IUserErrorRecordRepository>();
        IErrorAnalysisUnitOfWork unitOfWork = Substitute.For<IErrorAnalysisUnitOfWork>();
        repository.FindByUserAndPatternAsync(userId, "THIRD_PERSON_S_MISSING", Arg.Any<CancellationToken>())
            .Returns((UserErrorRecord?)null);

        var handler = new QuestionFailedIntegrationEventHandler(
            repository,
            unitOfWork,
            new FixedTimeProvider(FixedUtcNow));

        var evt = new QuestionFailedIntegrationEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            userId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ["THIRD_PERSON_S_MISSING"],
            FixedUtcNow.AddSeconds(-1));

        await handler.HandleAsync(evt, CancellationToken.None);

        await repository.Received(1).AddAsync(
            Arg.Is<UserErrorRecord>(r =>
                r.UserId == userId &&
                r.ErrorPatternCode == "THIRD_PERSON_S_MISSING" &&
                r.FailedCount == 1 &&
                r.LastFailedAtUtc == FixedUtcNow),
            Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QuestionFailedIntegrationEventHandler_WhenRecordExists_ShouldIncrementCount_AndUpdateTimestamp()
    {
        Guid userId = Guid.NewGuid();
        UserErrorRecord existing = UserErrorRecord.Create(
            Guid.NewGuid(),
            userId,
            "ARTICLE_A_AN_CONFUSION",
            FixedUtcNow.AddHours(-1));

        IUserErrorRecordRepository repository = Substitute.For<IUserErrorRecordRepository>();
        IErrorAnalysisUnitOfWork unitOfWork = Substitute.For<IErrorAnalysisUnitOfWork>();
        repository.FindByUserAndPatternAsync(userId, "ARTICLE_A_AN_CONFUSION", Arg.Any<CancellationToken>())
            .Returns(existing);

        DateTimeOffset handledAt = FixedUtcNow.AddMinutes(10);
        var handler = new QuestionFailedIntegrationEventHandler(
            repository,
            unitOfWork,
            new FixedTimeProvider(handledAt));

        var evt = new QuestionFailedIntegrationEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            userId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            ["ARTICLE_A_AN_CONFUSION"],
            handledAt);

        await handler.HandleAsync(evt, CancellationToken.None);

        existing.FailedCount.Should().Be(2);
        existing.LastFailedAtUtc.Should().Be(handledAt);
        await repository.DidNotReceive().AddAsync(Arg.Any<UserErrorRecord>(), Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetMyErrorAnalysisQueryHandler_ShouldReturnOrderedDescending_AndEnrichedWithTaxonomyNames()
    {
        Guid userId = Guid.NewGuid();
        UserErrorRecord topError = UserErrorRecord.Create(Guid.NewGuid(), userId, "THIRD_PERSON_S_MISSING", FixedUtcNow);
        topError.RecordFailure(FixedUtcNow.AddMinutes(1));
        topError.RecordFailure(FixedUtcNow.AddMinutes(2));

        UserErrorRecord secondError = UserErrorRecord.Create(Guid.NewGuid(), userId, "ARTICLE_A_AN_CONFUSION", FixedUtcNow);

        IUserErrorRecordRepository repository = Substitute.For<IUserErrorRecordRepository>();
        repository.GetByUserOrderedByFrequencyAsync(userId, Arg.Any<CancellationToken>())
            .Returns([topError, secondError]);

        var handler = new GetMyErrorAnalysisQueryHandler(repository);
        Result<IReadOnlyList<UserErrorSummaryDto>> result = await handler.HandleAsync(
            new GetMyErrorAnalysisQuery(userId),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value[0].ErrorPatternCode.Should().Be("THIRD_PERSON_S_MISSING");
        result.Value[0].FailedCount.Should().Be(3);
        result.Value[0].NameVi.Should().NotBeNullOrWhiteSpace();
        result.Value[0].NameEn.Should().NotBeNullOrWhiteSpace();
        result.Value[1].ErrorPatternCode.Should().Be("ARTICLE_A_AN_CONFUSION");
        result.Value[1].FailedCount.Should().Be(1);
    }

    [Fact]
    public async Task GetMyErrorAnalysisQueryHandler_ShouldTranslateLegacyReflexTenseFormError()
    {
        Guid userId = Guid.NewGuid();
        UserErrorRecord tenseError = UserErrorRecord.Create(Guid.NewGuid(), userId, "TENSE_FORM_ERROR", FixedUtcNow);
        tenseError.RecordFailure(FixedUtcNow.AddMinutes(1));
        tenseError.RecordFailure(FixedUtcNow.AddMinutes(2));

        IUserErrorRecordRepository repository = Substitute.For<IUserErrorRecordRepository>();
        repository.GetByUserOrderedByFrequencyAsync(userId, Arg.Any<CancellationToken>())
            .Returns([tenseError]);

        var handler = new GetMyErrorAnalysisQueryHandler(repository);
        Result<IReadOnlyList<UserErrorSummaryDto>> result = await handler.HandleAsync(
            new GetMyErrorAnalysisQuery(userId),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        result.Value[0].ErrorPatternCode.Should().Be("TENSE_FORM_ERROR");
        result.Value[0].NameVi.Should().Be("Dùng sai dạng động từ theo thì");
        result.Value[0].NameEn.Should().Be("Incorrect Verb Tense Form");
        result.Value[0].FailedCount.Should().Be(3);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
