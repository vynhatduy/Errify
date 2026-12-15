using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;

namespace Errify.QuestionBank.Application.Abstractions;

public interface IReflexQuestionRepository
{
    Task<(IReadOnlyList<ReflexQuestion> Items, int TotalCount)> GetPagedAsync(
        string? signalTag,
        ReflexTenseGroup? tenseGroup,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ReflexQuestion?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlySet<string>> GetExistingExternalKeysAsync(
        IReadOnlyCollection<string> externalKeys,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, ReflexQuestion>> GetByExternalKeysAsync(
        IReadOnlyCollection<string> externalKeys,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsDuplicateAsync(
        string sentenceTemplate,
        string baseVerb,
        string signalTag,
        Guid? excludeId = null,
        CancellationToken cancellationToken = default);

    Task AddAsync(ReflexQuestion question, CancellationToken cancellationToken = default);

    Task AddRangeAsync(IEnumerable<ReflexQuestion> questions, CancellationToken cancellationToken = default);

    void Remove(ReflexQuestion question);
}
