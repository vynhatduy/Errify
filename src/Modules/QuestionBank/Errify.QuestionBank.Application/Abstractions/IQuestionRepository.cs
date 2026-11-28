using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;

namespace Errify.QuestionBank.Application.Abstractions;

public interface IQuestionRepository
{
    Task AddAsync(Question question, CancellationToken cancellationToken = default);

    Task AddRangeAsync(IReadOnlyCollection<Question> questions, CancellationToken cancellationToken = default);

    Task<Question?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Question?> GetByExternalKeyAsync(string externalKey, CancellationToken cancellationToken = default);

    Task<HashSet<string>> GetExistingExternalKeysAsync(
        IReadOnlyCollection<string> externalKeys,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Question>> ListAsync(int skip = 0, int take = 50, CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<Question> Items, int TotalCount, int FilteredCount)> SearchPagedAsync(
        string? search,
        ContentLevel? contentLevel,
        QuestionSource? source,
        string? errorPatternCode,
        string? sortBy,
        string? sortDir,
        int skip,
        int take,
        QuestionApprovalStatus? approvalStatus = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Question>> ListByContributorAsync(
        Guid contributorUserId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<ContributorLeaderboardDto> GetContributorLeaderboardAsync(
        int top = 50,
        CancellationToken cancellationToken = default);

    void Remove(Question question);

    Task<AdminQuestionStatsDto> GetStatsAsync(CancellationToken cancellationToken = default);
}
