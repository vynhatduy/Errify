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
public sealed class CardDetailBunitTests
{
    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 27, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CardDetail_ShouldShowTargetDateOnButtons_AndLockIntoScheduledStateAfterReview()
    {
        using var ctx = new TestContext();
        ctx.AddTestAuthorization().SetAuthorized("learner@errify.local");

        Guid cardId = Guid.NewGuid();
        var dueCard = new CardDetailViewModel(
            cardId,
            "KNOW_THIRD_PERSON_S",
            "Động Từ Ngôi Thứ 3 Số Ít",
            "Mô tả thẻ",
            2,
            1,
            "layers",
            IsOwned: true,
            Quantity: 1,
            AwardedAtUtc: FixedUtcNow.AddDays(-3),
            LastAwardedAtUtc: FixedUtcNow.AddDays(-1),
            RecipientNumber: 12,
            TotalIssuedCount: 40,
            UnlockHint: "Luyện tập",
            RelatedErrorPatternCode: "THIRD_PERSON_S_MISSING",
            KnowledgeSummary: "Thêm -s/-es.",
            ExampleIncorrect: "She work",
            ExampleCorrect: "She works",
            StudyTipVi: "Chú ý ngôi 3 số ít",
            CanPracticeRelatedContent: true,
            NextReviewAtUtc: null,
            ReviewIntervalDays: 0,
            ReviewCount: 0,
            LastReviewedAtUtc: null,
            IsDue: true,
            LastRemembered: null);

        CardDetailViewModel reviewedCard = dueCard with
        {
            NextReviewAtUtc = FixedUtcNow.AddDays(1),
            ReviewIntervalDays = 1,
            ReviewCount = 1,
            LastReviewedAtUtc = FixedUtcNow,
            IsDue = false,
            LastRemembered = true
        };

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetCardDetailAsync(cardId, Arg.Any<CancellationToken>())
            .Returns(ApiResult<CardDetailViewModel>.Success(dueCard, 200));
        apiClient.ReviewUserCardAsync(cardId, true, Arg.Any<CancellationToken>())
            .Returns(ApiResult<CardDetailViewModel>.Success(reviewedCard, 200));

        ctx.Services.AddSingleton(apiClient);
        ctx.Services.AddSingleton<TimeProvider>(new FixedTimeProvider(FixedUtcNow));

        IRenderedComponent<CardDetail> cut = ctx.RenderComponent<CardDetail>(p => p.Add(x => x.CardId, cardId));

        cut.Find("[data-testid='btn-card-review-remembered']").TextContent.Should().Contain("ngày mai (28/12)");
        cut.Find("[data-testid='btn-card-review-forgot']").TextContent.Should().Contain("ngày mai (28/12)");

        cut.Find("[data-testid='btn-card-review-remembered']").Click();

        cut.FindAll("[data-testid='btn-card-review-remembered']").Should().BeEmpty();
        cut.Find("[data-testid='btn-card-review-override']").TextContent.Should().Contain("Đánh giá lại");
        cut.Find("[data-testid='card-review-controls']").TextContent.Should().Contain("28/12");
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
