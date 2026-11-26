namespace Errify.Web.Models;

public sealed record UserErrorSummaryViewModel(
    string ErrorPatternCode,
    string NameVi,
    string NameEn,
    int FailedCount,
    DateTimeOffset LastFailedAtUtc);
