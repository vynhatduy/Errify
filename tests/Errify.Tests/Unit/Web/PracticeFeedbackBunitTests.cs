using Bunit;
using Bunit.TestDoubles;
using Errify.Web.Components.Pages;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class PracticeFeedbackBunitTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 27, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CardPracticeSummary_WhenCardAlreadyScheduled_ShouldShowEarnedXpAndNoDoubleReviewButton()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.AddTestAuthorization().SetAuthorized("learner@errify.local");

        Guid sessionId = Guid.NewGuid();
        Guid cardId = Guid.NewGuid();
        Guid qId = Guid.NewGuid();
        Guid optId = Guid.NewGuid();

        var session = new LearningSessionViewModel(
            sessionId,
            Guid.NewGuid(),
            LearningSessionStatusView.Completed,
            Score: 3,
            TotalQuestions: 3,
            StartedAtUtc: FixedUtcNow.AddMinutes(-5),
            CompletedAtUtc: FixedUtcNow,
            Questions:
            [
                new SessionQuestionViewModel(
                    qId,
                    0,
                    "She ___ happy.",
                    "B1",
                    SessionQuestionStatusView.Correct,
                    optId,
                    [new AnswerOptionViewModel(optId, "is", 0)])
            ],
            Mode: LearningSessionModeView.CardPractice,
            SourceCardId: cardId);

        var scheduledCard = new CardDetailViewModel(
            cardId,
            "KNOW_ED_ING",
            "Tính Từ Đuôi -ed vs -ing",
            "Mô tả",
            2,
            1,
            "layers",
            true,
            1,
            FixedUtcNow.AddDays(-2),
            FixedUtcNow.AddDays(-1),
            5,
            20,
            "Luyện tập",
            "ED_ING_ADJECTIVE_CONFUSION",
            null,
            null,
            null,
            null,
            true,
            NextReviewAtUtc: FixedUtcNow.AddDays(1),
            ReviewIntervalDays: 1,
            ReviewCount: 1,
            LastReviewedAtUtc: FixedUtcNow.AddMinutes(-10),
            IsDue: false,
            LastRemembered: true);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetPublicDonationSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<DonationSettingsViewModel>.Success(
                new DonationSettingsViewModel(false, "", "", "", "", "", null),
                200));
        apiClient.GetSessionAsync(sessionId, Arg.Any<CancellationToken>())
            .Returns(ApiResult<LearningSessionViewModel>.Success(session, 200));
        apiClient.GetCardDetailAsync(cardId, Arg.Any<CancellationToken>())
            .Returns(ApiResult<CardDetailViewModel>.Success(scheduledCard, 200));

        ctx.Services.AddSingleton(apiClient);
        ctx.Services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedUtcNow));

        IRenderedComponent<Practice> cut = ctx.RenderComponent<Practice>(p => p.Add(x => x.SessionId, sessionId));

        cut.Find("[data-testid='summary-earned-xp']").TextContent.Should().Contain("+30 XP");
        cut.Find("[data-testid='summary-score-text']").TextContent.Should().Contain("3 / 3 câu đúng");
        cut.Find("[data-testid='card-practice-already-scheduled']").TextContent.Should().Contain("Ngày mai (28/12)");
        cut.FindAll("[data-testid='btn-suggest-card-remembered']").Should().BeEmpty();
    }

    [Fact]
    public void CardPracticeSummary_WhenCardIsDue_ShouldShowExplicitDatesOnButtons()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.AddTestAuthorization().SetAuthorized("learner@errify.local");

        Guid sessionId = Guid.NewGuid();
        Guid cardId = Guid.NewGuid();
        Guid qId = Guid.NewGuid();
        Guid optId = Guid.NewGuid();

        var session = new LearningSessionViewModel(
            sessionId,
            Guid.NewGuid(),
            LearningSessionStatusView.Completed,
            Score: 5,
            TotalQuestions: 5,
            StartedAtUtc: FixedUtcNow.AddMinutes(-5),
            CompletedAtUtc: FixedUtcNow,
            Questions:
            [
                new SessionQuestionViewModel(
                    qId,
                    0,
                    "She ___ happy.",
                    "B1",
                    SessionQuestionStatusView.Correct,
                    optId,
                    [new AnswerOptionViewModel(optId, "is", 0)])
            ],
            Mode: LearningSessionModeView.CardPractice,
            SourceCardId: cardId);

        var dueCard = new CardDetailViewModel(
            cardId,
            "KNOW_ED_ING",
            "Tính Từ Đuôi -ed vs -ing",
            "Mô tả",
            2,
            1,
            "layers",
            true,
            1,
            FixedUtcNow.AddDays(-2),
            FixedUtcNow.AddDays(-1),
            5,
            20,
            "Luyện tập",
            "ED_ING_ADJECTIVE_CONFUSION",
            null,
            null,
            null,
            null,
            true,
            NextReviewAtUtc: FixedUtcNow.AddHours(-1),
            ReviewIntervalDays: 1,
            ReviewCount: 1,
            LastReviewedAtUtc: FixedUtcNow.AddDays(-1),
            IsDue: true,
            LastRemembered: true);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetPublicDonationSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<DonationSettingsViewModel>.Success(
                new DonationSettingsViewModel(false, "", "", "", "", "", null),
                200));
        apiClient.GetSessionAsync(sessionId, Arg.Any<CancellationToken>())
            .Returns(ApiResult<LearningSessionViewModel>.Success(session, 200));
        apiClient.GetCardDetailAsync(cardId, Arg.Any<CancellationToken>())
            .Returns(ApiResult<CardDetailViewModel>.Success(dueCard, 200));

        ctx.Services.AddSingleton(apiClient);
        ctx.Services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedUtcNow));

        IRenderedComponent<Practice> cut = ctx.RenderComponent<Practice>(p => p.Add(x => x.SessionId, sessionId));

        cut.Find("[data-testid='summary-earned-xp']").TextContent.Should().Contain("+50 XP");
        cut.Find("[data-testid='btn-suggest-card-remembered']").TextContent.Should().Contain("sau 3 ngày (30/12)");
        cut.Find("[data-testid='btn-suggest-card-forgot']").TextContent.Should().Contain("ngày mai (28/12)");
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
