namespace Errify.ErrorAnalysis.Application.Models;

public sealed record UserErrorSummaryDto(
    string ErrorPatternCode,
    string NameVi,
    string NameEn,
    int FailedCount,
    DateTimeOffset LastFailedAtUtc);
