using System.Security.Claims;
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
public sealed class HomeChecklistBunitTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 27, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void HomeChecklist_WhenReviewAndPracticeDoneAnd15CardsDue_ShouldPrioritizeCardsCtaAndDeduplicateErrorText()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("learner@errify.test");
        auth.SetClaims(new Claim("sub", Guid.NewGuid().ToString()));

        var completedQueue = new DailyReviewQueueViewModel(
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow),
            DailyReviewQueueStatusView.Completed,
            12,
            FixedNow,
            [],
            ContentLevel: "B1",
            AnsweredCount: 12);

        IErrifyApiClient apiClient = CreateBaseApiClient(
            streak: 13,
            dueCount: 15,
            reviewQueue: completedQueue,
            todayPractice: new TodayPracticeSummaryViewModel(1, 10, 8, 80),
            errors:
            [
                new UserErrorSummaryViewModel("TENSE_FORM_ERROR", "Dùng sai dạng động từ theo thì", "Incorrect Verb Tense Form", 3, FixedNow),
                new UserErrorSummaryViewModel("UNKNOWN_RAW_CODE", "UNKNOWN_RAW_CODE", "UNKNOWN_RAW_CODE", 1, FixedNow)
            ]);

        ctx.Services.AddSingleton(apiClient);
        IRenderedComponent<Home> cut = ctx.RenderComponent<Home>();

        cut.Find("[data-testid='home-checklist-progress']").TextContent.Should().Contain("2/3 hoàn thành");
        cut.Find("[data-testid='checklist-item-review']").ClassList.Should().Contain("is-done");
        cut.Find("[data-testid='checklist-item-practice']").TextContent.Should().Contain("10 câu · +80 XP");
        cut.Find("[data-testid='checklist-item-cards']").TextContent.Should().Contain("Còn 15 thẻ");
        cut.Find("[data-testid='home-next-cta-cards']").TextContent.Should().Contain("Ôn 15 thẻ");

        // Translated error shows Vietnamese label; unknown fallback code does not repeat 3 times.
        cut.Find(".error-list").TextContent.Should().Contain("Dùng sai dạng động từ theo thì");
        string unknownRowText = cut.FindAll(".error-row")[1].TextContent;
        unknownRowText.Split("UNKNOWN_RAW_CODE").Length.Should().Be(2);
    }

    [Fact]
    public void HomeChecklist_WhenAllThreeDone_ShouldDisplayDailyCompletionAndStreak()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("learner@errify.test");
        auth.SetClaims(new Claim("sub", Guid.NewGuid().ToString()));

        var completedQueue = new DailyReviewQueueViewModel(
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow),
            DailyReviewQueueStatusView.Completed,
            12,
            FixedNow,
            [],
            ContentLevel: "B1",
            AnsweredCount: 12);

        IErrifyApiClient apiClient = CreateBaseApiClient(
            streak: 13,
            dueCount: 0,
            reviewQueue: completedQueue,
            todayPractice: new TodayPracticeSummaryViewModel(1, 10, 9, 90),
            errors: []);

        ctx.Services.AddSingleton(apiClient);
        IRenderedComponent<Home> cut = ctx.RenderComponent<Home>();

        cut.Find("[data-testid='home-checklist-progress']").TextContent.Should().Contain("3/3 hoàn thành");
        cut.Find("[data-testid='home-daily-goal-complete']").TextContent.Should().Contain("Hoàn thành hôm nay, chuỗi 13 ngày");
        cut.Find("[data-testid='home-next-cta-done']").TextContent.Should().Contain("Đã đủ hôm nay — hẹn mai");
    }

    private static IErrifyApiClient CreateBaseApiClient(
        int streak,
        int dueCount,
        DailyReviewQueueViewModel? reviewQueue,
        TodayPracticeSummaryViewModel todayPractice,
        IReadOnlyList<UserErrorSummaryViewModel> errors)
    {
        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetGamificationProfileAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<GamificationProfileViewModel>.Success(
                new GamificationProfileViewModel(Guid.NewGuid(), 1030, streak, streak, FixedNow),
                200));
        apiClient.GetMyErrorAnalysisAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<UserErrorSummaryViewModel>>.Success(errors, 200));
        apiClient.GetMyCardsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<MyCardsCollectionViewModel>.Success(
                new MyCardsCollectionViewModel(10, 20, [], dueCount),
                200));
        apiClient.GetTodayDailyReviewAsync(Arg.Any<CancellationToken>())
            .Returns(reviewQueue is null
                ? ApiResult<DailyReviewQueueViewModel>.Failure(404, new ApiProblemDetails { Status = 404 })
                : ApiResult<DailyReviewQueueViewModel>.Success(reviewQueue, 200));
        apiClient.GetTodayPracticeSummaryAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<TodayPracticeSummaryViewModel>.Success(todayPractice, 200));
        apiClient.GetPublicDonationSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<DonationSettingsViewModel>.Success(
                new DonationSettingsViewModel(false, "", "", "", "", "", null),
                200));
        return apiClient;
    }
}
