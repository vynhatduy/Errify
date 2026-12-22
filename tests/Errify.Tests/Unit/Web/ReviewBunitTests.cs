using Bunit;
using Bunit.TestDoubles;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using ReviewPage = Errify.Web.Components.Pages.Review;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class ReviewBunitTests
{
    [Fact]
    public void ReviewPage_ShouldAllowSelectingOptionSubmittingAnswerAndCompletingQueue()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.AddTestAuthorization().SetAuthorized("learner@errify.local");

        Guid queueId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();
        Guid questionId = Guid.NewGuid();
        Guid opt1 = Guid.NewGuid();
        Guid opt2 = Guid.NewGuid();

        var queue = new DailyReviewQueueViewModel(
            queueId,
            Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow),
            DailyReviewQueueStatusView.Pending,
            1,
            DateTimeOffset.UtcNow,
            [
                new DailyReviewItemViewModel(
                    itemId,
                    0,
                    "PERFECT_TENSE",
                    questionId,
                    "She ___ the report already.",
                    "B1",
                    [
                        new DailyReviewOptionViewModel(opt1, "delivered", 0),
                        new DailyReviewOptionViewModel(opt2, "has delivered", 1)
                    ])
            ],
            ContentLevel: "B1",
            AnsweredCount: 0);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetTodayDailyReviewAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<DailyReviewQueueViewModel>.Success(queue, 200));

        apiClient.SubmitDailyReviewAnswerAsync(queueId, itemId, opt2, Arg.Any<CancellationToken>())
            .Returns(ApiResult<SubmitDailyReviewAnswerViewModel>.Success(
                new SubmitDailyReviewAnswerViewModel(
                    queueId,
                    itemId,
                    questionId,
                    opt2,
                    opt2,
                    IsCorrect: true,
                    ExplanationVi: "Dùng thì hiện tại hoàn thành với 'already'.",
                    QueueStatus: DailyReviewQueueStatusView.Completed,
                    AnsweredCount: 1,
                    TotalItems: 1,
                    JustCompleted: true,
                    AnsweredAtUtc: DateTimeOffset.UtcNow),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<ReviewPage> cut = ctx.RenderComponent<ReviewPage>();

        // Submit button disabled before selecting an option
        cut.Find("[data-testid='btn-submit-review-1']").HasAttribute("disabled").Should().BeTrue();

        // Select option 2 and submit
        cut.Find($"[data-testid='review-opt-{itemId}-{opt2}']").Click();
        cut.Find("[data-testid='btn-submit-review-1']").HasAttribute("disabled").Should().BeFalse();
        cut.Find("[data-testid='btn-submit-review-1']").Click();

        // Result pill, explanation, and completion banner should be shown
        cut.Find("[data-testid='review-result-1']").TextContent.Should().Contain("Chính xác");
        cut.Find("[data-testid='review-explanation-1']").TextContent.Should().Contain("hiện tại hoàn thành");
        cut.Find("[data-testid='review-completed-badge']").Should().NotBeNull();
        cut.Find("[data-testid='review-done-banner']").Should().NotBeNull();
        cut.Find("[data-testid='review-xp-note']").TextContent.Should().Contain("không cộng thêm XP");
        cut.Find("[data-testid='review-next-practice']").GetAttribute("href").Should().Be("/practice");
        cut.Find("[data-testid='review-next-tutor']").GetAttribute("href").Should().Be("/tutor?tab=daily-plan");
    }
}
