using Errify.UserProfile.Domain.Entities;
using Errify.UserProfile.Domain.Enums;

namespace Errify.UserProfile.Application.Models;

public sealed record DonationRecordDto(
    Guid Id,
    string DonorName,
    long TotalAmountVnd,
    int DonationCount,
    string? LastNote,
    DateTimeOffset LastDonatedAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record RecordDonationResultDto(
    DonationRecordDto Record,
    bool WasMerged,
    long AddedAmountVnd);

public sealed record DonationLeaderboardEntryDto(
    int Rank,
    Guid Id,
    string DonorName,
    long TotalAmountVnd,
    int DonationCount,
    string? LastNote,
    DateTimeOffset LastDonatedAtUtc);

public sealed record DonationLeaderboardDto(
    long TotalAmountVnd,
    int TotalDonors,
    int TotalDonations,
    IReadOnlyList<DonationLeaderboardEntryDto> Entries);

public sealed record AdminDonationRecordsPageDto(
    IReadOnlyList<DonationRecordDto> Items,
    int TotalCount,
    int FilteredCount,
    long TotalAmountVnd);

public sealed record UserFeedbackDto(
    Guid Id,
    Guid UserId,
    string UserDisplayName,
    string UserEmail,
    FeedbackCategory Category,
    string Title,
    string Content,
    FeedbackStatus Status,
    string? AdminReply,
    Guid? HandledByAdminId,
    DateTimeOffset? HandledAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record AdminFeedbacksPageDto(
    IReadOnlyList<UserFeedbackDto> Items,
    int TotalCount,
    int FilteredCount,
    int NewCount,
    int InReviewCount,
    int ResolvedCount);

internal static class CommunityMappings
{
    public static DonationRecordDto ToDto(this DonationRecord entity) =>
        new(
            entity.Id,
            entity.DonorName,
            entity.TotalAmountVnd,
            entity.DonationCount,
            entity.LastNote,
            entity.LastDonatedAtUtc,
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc);

    public static UserFeedbackDto ToDto(this UserFeedback entity) =>
        new(
            entity.Id,
            entity.UserId,
            entity.UserDisplayName,
            entity.UserEmail,
            entity.Category,
            entity.Title,
            entity.Content,
            entity.Status,
            entity.AdminReply,
            entity.HandledByAdminId,
            entity.HandledAtUtc,
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc);
}
