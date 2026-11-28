using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Enums;

namespace Errify.QuestionBank.Application.SampleSeed;

public sealed record SampleSeedQuestionItem(
    string ExternalKey,
    string Content,
    ContentLevel ContentLevel,
    string ExplanationVi,
    IReadOnlyList<AnswerOptionInput> AnswerOptions,
    IReadOnlyList<string> ErrorPatternCodes,
    string FrameId);

public sealed record SampleSeedValidationIssue(
    string ExternalKey,
    string RuleCode,
    string Message);

public sealed record SampleSeedValidationReport(
    int TotalQuestions,
    IReadOnlyList<SampleSeedValidationIssue> Issues)
{
    public bool IsValid => Issues.Count == 0;
}

public sealed record SampleSeedStatusDto(
    bool IsImported,
    DateTimeOffset? ImportedAtUtc,
    string? ImportedByEmail,
    int QuestionCount,
    int AvailableCount);

public sealed record ImportSampleQuestionsResultDto(
    int CreatedCount,
    int SkippedCount,
    DateTimeOffset ImportedAtUtc);
