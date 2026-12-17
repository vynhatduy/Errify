using Errify.AIIntegration.Domain.Entities;
using FluentAssertions;

namespace Errify.Tests.Unit.AIIntegration;

[Trait("Category", "Unit")]
public sealed class TutorWorkspaceDomainTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TutorConversation_AppendFirstUserMessage_ShouldAutoUpdateDefaultTitle()
    {
        TutorConversation conv = TutorConversation.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            title: null,
            mode: "General",
            sessionId: null,
            questionId: null,
            FixedNow);

        conv.AppendMessage("user", "Phân biệt since và for trong thì hiện tại hoàn thành?", FixedNow.AddSeconds(1));
        conv.AppendMessage("assistant", "Dùng 'since' với mốc thời gian và 'for' với khoảng thời gian.", FixedNow.AddSeconds(2));

        conv.Messages.Should().HaveCount(2);
        conv.Title.Should().Contain("Phân biệt since và for");
    }

    [Fact]
    public void UserStudyCard_RecordReview_ShouldExpandSrsIntervalWhenRememberedAndResetWhenForgotten()
    {
        UserStudyCard card = UserStudyCard.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Since vs For",
            "She has worked here ___ 2022.",
            "Dùng 'since' với mốc thời gian.",
            null,
            "PERFECT_TENSE",
            null,
            FixedNow);

        card.IntervalDays.Should().Be(1);
        card.NextReviewAtUtc.Should().Be(FixedNow.AddDays(1));

        card.RecordReview(remembered: true, FixedNow.AddDays(1));
        card.IntervalDays.Should().Be(3);
        card.RepetitionCount.Should().Be(1);

        card.RecordReview(remembered: true, FixedNow.AddDays(4));
        card.IntervalDays.Should().Be(7);

        card.RecordReview(remembered: false, FixedNow.AddDays(11));
        card.IntervalDays.Should().Be(1);
        card.RepetitionCount.Should().Be(0);
    }

    [Fact]
    public void UserTutorReminderPreference_ShouldValidateTimeAndTrackCompletedPlanDaysIdempotently()
    {
        UserTutorReminderPreference pref = UserTutorReminderPreference.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            enabled: true,
            reminderTimeLocal: "20:30",
            timeZoneId: "Asia/Ho_Chi_Minh",
            FixedNow);

        pref.ReminderTimeLocal.Should().Be("20:30");

        var today = new DateOnly(2026, 12, 17);
        pref.MarkPlanCompleted(today, FixedNow).Should().BeTrue();
        pref.MarkPlanCompleted(today, FixedNow.AddHours(1)).Should().BeFalse();
        pref.CompletedPlanDays.Should().Be(1);
    }
}
