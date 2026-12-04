using Bunit;
using Errify.Web.Components.Admin;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class AdminReflexSectionBunitTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AdminReflexSection_LoadsList_CreatesQuestion_DownloadsTemplate_AndImportsJson()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        Guid qId = Guid.NewGuid();
        var item = new AdminReflexQuestionViewModel(
            qId,
            "I {0} <yesterday>",
            "walk",
            "walked",
            "yesterday",
            "PastSimple",
            "yesterday → V-ed",
            false,
            null,
            FixedNow,
            FixedNow);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetAdminReflexQuestionsAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<AdminReflexQuestionPageViewModel>.Success(
                new AdminReflexQuestionPageViewModel([item], 1, 1, 20),
                200));

        apiClient.CreateAdminReflexQuestionAsync(Arg.Any<UpsertAdminReflexQuestionRequest>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<AdminReflexQuestionViewModel>.Success(item, 201));

        apiClient.ImportAdminReflexQuestionsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<ImportReflexQuestionsResultViewModel>.Success(
                new ImportReflexQuestionsResultViewModel(2, 0, [new ImportReflexQuestionErrorViewModel(2, "Thiếu placeholder {0}")]),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<AdminReflexSection> cut = ctx.RenderComponent<AdminReflexSection>();

        cut.Markup.Should().Contain("I {0} &lt;yesterday&gt;");
        cut.Markup.Should().Contain("walked");

        // Download JSON template
        await cut.Find("[data-testid='download-reflex-template-btn']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());
        ctx.JSInterop.Invocations.Should().Contain(i => i.Identifier == "errifyFile.downloadText");

        // Import JSON
        cut.Find("[data-testid='reflex-import-textarea']").Input("[{\"sentenceTemplate\":\"She {0} <every day>\",\"baseVerb\":\"cook\",\"correctAnswer\":\"cooks\",\"signalTag\":\"every day\",\"tenseGroup\":\"PresentSimple\",\"ruleVi\":\"every day + She → V-s\"}]");
        await cut.Find("[data-testid='reflex-import-submit-btn']").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        await apiClient.Received(1).ImportAdminReflexQuestionsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        cut.Markup.Should().Contain("Thiếu placeholder {0}");
    }
}
