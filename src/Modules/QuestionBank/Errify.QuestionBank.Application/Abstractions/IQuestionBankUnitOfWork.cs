namespace Errify.QuestionBank.Application.Abstractions;

public interface IQuestionBankUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
