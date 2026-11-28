using Errify.QuestionBank.Application.SampleSeed;

namespace Errify.QuestionBank.Application.Abstractions;

public interface ISampleQuestionSeedProvider
{
    IReadOnlyList<SampleSeedQuestionItem> GetQuestions();
}
