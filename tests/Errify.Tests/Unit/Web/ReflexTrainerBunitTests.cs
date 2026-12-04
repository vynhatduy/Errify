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
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 4, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task ReflexTrainer_OnWrongEnter_ShowsInlineCorrectionAndKeepsNextLocked_ThenCorrectUnlocksNext()
    {
        using var ctx = new TestContext();
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("learner@errify.vn");
        auth.SetClaims(new Claim(ClaimTypes.Email, "learner@errify.vn"));

        Guid sessionId = Guid.NewGuid();
        Guid q1 = Guid.NewGuid();
        Guid q2 = Guid.NewGuid();

        var session = new ReflexSessionViewModel(
            sessionId,
            "Active",
            2,
            0,
            FixedNow,
            null,
            [
                new ReflexClusterViewModel(
                    0,
                    "yesterday",
                    [
                        new ReflexItemViewModel(q1, "I ___ (walk) <yesterday>", "A1", "yesterday", 0, 0, false, []),
                        new ReflexItemViewModel(q2, "She ___ (cook) <yesterday>", "A1", "yesterday", 1, 0, false, [])
                    ])
            ]);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.StartReflexSessionAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<ReflexSessionViewModel>.Success(session, 201));

        apiClient.SubmitReflexAttemptAsync(sessionId, q1, "walk", null, Arg.Any<CancellationToken>())
            .Returns(ApiResult<ReflexAttemptResultViewModel>.Success(
                new ReflexAttemptResultViewModel(q1, false, true, false, false, "walked", "Dấu hiệu <yesterday> dùng quá khứ đơn."),
                200));

        apiClient.SubmitReflexAttemptAsync(sessionId, q1, "walked", null, Arg.Any<CancellationToken>())
            .Returns(ApiResult<ReflexAttemptResultViewModel>.Success(
                new ReflexAttemptResultViewModel(q1, true, false, true, false, "walked", "Dấu hiệu <yesterday> dùng quá khứ đơn."),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<ReflexTrainer> cut = ctx.RenderComponent<ReflexTrainer>();

        cut.Markup.Should().Contain("&lt;yesterday&gt;");
        cut.Find($"#reflex-input-{q1}").HasAttribute("disabled").Should().BeFalse();
        cut.Find($"#reflex-input-{q2}").HasAttribute("disabled").Should().BeTrue();

        // Wrong attempt via Enter
        cut.Find($"#reflex-input-{q1}").Input("walk");
        await cut.Find($"#reflex-input-{q1}").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        cut.Find(".reflex-inline-correction").TextContent.Should().Contain("walked");
        cut.Find($"#reflex-input-{q1}").HasAttribute("disabled").Should().BeFalse();
        cut.Find($"#reflex-input-{q2}").HasAttribute("disabled").Should().BeTrue();

        // Correct attempt via Enter -> unlocks q2
        cut.Find($"#reflex-input-{q1}").Input("walked");
        await cut.Find($"#reflex-input-{q1}").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        cut.Find($"#reflex-input-{q1}").HasAttribute("disabled").Should().BeTrue();
        cut.Find($"#reflex-input-{q2}").HasAttribute("disabled").Should().BeFalse();
    }
}
