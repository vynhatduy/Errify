using Bunit;
using Bunit.TestDoubles;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using TutorPage = Errify.Web.Components.Pages.Tutor;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class TutorPageBunitTests
{
    [Fact]
    public void TutorPage_ShouldRenderFiveMinutePlanAllowAnsweringExtraQuestionAndCompleting()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.AddTestAuthorization().SetAuthorized("learner@errify.local");

        Guid q1Id = Guid.NewGuid();
        Guid opt1 = Guid.NewGuid();
        Guid opt2 = Guid.NewGuid();
        Guid extraQId = Guid.NewGuid();

        var plan = new DailyFiveMinutePlanViewModel(
            new DateOnly(2026, 12, 17),
            CompletedToday: false,
            CompletedPlanDays: 2,
            DueStudyCardsCount: 1,
            FocusErrorPatterns: ["PERFECT_TENSE"],
            PracticeQuestions:
            [
                new DailyPlanQuestionViewModel(
                    q1Id,
                    "She has worked here ___ 2022.",
                    "B1",
                    [
                        new DailyPlanQuestionOptionViewModel(opt1, "for", 0),
                        new DailyPlanQuestionOptionViewModel(opt2, "since", 1)
                    ])
            ],
            ListeningItem: new DailyFiveMinuteListeningItemViewModel(
                "She has worked at this studio since 2022.",
                "PERFECT_TENSE",
                "Dùng since với mốc thời gian."),
            Reminder: new TutorReminderPreferenceViewModel(true, "20:00", "Asia/Ho_Chi_Minh", null, 2));

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetDailyFiveMinutePlanAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<DailyFiveMinutePlanViewModel>.Success(plan, 200));
        apiClient.GetTutorConversationsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<TutorConversationSummaryViewModel>>.Success([], 200));
        apiClient.GetStudyCardsAsync(Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<UserStudyCardViewModel>>.Success([], 200));
        apiClient.SubmitDailyPlanPracticeAsync(q1Id, opt2, Arg.Any<CancellationToken>())
            .Returns(ApiResult<DailyPlanPracticeEvaluationViewModel>.Success(
                new DailyPlanPracticeEvaluationViewModel(q1Id, true, opt2, "Dùng 'since' với mốc 2022.", ["PERFECT_TENSE"]),
                200));
        apiClient.GetExtraDailyPlanQuestionAsync(Arg.Any<string?>(), Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<DailyPlanQuestionViewModel>.Success(
                new DailyPlanQuestionViewModel(extraQId, "Extra question ___?", "B1", [new DailyPlanQuestionOptionViewModel(Guid.NewGuid(), "is", 0)]),
                200));
        apiClient.CompleteDailyFiveMinutePlanAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<DailyFiveMinuteCompleteResultViewModel>.Success(
                new DailyFiveMinuteCompleteResultViewModel(new DateOnly(2026, 12, 17), true, 50, 3, "Hẹn ngày mai!"),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<TutorPage> cut = ctx.RenderComponent<TutorPage>();

        // Answer question 1
        cut.Find($"[data-testid='plan-opt-{q1Id}-{opt2}']").Click();
        cut.Find("[data-testid='btn-submit-plan-q-1']").Click();

        // Complete listening step
        cut.Find("[data-testid='daily-listening-input']").Input("She has worked at this studio since 2022.");
        cut.Find("[data-testid='btn-check-listening']").Click();

        // Request an extra question
        cut.Find("[data-testid='btn-extra-question']").Click();
        cut.Find("[data-testid='daily-plan-q-2']").Should().NotBeNull();

        // Complete the 5-minute plan
        cut.Find("[data-testid='btn-complete-daily-plan']").Click();
        cut.Find("[data-testid='daily-plan-completed-banner']").TextContent.Should().Contain("+50 XP");
    }
}
