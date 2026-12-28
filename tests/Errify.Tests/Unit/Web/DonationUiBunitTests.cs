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
public sealed class DonationUiBunitTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 11, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AdminDonationSettingsSection_ShouldLoadAndSaveSettings()
    {
        using var ctx = new TestContext();

        var initial = new DonationSettingsViewModel(
            false,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            string.Empty,
            null);

        var updated = new DonationSettingsViewModel(
            true,
            "Vietcombank",
            "0123456789",
            "NGUYEN VAN A",
            "https://img.vietqr.io/image/VCB-0123456789-compact.png",
            "Ung ho Errify",
            FixedNow);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetAdminDonationSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<DonationSettingsViewModel>.Success(initial, 200));
        apiClient.UpdateAdminDonationSettingsAsync(Arg.Any<UpdateDonationSettingsRequest>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<DonationSettingsViewModel>.Success(updated, 200));

        ctx.Services.AddSingleton(apiClient);

        string? successMessage = null;
        IRenderedComponent<AdminDonationSettingsSection> cut = ctx.RenderComponent<AdminDonationSettingsSection>(
            parameters => parameters.Add(p => p.OnNotifySuccess, msg => successMessage = msg));

        await cut.Find("#donation-enabled").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = true });
        await cut.Find("#donation-bank-name").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "Vietcombank" });
        await cut.Find("#donation-account-number").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "0123456789" });
        await cut.Find("#donation-account-holder").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "NGUYEN VAN A" });
        await cut.Find("#donation-qr-url").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "https://img.vietqr.io/image/VCB-0123456789-compact.png" });
        await cut.Find("button.errify-btn-primary").ClickAsync(new MouseEventArgs());

        await apiClient.Received(1).UpdateAdminDonationSettingsAsync(
            Arg.Is<UpdateDonationSettingsRequest>(r =>
                r.IsEnabled &&
                r.BankName == "Vietcombank" &&
                r.AccountNumber == "0123456789"),
            Arg.Any<CancellationToken>());

        successMessage.Should().Contain("Vietcombank");
        cut.Markup.Should().Contain("0123456789");
    }

    [Fact]
    public void NavMenu_ShouldContainDonateLink()
    {
        using var ctx = new TestContext();
        ctx.AddTestAuthorization();

        IRenderedComponent<NavMenu> cut = ctx.RenderComponent<NavMenu>();

        cut.Find("a[href='/donate']").TextContent.Should().Contain("Ủng hộ");
    }

    [Fact]
    public void DonatePage_WhenEnabled_ShouldDisplayBankAccountAndQr()
    {
        using var ctx = new TestContext();

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetMyCardsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<MyCardsCollectionViewModel>.Success(
                new MyCardsCollectionViewModel(0, 0, [], 0),
                200));
        apiClient.GetTodayDailyReviewAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<DailyReviewQueueViewModel>.Failure(404, new ApiProblemDetails { Status = 404 }));
        apiClient.GetTodayPracticeSummaryAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<TodayPracticeSummaryViewModel>.Success(new TodayPracticeSummaryViewModel(0, 0, 0, 0), 200));
        apiClient.GetPublicDonationSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<DonationSettingsViewModel>.Success(
                new DonationSettingsViewModel(
                    true,
                    "MB Bank",
                    "88889999",
                    "ERRIFY TEAM",
                    "https://img.vietqr.io/image/MB-88889999-compact.png",
                    "Cam on ban da ung ho!",
                    FixedNow),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<Donate> cut = ctx.RenderComponent<Donate>();

        cut.Markup.Should().Contain("MB Bank");
        cut.Markup.Should().Contain("88889999");
        cut.Markup.Should().Contain("ERRIFY TEAM");
        cut.Find("img.donation-qr-img").GetAttribute("src").Should().Be("https://img.vietqr.io/image/MB-88889999-compact.png");
    }

    [Fact]
    public async Task HomePage_WhenDonationEnabled_ShouldShowDonateButtonNextToPracticeAndOpenModal()
    {
        using var ctx = new TestContext();
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("learner@errify.test");
        auth.SetClaims(new Claim("sub", Guid.NewGuid().ToString()));

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetGamificationProfileAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<GamificationProfileViewModel>.Success(
                new GamificationProfileViewModel(Guid.NewGuid(), 150, 3, 5, FixedNow),
                200));
        apiClient.GetMyErrorAnalysisAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<UserErrorSummaryViewModel>>.Success([], 200));
        apiClient.GetMyCardsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<MyCardsCollectionViewModel>.Success(
                new MyCardsCollectionViewModel(0, 0, [], 0),
                200));
        apiClient.GetTodayDailyReviewAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<DailyReviewQueueViewModel>.Failure(404, new ApiProblemDetails { Status = 404 }));
        apiClient.GetTodayPracticeSummaryAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<TodayPracticeSummaryViewModel>.Success(new TodayPracticeSummaryViewModel(0, 0, 0, 0), 200));
        apiClient.GetPublicDonationSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<DonationSettingsViewModel>.Success(
                new DonationSettingsViewModel(
                    true,
                    "Techcombank",
                    "1903000111222",
                    "ERRIFY",
                    "https://img.vietqr.io/image/TCB-1903000111222-compact.png",
                    "Ung ho du an",
                    FixedNow),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<Home> cut = ctx.RenderComponent<Home>();

        AngleSharp.Dom.IElement donateBtn = cut.Find(".hero-actions button.errify-btn-donate");
        donateBtn.TextContent.Should().Contain("Ủng hộ");

        await donateBtn.ClickAsync(new MouseEventArgs());

        cut.Find(".donation-modal-dialog").TextContent.Should().Contain("Techcombank");
        cut.Find(".donation-modal-dialog").TextContent.Should().Contain("1903000111222");
    }
}
