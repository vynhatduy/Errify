namespace Errify.Web.Models;

public sealed record ErrorPatternCatalogViewModel(
    string Code,
    string NameVi,
    string NameEn,
    string DescriptionVi,
    string SkillNameVi,
    string Category,
    int Severity);

public sealed record TopicOptionViewModel(
    string Code,
    string NameVi,
    string NameEn);

public sealed record QuestionCatalogViewModel(
    IReadOnlyList<ErrorPatternCatalogViewModel> ErrorPatterns,
    IReadOnlyList<TopicOptionViewModel> Topics);

public sealed record ContributeQuestionRequestModel(
    string Content,
    int ContentLevel,
    string ExplanationVi,
    IReadOnlyList<CreateQuestionOptionInput> AnswerOptions,
    IReadOnlyList<string> ErrorPatternCodes,
    string? ExternalKey = null);

public sealed record ContributorLeaderboardEntryViewModel(
    int Rank,
    Guid UserId,
    string ContributorName,
    int ApprovedCount,
    int TotalSubmittedCount,
    DateTimeOffset LatestContributedAtUtc);

public sealed record ContributorLeaderboardViewModel(
    int TotalApprovedQuestions,
    int TotalContributors,
    IReadOnlyList<ContributorLeaderboardEntryViewModel> Entries);

public sealed record DonationRecordViewModel(
    Guid Id,
    string DonorName,
    long TotalAmountVnd,
    int DonationCount,
    string? LastNote,
    DateTimeOffset LastDonatedAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record RecordDonationResultViewModel(
    DonationRecordViewModel Record,
    bool WasMerged,
    long AddedAmountVnd);

public sealed record DonationLeaderboardEntryViewModel(
    int Rank,
    Guid Id,
    string DonorName,
    long TotalAmountVnd,
    int DonationCount,
    string? LastNote,
    DateTimeOffset LastDonatedAtUtc);

public sealed record DonationLeaderboardViewModel(
    long TotalAmountVnd,
    int TotalDonors,
    int TotalDonations,
    IReadOnlyList<DonationLeaderboardEntryViewModel> Entries);

public sealed record AdminDonationRecordsPageViewModel(
    IReadOnlyList<DonationRecordViewModel> Items,
    int TotalCount,
    int FilteredCount,
    long TotalAmountVnd);

public sealed record RecordDonationRequestModel(
    string DonorName,
    long AmountVnd,
    string? Note = null);

public sealed record UpdateDonationRecordRequestModel(
    string DonorName,
    long TotalAmountVnd,
    int DonationCount,
    string? LastNote = null);

public sealed record UserFeedbackViewModel(
    Guid Id,
    Guid UserId,
    string UserDisplayName,
    string UserEmail,
    int Category,
    string Title,
    string Content,
    int Status,
    string? AdminReply,
    Guid? HandledByAdminId,
    DateTimeOffset? HandledAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

public sealed record AdminFeedbacksPageViewModel(
    IReadOnlyList<UserFeedbackViewModel> Items,
    int TotalCount,
    int FilteredCount,
    int NewCount,
    int InReviewCount,
    int ResolvedCount);

public sealed record SubmitFeedbackRequestModel(
    int Category,
    string Title,
    string Content);

public sealed record ResolveFeedbackRequestModel(
    int Status,
    string? AdminReply = null);
