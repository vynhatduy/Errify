using Bunit;
using Errify.Web.Components.Admin;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class AdminSampleSeedBunitTests : TestContext
{
    [Fact]
    public void AdminQuestionsSection_WhenNotImported_ShouldEnableButton_OpenConfirm_AndCallImportOnce()
    {
        IErrifyApiClient api = Substitute.For<IErrifyApiClient>();
        api.SearchAdminQuestionsAsync(
                Arg.Any<string?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<string?>(),
                Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<int>(),
                Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<AdminQuestionsPageViewModel>.Success(
                new AdminQuestionsPageViewModel([], 0, 0), 200));

        var importedAt = new DateTimeOffset(2026, 11, 28, 13, 0, 0, TimeSpan.Zero);
        api.GetSampleSeedStatusAsync(Arg.Any<CancellationToken>())
            .Returns(
                ApiResult<SampleSeedStatusViewModel>.Success(
                    new SampleSeedStatusViewModel(false, null, null, 0, 11400), 200),
                ApiResult<SampleSeedStatusViewModel>.Success(
                    new SampleSeedStatusViewModel(true, importedAt, "admin@errify.local", 11400, 11400), 200));

        api.ImportSampleQuestionsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<ImportSampleQuestionsResultViewModel>.Success(
                new ImportSampleQuestionsResultViewModel(11400, 0, importedAt), 200));

        Services.AddSingleton(api);

        IRenderedComponent<AdminQuestionsSection> cut = RenderComponent<AdminQuestionsSection>();

        var importBtn = cut.Find("[data-testid='btn-import-sample-seed']");
        importBtn.HasAttribute("disabled").Should().BeFalse();
        importBtn.TextContent.Should().Contain("Nhập dữ liệu mẫu");

        // Open confirmation modal
        importBtn.Click();
        var confirmBtn = cut.Find("[data-testid='btn-confirm-sample-seed']");
        confirmBtn.Click();

        api.Received(1).ImportSampleQuestionsAsync(Arg.Any<CancellationToken>());

        // After import, button is disabled and metadata is shown
        var disabledBtn = cut.Find("[data-testid='btn-import-sample-seed']");
        disabledBtn.HasAttribute("disabled").Should().BeTrue();
        disabledBtn.TextContent.Should().Contain("Đã nhập dữ liệu mẫu");
        cut.Find("[data-testid='sample-seed-meta']").TextContent.Should().Contain("admin@errify.local");
    }

    [Fact]
    public void AdminQuestionsSection_WhenAlreadyImported_ShouldDisableButton_AndIncludeSampleSeedFilter()
    {
        IErrifyApiClient api = Substitute.For<IErrifyApiClient>();
        api.SearchAdminQuestionsAsync(
                Arg.Any<string?>(), Arg.Any<int?>(), Arg.Any<int?>(), Arg.Any<string?>(),
                Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<int>(),
                Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<AdminQuestionsPageViewModel>.Success(
                new AdminQuestionsPageViewModel([], 0, 0), 200));

        api.GetSampleSeedStatusAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<SampleSeedStatusViewModel>.Success(
                new SampleSeedStatusViewModel(
                    true,
                    new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero),
                    "admin@errify.local",
                    11400,
                    11400), 200));

        Services.AddSingleton(api);

        IRenderedComponent<AdminQuestionsSection> cut = RenderComponent<AdminQuestionsSection>();

        var importBtn = cut.Find("[data-testid='btn-import-sample-seed']");
        importBtn.HasAttribute("disabled").Should().BeTrue();
        importBtn.TextContent.Should().Contain("Đã nhập dữ liệu mẫu");
        cut.Markup.Should().Contain("Dữ liệu mẫu");
    }
}
