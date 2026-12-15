using Errify.Analytics.Application.Abstractions;
using Errify.Analytics.Application.Commands.RecordVisit;
using Errify.Analytics.Application.Models;
using Errify.Analytics.Application.Queries.GetAccessTraces;
using Errify.Analytics.Domain.Entities;
using Errify.SharedKernel.Results;
using FluentAssertions;
using NSubstitute;

namespace Errify.Tests.Unit.Analytics;

[Trait("Category", "Unit")]
public sealed class AccessTraceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 15, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task RecordVisit_ShouldSaveAccessTraceWithNormalizedIpAndDeviceInfo()
    {
        AccessTraceLog? captured = null;
        IVisitorStatsRepository repo = Substitute.For<IVisitorStatsRepository>();
        repo.AddAccessTraceAsync(Arg.Do<AccessTraceLog>(t => captured = t), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var handler = new RecordVisitCommandHandler(repo, new FixedTimeProvider(FixedNow));
        Guid visitorId = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        string ua = "Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Mobile/15E148 Safari/604.1";

        Result result = await handler.HandleAsync(new RecordVisitCommand(
            visitorId,
            IsAuthenticated: true,
            UserId: userId,
            UserEmail: "learner@errify.vn",
            IpAddress: "::ffff:198.51.100.88",
            UserAgent: ua,
            Path: "/practice"));

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.VisitorId.Should().Be(visitorId);
        captured.UserId.Should().Be(userId);
        captured.UserEmail.Should().Be("learner@errify.vn");
        captured.IsAuthenticated.Should().BeTrue();
        captured.IpAddress.Should().Be("198.51.100.88");
        captured.Browser.Should().Be("Safari");
        captured.OperatingSystem.Should().Be("iOS");
        captured.DeviceType.Should().Be("Mobile");
        captured.Path.Should().Be("/practice");
        captured.OccurredAtUtc.Should().Be(FixedNow);
    }

    [Fact]
    public async Task GetAccessTraces_ShouldClampPaginationAndReturnPage()
    {
        IVisitorStatsRepository repo = Substitute.For<IVisitorStatsRepository>();
        var sample = new AccessTraceItemDto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            null,
            false,
            "203.0.113.5",
            "ua",
            "Chrome",
            "Windows",
            "Desktop",
            "/",
            FixedNow);

        repo.GetAccessTracesAsync(
                "203.0.113",
                "203.0.113.5",
                false,
                FixedNow.AddDays(-90),
                0,
                100,
                Arg.Any<CancellationToken>())
            .Returns((new[] { sample }, 1));

        var handler = new GetAccessTracesQueryHandler(repo, new FixedTimeProvider(FixedNow));
        Result<AccessTracePageDto> result = await handler.HandleAsync(
            new GetAccessTracesQuery("203.0.113", "203.0.113.5", false, Days: 365, Page: 0, PageSize: 500));

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(1);
        result.Value.Page.Should().Be(1);
        result.Value.PageSize.Should().Be(100);
        result.Value.Items.Should().ContainSingle(i => i.IpAddress == "203.0.113.5");
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
