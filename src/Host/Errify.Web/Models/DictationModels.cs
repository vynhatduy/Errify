namespace Errify.Web.Models;

public enum DictationDiffKindViewModel
{
    Correct = 0,
    Wrong = 1,
    Extra = 2,
    Missing = 3
}

public sealed record DictationDiffTokenViewModel(
    string Text,
    DictationDiffKindViewModel Kind,
    string? ExpectedText = null);

public sealed record DictationEvaluationResultViewModel(
    Guid ItemId,
    string SubmittedText,
    string CorrectTranscript,
    int AccuracyPercent,
    int MatchedWords,
    int TotalExpectedWords,
    bool IsExactMatch,
    IReadOnlyList<DictationDiffTokenViewModel> SubmittedTokens,
    IReadOnlyList<DictationDiffTokenViewModel> ExpectedTokens,
    int EarnedXp = 0);

public sealed record DictationPackListItemViewModel(
    Guid Id,
    string Title,
    string? Description,
    string ContentLevel,
    bool IsPublished,
    int ItemCount,
    DateTimeOffset CreatedAtUtc);

public sealed record DictationItemSummaryViewModel(
    Guid Id,
    int OrderIndex,
    string Title,
    string AudioFileName,
    int? BestAccuracyPercent,
    int AttemptCount);

public sealed record DictationPackDetailViewModel(
    Guid Id,
    string Title,
    string? Description,
    string ContentLevel,
    bool IsPublished,
    IReadOnlyList<DictationItemSummaryViewModel> Items);

public sealed record ImportDictationZipResultViewModel(
    Guid PackId,
    string Title,
    string ContentLevel,
    int ImportedItemsCount);
