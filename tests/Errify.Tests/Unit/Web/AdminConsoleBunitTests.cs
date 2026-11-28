using Bunit;
using Errify.Web.Components.Admin;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class AdminConsoleBunitTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AdminQuestionsSection_ShouldRenderTable_OpenDrawerOnRowClick_AndConfirmDeleteFromActionColumn()
    {
        using var ctx = new TestContext();

        Guid qId = Guid.NewGuid();
        var sample = new AdminQuestionViewModel(
            qId,
            "She ___ to work every morning.",
            2,
            "Chia động từ ngôi thứ 3 số ít.",
            1,
            [
                new AdminAnswerOptionViewModel(Guid.NewGuid(), "walks", true, 0),
                new AdminAnswerOptionViewModel(Guid.NewGuid(), "walk", false, 1)
            ],
            ["THIRD_PERSON_S_MISSING"],
            "ext-q-1",
            FixedNow,
            FixedNow);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.SearchAdminQuestionsAsync(
                Arg.Any<string?>(),
                Arg.Any<int?>(),
                Arg.Any<int?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>())
            .Returns(ApiResult<AdminQuestionsPageViewModel>.Success(
                new AdminQuestionsPageViewModel([sample], 1, 1),
                200));

        apiClient.DeleteAdminQuestionAsync(qId, Arg.Any<CancellationToken>())
            .Returns(ApiResult.Success(204));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<AdminQuestionsSection> cut = ctx.RenderComponent<AdminQuestionsSection>();

        cut.Find("table.admin-data-table").TextContent.Should().Contain("She ___ to work every morning.");
        cut.Find("th.col-action-head").TextContent.Trim().Should().Be("Action");

        // Click row -> opens edit drawer
        await cut.Find("tbody tr.clickable-row").ClickAsync(new MouseEventArgs());
        cut.Find("#question-drawer-title").TextContent.Should().Contain("Chi tiết câu hỏi");

        // Close drawer
        await cut.Find(".drawer-close-btn").ClickAsync(new MouseEventArgs());
        cut.FindAll("#question-drawer-title").Should().BeEmpty();

        // Click Delete in Action column -> opens confirm modal without opening drawer
        await cut.Find("td.col-action button.action-btn-danger").ClickAsync(new MouseEventArgs());
        cut.Find("#confirm-delete-title").TextContent.Should().Contain("Xác nhận xóa câu hỏi");

        // Confirm delete -> calls API
        await cut.Find(".admin-modal-footer button.errify-btn-danger").ClickAsync(new MouseEventArgs());
        await apiClient.Received(1).DeleteAdminQuestionAsync(qId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AdminUsersSection_ShouldRenderTable_ProtectSelfActions_AndOpenUserDrawerOnRowClick()
    {
        using var ctx = new TestContext();

        Guid selfId = Guid.NewGuid();
        Guid learnerId = Guid.NewGuid();

        var selfAdmin = new AdminUserViewModel(selfId, "admin@errify.vn", "Admin", true, 0, false, null, FixedNow);
        var learner = new AdminUserViewModel(learnerId, "learner@errify.vn", "Learner", false, 0, false, null, FixedNow);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.SearchAdminUsersAsync(
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<bool?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(ApiResult<AdminUsersPageViewModel>.Success(
                new AdminUsersPageViewModel([selfAdmin, learner], 2, 1, 1, 0, 2),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<AdminUsersSection> cut = ctx.RenderComponent<AdminUsersSection>(
            parameters => parameters.Add(p => p.CurrentUserId, selfId));

        var rows = cut.FindAll("tbody tr.clickable-row");
        rows.Should().HaveCount(2);

        // Self row action buttons must be disabled
        var selfDeleteBtn = rows[0].QuerySelector("button.action-btn-danger");
        selfDeleteBtn.Should().NotBeNull();
        selfDeleteBtn!.HasAttribute("disabled").Should().BeTrue();

        // Click learner row -> opens UserEditorDrawer
        await rows[1].ClickAsync(new MouseEventArgs());
        cut.Find("#user-drawer-title").TextContent.Should().Contain("learner@errify.vn");
    }
}
