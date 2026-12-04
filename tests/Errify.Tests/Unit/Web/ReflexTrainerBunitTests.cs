using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Errify.Web.Components.Pages;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class ReflexTrainerBunitTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ReflexTrainer_RendersOnlySingleActiveCard_WithProgress_AndWrongThenRightUnlocksNext_ThenShowsSummary()
    {
        using var ctx = new TestContext();
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("learner@errify.vn");
        auth.SetClaims(new Claim(ClaimTypes.Email, "learner@errify.vn"));

        Guid sessionId = Guid.NewGuid();
        Guid q1 = Guid.NewGuid();
        Guid q2 = Guid.NewGuid();

        var item1 = new ReflexItemViewModel(q1, "I ______ (walk) <yesterday>", "A1", "yesterday", 0, 0, false, [], "BlockedPast", "walk");
        var item2 = new ReflexItemViewModel(q2, "He ______ (go) <yesterday>", "A1", "yesterday", 1, 0, false, [], "Mixed", "go");
        var review1 = new ReflexItemViewModel(q1, "I ______ (walk) <yesterday>", "A1", "yesterday", 2, 0, false, [], "Review", "walk", IsReviewItem: true);

        var session = new ReflexSessionViewModel(
            sessionId,
            "Active",
            2,
            0,
            FixedNow,
            null,
            [new ReflexClusterViewModel(0, "yesterday", [item1, item2])],
            [item1, item2]);

        var summary = new ReflexSessionSummaryViewModel(
            1,
            1,
            1.45,
            [new ReflexWrongQuestionSummaryViewModel(q1, "I ______ (walk) <yesterday>", "walk", "yesterday", "walked", "yesterday → V-ed")]);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.StartReflexSessionAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<ReflexSessionViewModel>.Success(session, 201));

        apiClient.SubmitReflexAttemptAsync(sessionId, q1, "walk", null, Arg.Any<CancellationToken>(), Arg.Any<int?>())
            .Returns(ApiResult<ReflexAttemptResultViewModel>.Success(
                new ReflexAttemptResultViewModel(q1, false, true, false, false, "walked", "yesterday → V-ed", 3, 0, review1),
                200));

        apiClient.SubmitReflexAttemptAsync(sessionId, q1, "walked", null, Arg.Any<CancellationToken>(), Arg.Any<int?>())
            .Returns(
                ApiResult<ReflexAttemptResultViewModel>.Success(
                    new ReflexAttemptResultViewModel(q1, true, false, true, false, "walked", "yesterday → V-ed", 3, 1),
                    200),
                ApiResult<ReflexAttemptResultViewModel>.Success(
                    new ReflexAttemptResultViewModel(q1, true, true, true, true, "walked", "yesterday → V-ed", 3, 3, null, summary),
                    200));

        apiClient.SubmitReflexAttemptAsync(sessionId, q2, "went", null, Arg.Any<CancellationToken>(), Arg.Any<int?>())
            .Returns(ApiResult<ReflexAttemptResultViewModel>.Success(
                new ReflexAttemptResultViewModel(q2, true, true, true, false, "went", "yesterday → go → went", 3, 2),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<ReflexTrainer> cut = ctx.RenderComponent<ReflexTrainer>();

        // Single-card sequential flow: ONLY q1 is rendered; q2 is NOT in the DOM
        cut.FindAll(".reflex-single-card").Should().HaveCount(1);
        cut.Find(".reflex-progress-bar").TextContent.Should().Contain("Câu 1 / 2");
        cut.Markup.Should().Contain("(walk)");
        cut.Markup.Should().Contain("&lt;yesterday&gt;");
        cut.FindAll($"#reflex-input-{q1}").Should().HaveCount(1);
        cut.FindAll($"#reflex-input-{q2}").Should().BeEmpty();

        // Wrong attempt via Enter -> stays on q1, shows rule + correct answer, requires typing correct answer
        cut.Find($"#reflex-input-{q1}").Input("walk");
        await cut.Find($"#reflex-input-{q1}").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        cut.Find(".reflex-inline-correction").TextContent.Should().Contain("walked");
        cut.Find(".reflex-inline-correction").TextContent.Should().Contain("yesterday → V-ed");
        cut.FindAll($"#reflex-input-{q1}").Should().HaveCount(1);
        cut.FindAll($"#reflex-input-{q2}").Should().BeEmpty();

        // Type correct answer -> advances to q2 (Câu 2 / 3 because review1 was appended)
        cut.Find($"#reflex-input-{q1}").Input("walked");
        await cut.Find($"#reflex-input-{q1}").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        cut.Find(".reflex-progress-bar").TextContent.Should().Contain("Câu 2 / 3");
        cut.FindAll($"#reflex-input-{q2}").Should().HaveCount(1);
        cut.FindAll($"#reflex-input-{q1}").Should().BeEmpty();

        // Answer q2 -> advances to review q1 (Câu 3 / 3)
        cut.Find($"#reflex-input-{q2}").Input("went");
        await cut.Find($"#reflex-input-{q2}").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        cut.Find(".reflex-progress-bar").TextContent.Should().Contain("Câu 3 / 3");
        cut.FindAll($"#reflex-input-{q1}").Should().HaveCount(1);

        // Answer review q1 -> completes session and displays summary card
        cut.Find($"#reflex-input-{q1}").Input("walked");
        await cut.Find($"#reflex-input-{q1}").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        cut.Find(".reflex-summary-card").TextContent.Should().Contain("1 / 1");
        cut.Find(".reflex-summary-card").TextContent.Should().Contain("1.45");
        cut.Find(".reflex-summary-card").TextContent.Should().Contain("walked");
    }
}
