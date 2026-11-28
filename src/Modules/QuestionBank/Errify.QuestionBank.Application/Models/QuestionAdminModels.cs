using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;

namespace Errify.QuestionBank.Application.Models;

public sealed record AnswerOptionInput(string Text, bool IsCorrect);

public sealed record AdminAnswerOptionDto(
    Guid Id,
    string Text,
    bool IsCorrect,
    int DisplayOrder);

public sealed record AdminQuestionDto(
    Guid Id,
    string Content,
    ContentLevel ContentLevel,
    string ExplanationVi,
    QuestionSource Source,
    string? ExternalKey,
    IReadOnlyList<AdminAnswerOptionDto> AnswerOptions,
    IReadOnlyList<string> ErrorPatternCodes,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    QuestionApprovalStatus ApprovalStatus = QuestionApprovalStatus.Approved,
    Guid? ContributedByUserId = null,
    string? ContributedByName = null,
    Guid? ReviewedByUserId = null,
    DateTimeOffset? ReviewedAtUtc = null,
    string? RejectionReason = null);

public sealed record ImportQuestionsResultDto(
    int CreatedCount,
    int UpdatedCount,
    IReadOnlyList<AdminQuestionDto> Questions);

public sealed record AiQuestionGenerationRequest(
    string ErrorPatternCode,
    ContentLevel ContentLevel,
    int Count,
    string? Topic = null);

public sealed record GeneratedQuestionDraft(
    string Content,
    ContentLevel ContentLevel,
    string ExplanationVi,
    IReadOnlyList<AnswerOptionInput> AnswerOptions,
    IReadOnlyList<string> ErrorPatternCodes);

public sealed record GenerateQuestionsResultDto(
    string Provider,
    bool Persisted,
    IReadOnlyList<AdminQuestionDto> Questions);

public sealed record AdminQuestionStatsDto(
    int TotalQuestions,
    int ManualCount,
    int JsonImportCount,
    int AiGeneratedCount,
    IReadOnlyDictionary<string, int> ByLevel,
    int UserContributedCount = 0,
    int PendingApprovalCount = 0,
    int SampleSeedCount = 0);

public sealed record AdminQuestionsPageDto(
    IReadOnlyList<AdminQuestionDto> Items,
    int TotalCount,
    int FilteredCount);

public sealed record ContributorLeaderboardEntryDto(
    int Rank,
    Guid UserId,
    string ContributorName,
    int ApprovedCount,
    int TotalSubmittedCount,
    DateTimeOffset LatestContributedAtUtc);

public sealed record ContributorLeaderboardDto(
    int TotalApprovedQuestions,
    int TotalContributors,
    IReadOnlyList<ContributorLeaderboardEntryDto> Entries);

internal static class QuestionMappings
{
    public static List<AnswerOption> ToDomainOptions(IReadOnlyList<AnswerOptionInput>? inputs)
    {
        if (inputs is null)
        {
            return [];
        }

        var options = new List<AnswerOption>(inputs.Count);
        for (int index = 0; index < inputs.Count; index++)
        {
            AnswerOptionInput item = inputs[index];
            options.Add(AnswerOption.Create(Guid.NewGuid(), item.Text, item.IsCorrect, index));
        }

        return options;
    }

    public static List<ErrorPatternCode> ToDomainPatterns(IReadOnlyList<string>? codes)
    {
        if (codes is null)
        {
            return [];
        }

        return codes.Select(ErrorPatternCode.Create).ToList();
    }

    public static AdminQuestionDto ToAdminDto(this Question question)
    {
        List<AdminAnswerOptionDto> options = question.AnswerOptions
            .OrderBy(static o => o.DisplayOrder)
            .Select(static o => new AdminAnswerOptionDto(o.Id, o.Text, o.IsCorrect, o.DisplayOrder))
            .ToList();

        List<string> patternCodes = question.ErrorPatternCodes
            .Select(static p => p.Value)
            .ToList();

        return new AdminQuestionDto(
            question.Id,
            question.Content,
            question.ContentLevel,
            question.ExplanationVi,
            question.Source,
            question.ExternalKey,
            options,
            patternCodes,
            question.CreatedAtUtc,
            question.UpdatedAtUtc,
            question.ApprovalStatus,
            question.ContributedByUserId,
            question.ContributedByName,
            question.ReviewedByUserId,
            question.ReviewedAtUtc,
            question.RejectionReason);
    }
}
