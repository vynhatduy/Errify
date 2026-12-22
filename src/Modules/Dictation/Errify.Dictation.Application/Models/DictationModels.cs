namespace Errify.Dictation.Application.Models;

public enum DictationDiffKind
{
    Correct = 0,
    Wrong = 1,
    Extra = 2,
    Missing = 3
}

public sealed record DictationDiffTokenDto(
    string Text,
    DictationDiffKind Kind,
    string? ExpectedText = null);

public sealed record DictationEvaluationResultDto(
    Guid ItemId,
    string SubmittedText,
    string CorrectTranscript,
    int AccuracyPercent,
    int MatchedWords,
    int TotalExpectedWords,
    bool IsExactMatch,
    IReadOnlyList<DictationDiffTokenDto> SubmittedTokens,
    IReadOnlyList<DictationDiffTokenDto> ExpectedTokens,
    int EarnedXp = 0);

public sealed record DictationPackListItemDto(
    Guid Id,
    string Title,
    string? Description,
    string ContentLevel,
    bool IsPublished,
    int ItemCount,
    DateTimeOffset CreatedAtUtc);

public sealed record DictationItemSummaryDto(
    Guid Id,
    int OrderIndex,
    string Title,
    string AudioFileName,
    int? BestAccuracyPercent,
    int AttemptCount);

public sealed record DictationPackDetailDto(
    Guid Id,
    string Title,
    string? Description,
    string ContentLevel,
    bool IsPublished,
    IReadOnlyList<DictationItemSummaryDto> Items);

public sealed record DictationAudioFileDto(
    Stream Content,
    string ContentType,
    string FileName);

public sealed record ImportDictationZipResultDto(
    Guid PackId,
    string Title,
    string ContentLevel,
    int ImportedItemsCount);
