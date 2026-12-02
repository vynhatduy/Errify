namespace Errify.Dictation.Contracts;

public sealed record DictationPackSummaryContract(
    Guid Id,
    string Title,
    string ContentLevel,
    int ItemCount,
    bool IsPublished);
