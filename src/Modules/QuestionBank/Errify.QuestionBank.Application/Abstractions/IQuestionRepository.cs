using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;

namespace Errify.QuestionBank.Application.Abstractions;

public interface IQuestionRepository
{
    Task AddAsync(Question question, CancellationToken cancellationToken = default);

    Task AddRangeAsync(IReadOnlyCollection<Question> questions, CancellationToken cancellationToken = default);

    Task<Question?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Question?> GetByExternalKeyAsync(string externalKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Question>> ListAsync(int skip = 0, int take = 50, CancellationToken cancellationToken = default);

    Task<AdminQuestionStatsDto> GetStatsAsync(CancellationToken cancellationToken = default);
}
