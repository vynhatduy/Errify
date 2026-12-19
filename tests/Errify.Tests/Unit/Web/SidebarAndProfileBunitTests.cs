using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Errify.Web.Components.Layout;
using Errify.Web.Components.Pages;
using Errify.Web.Components.Shared;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using Errify.Web.Services.Auth;
using Errify.Web.Services.Notifications;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class SidebarAndProfileBunitTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NavMenu_WhenExpanded_ShouldRenderIconsAndLabels_AndWhenCollapsed_ShouldRenderOnlyIcons()
    {
        using var ctx = new TestContext();
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("learner@errify.vn");

        IRenderedComponent<NavMenu> expanded = ctx.RenderComponent<NavMenu>(parameters => parameters
            .Add(p => p.IsCollapsed, false));

        expanded.FindAll(".nav-icon").Count.Should().BeGreaterThanOrEqualTo(7);
        expanded.FindAll(".nav-label").Count.Should().Be(expanded.FindAll(".nav-icon").Count);
        expanded.Markup.Should().Contain("Các thẻ của tôi");

        IRenderedComponent<NavMenu> collapsed = ctx.RenderComponent<NavMenu>(parameters => parameters
            .Add(p => p.IsCollapsed, true));

        collapsed.FindAll(".nav-icon").Count.Should().BeGreaterThanOrEqualTo(7);
        collapsed.FindAll(".nav-label").Should().BeEmpty();
    }

    [Fact]
    public async Task UserAccountMenu_ShouldHideEmailOnTrigger_OpenDropdownWithEmailProfileAndLogout_AndCloseOnEscape()
    {
        using var ctx = new TestContext();
        bool logoutInvoked = false;

        IRenderedComponent<UserAccountMenu> cut = ctx.RenderComponent<UserAccountMenu>(parameters => parameters
            .Add(p => p.Email, "member@errify.vn")
            .Add(p => p.IsAdmin, false)
            .Add(p => p.OnLogout, EventCallback.Factory.Create(this, () => logoutInvoked = true)));

        // Email must not appear before clicking the user icon button
        cut.Markup.Should().NotContain("member@errify.vn");
        cut.FindAll(".user-menu-dropdown").Should().BeEmpty();

        // Click trigger -> dropdown shows email, Hồ sơ, Đăng xuất
        await cut.Find(".user-menu-trigger").ClickAsync(new MouseEventArgs());
        cut.Find(".user-menu-email").TextContent.Trim().Should().Be("member@errify.vn");
        cut.Markup.Should().Contain("Hồ sơ");
        cut.Markup.Should().Contain("Đăng xuất");

        // Escape closes dropdown
        await cut.Find(".user-menu-wrapper").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });
        cut.FindAll(".user-menu-dropdown").Should().BeEmpty();

        // Reopen and click Hồ sơ -> navigates to /profile
        await cut.Find(".user-menu-trigger").ClickAsync(new MouseEventArgs());
        await cut.FindAll(".user-menu-item")[0].ClickAsync(new MouseEventArgs());
        ctx.Services.GetRequiredService<NavigationManager>().Uri.Should().EndWith("/profile");

        // Reopen and click Đăng xuất -> invokes OnLogout callback
        await cut.Find(".user-menu-trigger").ClickAsync(new MouseEventArgs());
        await cut.Find(".user-menu-item-danger").ClickAsync(new MouseEventArgs());
        logoutInvoked.Should().BeTrue();
    }

    [Fact]
    public async Task UserSearchBar_ShouldQueryUsersAndNavigateToSelectedProfile()
    {
        using var ctx = new TestContext();
        Guid targetId = Guid.NewGuid();
        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.SearchUsersAsync("alice", 8, Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<UserDirectoryItemViewModel>>.Success(
                [new UserDirectoryItemViewModel(targetId, "alice", "al***@errify.vn", "Learner", FixedNow)],
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<UserSearchBar> cut = ctx.RenderComponent<UserSearchBar>();
        await cut.Find(".user-search-input").InputAsync(new ChangeEventArgs { Value = "alice" });

        cut.WaitForAssertion(() =>
        {
            cut.FindAll(".search-result-item").Should().ContainSingle();
            cut.Find(".result-name").TextContent.Trim().Should().Be("alice");
        }, TimeSpan.FromSeconds(3));

        await cut.Find(".search-result-item").ClickAsync(new MouseEventArgs());
        ctx.Services.GetRequiredService<NavigationManager>().Uri.Should().EndWith($"/profile/{targetId}");
    }

    [Fact]
    public async Task ProfilePage_WhenOwnProfile_ShouldRenderStatsAndSaveSettingsAndPrivacy()
    {
        using var ctx = new TestContext();
        Guid userId = Guid.NewGuid();
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("minh@errify.vn");
        auth.SetClaims(new Claim("sub", userId.ToString()));

        UserProfileViewModel profile = new(
            userId,
            new UserSettingsViewModel("vi", "vi", 1, 1, "Asia/Ho_Chi_Minh"),
            FixedNow,
            new UserPrivacySettingsViewModel(false, false, false, false));

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetAccountInfoAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<UserAccountInfoViewModel>.Success(
                new UserAccountInfoViewModel(userId, "minh@errify.vn", "minh", "Học mỗi ngày", null, "Learner", true, FixedNow), 200));
        apiClient.GetMeAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<UserProfileViewModel>.Success(profile, 200));
        apiClient.GetGamificationProfileAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<GamificationProfileViewModel>.Success(
                new GamificationProfileViewModel(userId, 240, 5, 12, FixedNow), 200));
        apiClient.GetMyErrorAnalysisAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<UserErrorSummaryViewModel>>.Success([], 200));
        apiClient.UpdateMySettingsAsync(Arg.Any<UpdateUserSettingsRequest>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<UserProfileViewModel>.Success(profile, 200));
        apiClient.UpdateMyPrivacyAsync(Arg.Any<UpdateUserPrivacyRequest>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<UserProfileViewModel>.Success(
                profile with { PrivacySettings = new UserPrivacySettingsViewModel(true, true, false, true) }, 200));
        apiClient.ExportMyDataAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<UserDataExportViewModel>.Success(
                new UserDataExportViewModel("errify-export.json", "{\"schemaVersion\":\"1.0\"}"), 200));

        ctx.Services.AddSingleton(apiClient);
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        IRenderedComponent<Profile> cut = ctx.RenderComponent<Profile>();

        cut.Find("#profile-heading").TextContent.Trim().Should().Be("minh");
        cut.Markup.Should().Contain("240");
        cut.Markup.Should().Contain("Cấp 3");
        cut.Markup.Should().Contain("Xuất dữ liệu");

        // Trigger export data button on hero
        await cut.Find(".hero-right button").ClickAsync(new MouseEventArgs());
        await apiClient.Received(1).ExportMyDataAsync(Arg.Any<CancellationToken>());

        // Switch to Settings tab and save
        await cut.FindAll(".profile-tab")[1].ClickAsync(new MouseEventArgs());
        await cut.Find(".form-footer button").ClickAsync(new MouseEventArgs());
        await apiClient.Received(1).UpdateMySettingsAsync(Arg.Any<UpdateUserSettingsRequest>(), Arg.Any<CancellationToken>());

        // Switch to Privacy tab and save
        await cut.FindAll(".profile-tab")[2].ClickAsync(new MouseEventArgs());
        await cut.Find(".form-footer button").ClickAsync(new MouseEventArgs());
        await apiClient.Received(1).UpdateMyPrivacyAsync(Arg.Any<UpdateUserPrivacyRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ProfilePage_WhenViewingPrivateOtherUser_ShouldDisplayPrivateState()
    {
        using var ctx = new TestContext();
        ctx.AddTestAuthorization();
        Guid otherId = Guid.NewGuid();

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetPublicUserProfileAsync(otherId, Arg.Any<CancellationToken>())
            .Returns(ApiResult<PublicUserProfileViewModel>.Success(
                new PublicUserProfileViewModel(
                    otherId,
                    "hiddenuser",
                    "hi***@errify.vn",
                    "Learner",
                    FixedNow,
                    IsOwnProfile: false,
                    IsPrivate: true,
                    ShowFavoriteMistakes: false,
                    ShowTitles: false,
                    TotalXp: 0,
                    CurrentStreak: 0,
                    HighestStreak: 0,
                    LastActiveDateUtc: null,
                    TopErrors: []),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<Profile> cut = ctx.RenderComponent<Profile>(parameters => parameters
            .Add(p => p.UserId, otherId));

        cut.Find("#profile-heading").TextContent.Trim().Should().Be("hiddenuser");
        cut.Markup.Should().Contain("Hồ sơ đang ở chế độ riêng tư");
    }

    [Fact]
    public async Task MyCardsPage_ShouldDisplayCategoriesDescriptionsDatesAndRecipientNumbers()
    {
        using var ctx = new TestContext();
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("collector@errify.vn");

        var cards = new MyCardsCollectionViewModel(
            OwnedCount: 2,
            TotalCount: 3,
            Cards:
            [
                new UserCardItemViewModel(
                    Guid.NewGuid(),
                    "VOCAB_FIRST_STEP",
                    "Khởi Đầu Từ Vựng",
                    "Mở rộng vốn từ tiếng Anh mỗi ngày.",
                    Category: 1,
                    Rarity: 1,
                    IconKey: "book",
                    IsOwned: true,
                    Quantity: 1,
                    AwardedAtUtc: FixedNow,
                    LastAwardedAtUtc: FixedNow,
                    RecipientNumber: 2,
                    TotalIssuedCount: 15,
                    UnlockHint: "Tự động mở khóa"),
                new UserCardItemViewModel(
                    Guid.NewGuid(),
                    "GRAMMAR_GUARDIAN",
                    "Người Gác Đền Ngữ Pháp",
                    "Làm chủ cấu trúc câu tiếng Anh.",
                    Category: 2,
                    Rarity: 2,
                    IconKey: "layers",
                    IsOwned: true,
                    Quantity: 1,
                    AwardedAtUtc: FixedNow,
                    LastAwardedAtUtc: FixedNow,
                    RecipientNumber: 1000,
                    TotalIssuedCount: 1000,
                    UnlockHint: "Đạt 200 XP"),
                new UserCardItemViewModel(
                    Guid.NewGuid(),
                    "STREAK_LEGEND_30",
                    "Huyền Thoại 30 Ngày",
                    "Duy trì chuỗi 30 ngày liên tiếp.",
                    Category: 4,
                    Rarity: 4,
                    IconKey: "flame",
                    IsOwned: false,
                    Quantity: 0,
                    AwardedAtUtc: null,
                    LastAwardedAtUtc: null,
                    RecipientNumber: null,
                    TotalIssuedCount: 12,
                    UnlockHint: "Đạt chuỗi học 30 ngày")
            ]);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetMyCardsAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<MyCardsCollectionViewModel>.Success(cards, 200));

        ctx.Services.AddSingleton(apiClient);
        ctx.Services.AddSingleton(TimeProvider.System);

        IRenderedComponent<MyCards> cut = ctx.RenderComponent<MyCards>();

        cut.Markup.Should().Contain("Khởi Đầu Từ Vựng");
        cut.Markup.Should().Contain("Người Gác Đền Ngữ Pháp");
        cut.Markup.Should().Contain("Người nhận thứ");
        cut.Markup.Should().Contain("1.000");

        // Filter to Thẻ Ngữ pháp (category 2)
        await cut.FindAll(".filter-pill")[2].ClickAsync(new MouseEventArgs());
        cut.FindAll(".collectible-card").Should().ContainSingle();
        cut.Markup.Should().Contain("Người Gác Đền Ngữ Pháp");
    }

    [Fact]
    public async Task AccountSettingsPage_ShouldUpdatePersonalInfoAndChangePassword()
    {
        using var ctx = new TestContext();
        Guid userId = Guid.NewGuid();
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("learner@errify.vn");

        var initial = new UserAccountInfoViewModel(userId, "learner@errify.vn", "learner", null, null, "Learner", true, FixedNow);
        var updated = initial with { DisplayName = "Minh Khôi", Bio = "Luyện ngữ pháp" };

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetAccountInfoAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<UserAccountInfoViewModel>.Success(initial, 200));
        apiClient.UpdateAccountInfoAsync(Arg.Any<UpdateAccountInfoRequest>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<UserAccountInfoViewModel>.Success(updated, 200));
        apiClient.ChangePasswordAsync(Arg.Any<ChangePasswordRequest>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult.Success(200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<AccountSettings> cut = ctx.RenderComponent<AccountSettings>();

        cut.Find("#account-display-name").Change("Minh Khôi");
        cut.Find("#account-bio").Change("Luyện ngữ pháp");
        await cut.FindAll(".form-actions button")[0].ClickAsync(new MouseEventArgs());
        await apiClient.Received(1).UpdateAccountInfoAsync(Arg.Any<UpdateAccountInfoRequest>(), Arg.Any<CancellationToken>());

        cut.Find("#current-password").Change("OldPass123!");
        cut.Find("#new-password").Change("NewPass456!");
        cut.Find("#confirm-password").Change("NewPass456!");
        await cut.FindAll(".form-actions button")[1].ClickAsync(new MouseEventArgs());
        await apiClient.Received(1).ChangePasswordAsync(Arg.Any<ChangePasswordRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void MainLayout_WhenNavigatingToAdmin_ShouldHideMainSidebar_AndRestoreWhenLeavingAdmin()
    {
        using var ctx = new TestContext();
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("admin@errify.vn");
        auth.SetRoles("Admin");

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetNotificationsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<NotificationViewModel>>.Success([], 200));

        INotificationHubClient hubClient = Substitute.For<INotificationHubClient>();

        ctx.Services.AddSingleton(apiClient);
        ctx.Services.AddSingleton(new AuthCookieStore());
        ctx.Services.AddSingleton(sp => new CookieAuthenticationStateProvider(
            sp.GetRequiredService<IErrifyApiClient>(),
            sp.GetRequiredService<AuthCookieStore>()));
        ctx.Services.AddSingleton(hubClient);
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        NavigationManager nav = ctx.Services.GetRequiredService<NavigationManager>();
        IRenderedComponent<MainLayout> cut = ctx.RenderComponent<MainLayout>();

        // On home route -> main sidebar is visible
        cut.FindAll("aside.app-sidebar").Should().ContainSingle();
        cut.FindAll(".topbar-brand").Should().BeEmpty();

        // Navigate to /admin -> main sidebar is hidden, compact brand link appears in topbar
        nav.NavigateTo("/admin");
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("aside.app-sidebar").Should().BeEmpty();
            cut.FindAll(".topbar-brand").Should().ContainSingle();
        }, TimeSpan.FromSeconds(2));

        // Leave /admin -> main sidebar is restored
        nav.NavigateTo("/cards");
        cut.WaitForAssertion(() =>
        {
            cut.FindAll("aside.app-sidebar").Should().ContainSingle();
        }, TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void ContributePage_ErrorPatternSelect_ShouldDisplayOnlyVietnameseNamesWithoutInternalCodes()
    {
        using var ctx = new TestContext();
        TestAuthorizationContext auth = ctx.AddTestAuthorization();
        auth.SetAuthorized("learner@errify.vn");

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetQuestionCatalogAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<QuestionCatalogViewModel>.Success(
                new QuestionCatalogViewModel(
                    ErrorPatterns:
                    [
                        new ErrorPatternCatalogViewModel("FOR_SINCE_CONFUSION", "Nhầm lẫn giữa for và since", "For vs. Since", "", "Giới từ", "Grammar", 2),
                        new ErrorPatternCatalogViewModel("ARTICLE_MISSING", "Thiếu mạo từ a / an / the", "Missing Article", "", "Mạo từ", "Grammar", 1)
                    ],
                    Topics: []),
                200));
        apiClient.GetMyContributedQuestionsAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<AdminQuestionViewModel>>.Success([], 200));

        ctx.Services.AddSingleton(apiClient);
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        IRenderedComponent<Contribute> cut = ctx.RenderComponent<Contribute>();

        AngleSharp.Dom.IElement forSinceOption = cut.Find("#c-pattern option[value='FOR_SINCE_CONFUSION']");
        forSinceOption.TextContent.Trim().Should().Be("Nhầm lẫn giữa for và since");
        forSinceOption.TextContent.Should().NotContain("FOR_SINCE_CONFUSION");
    }
}
