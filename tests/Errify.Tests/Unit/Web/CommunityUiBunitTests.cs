using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Errify.Web.Components.Admin;
using Errify.Web.Components.Layout;
using Errify.Web.Components.Pages;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class CommunityUiBunitTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NavMenu_WhenAuthorized_ShouldShowContributeLeaderboardAndFeedbackLinks()
    {
        using var ctx = new TestContext();
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("learner@errify.test");

        IRenderedComponent<NavMenu> cut = ctx.RenderComponent<NavMenu>();

        cut.Find("a[href='/contribute']").TextContent.Should().Contain("Đóng góp");
        cut.Find("a[href='/leaderboard']").TextContent.Should().Contain("Xếp hạng");
        cut.Find("a[href='/feedback']").TextContent.Should().Contain("Góp ý");
    }

    [Fact]
    public void PracticePage_ShouldDisplayQuestionContributorName()
    {
        using var ctx = new TestContext();
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("learner@errify.test");
        auth.SetClaims(new Claim("sub", Guid.NewGuid().ToString()));

        Guid sessionId = Guid.NewGuid();
        Guid questionId = Guid.NewGuid();
        var session = new LearningSessionViewModel(
            sessionId,
            Guid.NewGuid(),
            LearningSessionStatusView.Active,
            0,
            1,
            FixedNow,
            null,
            [
                new SessionQuestionViewModel(
                    questionId,
                    0,
                    "She ___ English daily.",
                    "A2",
                    SessionQuestionStatusView.Pending,
                    null,
                    [
                        new AnswerOptionViewModel(Guid.NewGuid(), "studies", 0),
                        new AnswerOptionViewModel(Guid.NewGuid(), "study", 1)
                    ],
                    "Nguyễn Minh Anh")
            ]);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetSessionAsync(sessionId, Arg.Any<CancellationToken>())
            .Returns(ApiResult<LearningSessionViewModel>.Success(session, 200));
        apiClient.GetPublicDonationSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<DonationSettingsViewModel>.Success(
                new DonationSettingsViewModel(false, "", "", "", "", "", null), 200));

        ctx.Services.AddSingleton(apiClient);
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        IRenderedComponent<Practice> cut = ctx.RenderComponent<Practice>(p => p.Add(x => x.SessionId, sessionId));

        cut.Markup.Should().Contain("Đóng góp bởi:");
        cut.Markup.Should().Contain("Nguyễn Minh Anh");
    }

    [Fact]
    public async Task LeaderboardPage_ShouldRenderBothContributorAndDonationTabs()
    {
        using var ctx = new TestContext();

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetContributorLeaderboardAsync(50, Arg.Any<CancellationToken>())
            .Returns(ApiResult<ContributorLeaderboardViewModel>.Success(
                new ContributorLeaderboardViewModel(
                    12,
                    1,
                    [new ContributorLeaderboardEntryViewModel(1, Guid.NewGuid(), "Trần Minh", 12, 14, FixedNow)]),
                200));
        apiClient.GetDonationLeaderboardAsync(50, Arg.Any<CancellationToken>())
            .Returns(ApiResult<DonationLeaderboardViewModel>.Success(
                new DonationLeaderboardViewModel(
                    250_000,
                    1,
                    3,
                    [new DonationLeaderboardEntryViewModel(1, Guid.NewGuid(), "Phạm Hảo Tâm", 250_000, 3, "Ủng hộ", FixedNow)]),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<Leaderboard> cut = ctx.RenderComponent<Leaderboard>();
        cut.Markup.Should().Contain("Trần Minh");
        cut.Markup.Should().Contain("12 câu");

        await cut.FindAll("button.tab-btn")[1].ClickAsync(new MouseEventArgs());
        cut.Markup.Should().Contain("Phạm Hảo Tâm");
        cut.Markup.Should().Contain("250,000 đ");
        cut.Markup.Should().Contain("3 lượt");
    }

    [Fact]
    public void QuestionToolsDrawer_ShouldAllowUpTo100AndShowTopicDropdownAndPatterns()
    {
        using var ctx = new TestContext();

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetQuestionCatalogAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<QuestionCatalogViewModel>.Success(
                new QuestionCatalogViewModel(
                    [
                        new ErrorPatternCatalogViewModel("THIRD_PERSON_S_MISSING", "Quên -s/-es", "Missing -s", "Desc", "Hòa hợp", "Grammar", 2),
                        new ErrorPatternCatalogViewModel("ARTICLE_MISSING", "Thiếu mạo từ", "Missing article", "Desc", "Mạo từ", "Grammar", 2)
                    ],
                    [
                        new TopicOptionViewModel("Technology & IT", "Công nghệ & CNTT", "Technology & IT")
                    ]),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<QuestionToolsDrawer> cut = ctx.RenderComponent<QuestionToolsDrawer>(p => p
            .Add(x => x.IsOpen, true)
            .Add(x => x.Mode, "ai"));

        cut.Find("#qt-count").GetAttribute("max").Should().Be("100");
        cut.Find("select#qt-topic").TextContent.Should().Contain("Công nghệ & CNTT");
        cut.Markup.Should().Contain("ARTICLE_MISSING");
    }
}
